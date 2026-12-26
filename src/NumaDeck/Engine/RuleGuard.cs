using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Applies the rules per program, the automatic balance, the watch and the instance limits. Keeps the original values of
    /// each process, to restore them on pause, on exit or when the rule is removed.
    /// </summary>
    internal class RuleGuard
    {
        [DllImport("kernel32")]
        private static extern uint GetPriorityClass(IntPtr h);
        [DllImport("kernel32", SetLastError = true)]
        private static extern bool SetPriorityClass(IntPtr h, uint c);
        [DllImport("kernel32", SetLastError = true)]
        private static extern bool TerminateProcess(IntPtr h, uint c);
        [DllImport("kernel32", SetLastError = true)]
        private static extern bool SetProcessInformation(IntPtr h, int className, int[] v, int size);
        [DllImport("kernel32", SetLastError = true)]
        private static extern bool GetProcessInformation(IntPtr h, int className, int[] v, int size);
        [DllImport("ntdll")]
        private static extern int NtQueryInformationProcess(IntPtr h, int className, ref int v, int size, out int returned);
        [DllImport("ntdll")]
        private static extern int NtSetInformationProcess(IntPtr h, int className, ref int v, int size);
        [DllImport("kernel32")]
        private static extern bool K32GetProcessMemoryInfo(IntPtr h, long[] v, int size);
        [DllImport("kernel32")]
        private static extern IntPtr PowerCreateRequest(IntPtr reason);
        [DllImport("kernel32")]
        private static extern bool PowerSetRequest(IntPtr h, int kind);
        [DllImport("kernel32")]
        private static extern bool PowerClearRequest(IntPtr h, int kind);
        [DllImport("user32")]
        private static extern bool GetLastInputInfo(uint[] v);
        [DllImport("user32")]
        private static extern int GetSystemMetrics(int i);
        [DllImport("kernel32")]
        private static extern uint GetTickCount();
        private const uint PriorityAccess = 0x0600;
        private static readonly uint[] PriorityClasses =
        {
            0x40,
            0x4000,
            0x20,
            0x8000,
            0x80
        };

        /// <summary>
        /// The values a process had before a rule changed them.
        /// </summary>
        private class OriginalState
        {
            public uint Priority;
            public int Disk = -1, Memory = -1;
            public bool EcoMode;
            public ProcessRule Rule;
            public int RevertCount;
        }

        private readonly Dictionary<uint, OriginalState> applied = new Dictionary<uint, OriginalState>();
        private readonly Dictionary<uint, uint> calmed = new Dictionary<uint, uint>();
        private readonly HashSet<uint> gaveUp = new HashSet<uint>();
        private readonly Dictionary<string, List<DateTime>> reopenHistory = new Dictionary<string, List<DateTime>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<KeyValuePair<DateTime, ProcessRule>> reopenAt = new List<KeyValuePair<DateTime, ProcessRule>>();
        private readonly ActivityLog log;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private long lastPass;
        private DateTime verifiedAt;
        private IntPtr powerRequest;
        private bool isAwakeRequested;
        private static readonly string WindowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        public int CalmedCount => calmed.Count;

        public RuleGuard(ActivityLog l)
        {
            log = l;
        }

        private static string ParseNumber(double v) => v.ToString("0");

        // Closing, limiting instances and restarting never apply to parts of Windows or to this program.
        private static bool IsProtected(TrackedProcess p)
            => p.Role == ProcessRole.System || p.Path == null || WindowsFolder != "" && Engine.IsInside(p.Path, WindowsFolder)
                || p.Path.IndexOf(":\\Windows\\", StringComparison.OrdinalIgnoreCase) == 1
                || p.Name.Equals("NumaDeck.exe", StringComparison.OrdinalIgnoreCase);

        public void Step(Dictionary<uint, TrackedProcess> processes, Engine m, bool game)
        {
            var rules = m.Config.Rules;
            long now = clock.ElapsedMilliseconds;
            double ms = now - lastPass;
            lastPass = now;
            if (rules.Count > 0 || applied.Count > 0)
                Apply(processes);
            if (rules.Count > 0)
                EnforceInstances(processes);
            bool measure = m.Config.AutoBalance || rules.Exists(r => r.WatchCpu > 0 || r.WatchRamMb > 0);
            if (measure)
            {
                Measure(processes, m, ms);
                Watch(processes);
            }

            if (m.Config.AutoBalance)
                Balance(processes, m);
            else if (calmed.Count > 0)
            {
                foreach (var k in new List<uint>(calmed.Keys))
                {
                    TrackedProcess p;
                    if (!processes.TryGetValue(k, out p) || p.WatchUntil <= DateTime.Now)
                        ReleaseOne(k, p);
                }
            }

            KeepAwake(game && m.Config.KeepAwake);
        }

        private void Apply(Dictionary<uint, TrackedProcess> processes)
        {
            bool recheck = (DateTime.Now - verifiedAt).TotalSeconds > 15;
            if (recheck)
                verifiedAt = DateTime.Now;
            foreach (var p in processes.Values)
            {
                OriginalState a;
                bool has = applied.TryGetValue(p.Pid, out a);
                if (has && a.Rule != p.Rule)
                {
                    Restore(p.Pid, a);
                    applied.Remove(p.Pid);
                    has = false;
                }

                if (p.Rule == null || p.Role == ProcessRole.System || gaveUp.Contains(p.Pid))
                    continue;
                var r = p.Rule;
                if (r.Priority < 0 && r.DiskPriority < 0 && r.MemoryPriority < 0 && r.EcoMode < 0)
                    continue;
                if (has && !(recheck && r.Priority >= 0 && a.RevertCount < 3))
                    continue;
                IntPtr h = NativeMethods.OpenProcess(PriorityAccess, false, p.Pid);
                if (h == IntPtr.Zero)
                {
                    if (!has)
                    {
                        gaveUp.Add(p.Pid);
                        log.Add(LogKind.Notice, T("Rule: Windows did not allow changing {0}", p.Name));
                    }

                    continue;
                }

                try
                {
                    if (has)
                    {
                        if (GetPriorityClass(h) != PriorityClasses[r.Priority])
                        {
                            SetPriorityClass(h, PriorityClasses[r.Priority]);
                            if (++a.RevertCount == 3)
                                log.Add(LogKind.Notice, T("{0} keeps changing its own priority. No longer correcting it.", p.Name));
                        }

                        continue;
                    }

                    a = new OriginalState
                    {
                        Rule = r
                    };
                    bool ok = true;
                    int v, n;
                    if (r.Priority >= 0)
                    {
                        a.Priority = GetPriorityClass(h);
                        ok &= SetPriorityClass(h, PriorityClasses[r.Priority]) && GetPriorityClass(h) == PriorityClasses[r.Priority];
                    }

                    if (r.DiskPriority >= 0)
                    {
                        v = -1;
                        if (NtQueryInformationProcess(h, 33, ref v, 4, out n) == 0)
                            a.Disk = v;
                        v = r.DiskPriority;
                        ok &= NtSetInformationProcess(h, 33, ref v, 4) == 0;
                    }

                    if (r.MemoryPriority >= 0)
                    {
                        var x = new int[1];
                        if (GetProcessInformation(h, 0, x, 4))
                            a.Memory = x[0];
                        ok &= SetProcessInformation(h, 0, new[] { r.MemoryPriority }, 4);
                    }

                    if (r.EcoMode >= 0)
                    {
                        a.EcoMode = true;
                        ok &= SetProcessInformation(h, 4, new[] { 1, 1, r.EcoMode }, 12);
                    }

                    applied[p.Pid] = a;
                    if (!ok)
                        log.Add(LogKind.Notice, T("Rule of {0} (PID {1}) applied only in part", p.Name, p.Pid));
                    else
                        log.Add(LogKind.Moved, T("Rule applied to {0} (PID {1}): {2}", p.Name, p.Pid, r.Describe()));
                }
                finally
                {
                    NativeMethods.CloseHandle(h);
                }
            }
        }

        private static void Restore(uint pid, OriginalState a)
        {
            IntPtr h = NativeMethods.OpenProcess(PriorityAccess, false, pid);
            if (h == IntPtr.Zero)
                return;
            int v;
            if (a.Priority != 0)
                SetPriorityClass(h, a.Priority);
            if (a.Disk >= 0)
            {
                v = a.Disk;
                NtSetInformationProcess(h, 33, ref v, 4);
            }

            if (a.Memory > 0)
                SetProcessInformation(h, 0, new[] { a.Memory }, 4);
            if (a.EcoMode)
                SetProcessInformation(h, 4, new[] { 1, 0, 0 }, 12);
            NativeMethods.CloseHandle(h);
        }

        private bool Kill(TrackedProcess p, string why)
        {
            if (IsProtected(p))
            {
                if (gaveUp.Add(p.Pid))
                    log.Add(LogKind.Notice, T("Rule: {0} is part of Windows, so it is not closed", p.Name));
                return false;
            }

            IntPtr h = NativeMethods.OpenProcess(1, false, p.Pid);
            bool ok = h != IntPtr.Zero && TerminateProcess(h, 0);
            if (h != IntPtr.Zero)
                NativeMethods.CloseHandle(h);
            if (ok)
                log.Add(LogKind.General, T("Closed {0} (PID {1}): {2}", p.Name, p.Pid, why));
            else if (gaveUp.Add(p.Pid))
                log.Add(LogKind.Notice, T("Could not close {0} (PID {1})", p.Name, p.Pid));
            return ok;
        }

        private static long OnCreated(uint pid)
        {
            IntPtr h = NativeMethods.OpenProcess(NativeMethods.QUERY, false, pid);
            if (h == IntPtr.Zero)
                return long.MaxValue;
            long c, e, k, u;
            bool ok = NativeMethods.GetProcessTimes(h, out c, out e, out k, out u);
            NativeMethods.CloseHandle(h);
            return ok ? c : long.MaxValue;
        }

        private void EnforceInstances(Dictionary<uint, TrackedProcess> processes)
        {
            Dictionary<ProcessRule, List<TrackedProcess>> copies = null;
            foreach (var p in processes.Values)
            {
                var r = p.Rule;
                if (r == null || p.HasExited || gaveUp.Contains(p.Pid))
                    continue;
                if (r.LaunchPolicy == ProcessRule.Close)
                    p.HasExited = Kill(p, T("the rule says to always close it"));
                else if (r.LaunchPolicy > 0)
                {
                    if (copies == null)
                        copies = new Dictionary<ProcessRule, List<TrackedProcess>>();
                    List<TrackedProcess> l;
                    if (!copies.TryGetValue(r, out l))
                        copies[r] = l = new List<TrackedProcess>();
                    l.Add(p);
                }
            }

            if (copies != null)
            {
                foreach (var x in copies)
                {
                    if (x.Value.Count > x.Key.LaunchPolicy)
                    {
                        var l = x.Value.ConvertAll(p => new KeyValuePair<long, TrackedProcess>(OnCreated(p.Pid), p));
                        l.Sort((a, b) => a.Key.CompareTo(b.Key));
                        for (int i = x.Key.LaunchPolicy; i < l.Count; i++)
                            l[i].Value.HasExited = Kill(l[i].Value,
                                T("{0} already open{1}", x.Key.LaunchPolicy, x.Key.LaunchPolicy > 1 ? "s" : ""));
                    }
                }
            }

            for (int i = reopenAt.Count - 1; i >= 0; i--)
            {
                if (reopenAt[i].Key <= DateTime.Now)
                {
                    var r = reopenAt[i].Value;
                    reopenAt.RemoveAt(i);
                    bool ja = false;
                    foreach (var p in processes.Values)
                        ja |= p.Rule == r && !p.HasExited;
                    if (ja || GetSystemMetrics(0x2000) != 0)
                        continue;
                    // Through Explorer, so it does not open as administrator.
                    try
                    {
                        using (Process.Start("explorer.exe", "\"" + r.Path + "\""))
                        {
                        }

                        log.Add(LogKind.General, T("Reopened {0}", r.Name));
                    }
                    catch (Exception e)
                    {
                        log.Add(LogKind.Error, T("Could not reopen {0}: {1}", r.Name, e.Message));
                    }
                }
            }
        }

        public void OnClosed(TrackedProcess p, ProcessRule r)
        {
            applied.Remove(p.Pid);
            calmed.Remove(p.Pid);
            gaveUp.Remove(p.Pid);
            if (r == null || r.LaunchPolicy != ProcessRule.Reopen && !p.ShouldRestore)
                return;
            if (p.Path != null)
                r.Path = p.Path;
            if (r.Path == "" || reopenAt.Exists(x => x.Value == r))
                return;
            List<DateTime> l;
            if (!reopenHistory.TryGetValue(r.Name, out l))
                reopenHistory[r.Name] = l = new List<DateTime>();
            l.RemoveAll(d => (DateTime.Now - d).TotalMinutes > 5);
            if (l.Count >= 3)
            {
                log.Add(LogKind.Notice, T("{0} closed 4 times in 5 minutes. No longer reopening it for now.", r.Name));
                return;
            }

            l.Add(DateTime.Now);
            reopenAt.Add(new KeyValuePair<DateTime, ProcessRule>(DateTime.Now.AddSeconds(3), r));
        }

        private void Measure(Dictionary<uint, TrackedProcess> processes, Engine m, double ms)
        {
            if (ms < 300)
                return;
            double cap = ms * 10000.0 * Math.Max(1, Engine.CountBits(m.Cpu.SocketMasks[m.AppSocket]));
            foreach (var p in processes.Values)
            {
                if (p.Role == ProcessRole.System || p.Handle == IntPtr.Zero)
                    continue;
                long c, e, k, u;
                if (!NativeMethods.GetProcessTimes(p.Handle, out c, out e, out k, out u))
                    continue;
                p.GuardLoad = p.GuardCpuTime >= 0 ? Math.Max(0, (k + u - p.GuardCpuTime) / cap * 100) : 0;
                p.GuardCpuTime = k + u;
            }
        }

        private static double PrivateMegabytes(TrackedProcess p)
        {
            var v = new long[10];
            v[0] = 80;
            return p.Handle != IntPtr.Zero && K32GetProcessMemoryInfo(p.Handle, v, 80) ? v[9] / 1048576.0 : 0;
        } // Private memory, in MB.

        private void Watch(Dictionary<uint, TrackedProcess> processes)
        {
            foreach (var p in processes.Values)
            {
                var r = p.Rule;
                if (r == null || p.HasExited || r.WatchCpu + r.WatchRamMb == 0 || p.WatchUntil > DateTime.Now)
                    continue;
                double v = r.WatchCpu > 0 ? p.GuardLoad : PrivateMegabytes(p);
                int limit = r.WatchCpu > 0 ? r.WatchCpu : r.WatchRamMb;
                if (v < limit)
                {
                    p.WatchSince = DateTime.MinValue;
                    continue;
                }

                if (p.WatchSince == DateTime.MinValue)
                    p.WatchSince = DateTime.Now;
                if ((DateTime.Now - p.WatchSince).TotalSeconds < r.WatchSeconds)
                    continue;
                p.WatchSince = DateTime.MinValue;
                p.WatchUntil = DateTime.Now.AddMinutes(1);
                string why = T("went above {0} for {1} s",
                    r.WatchCpu > 0 ? T("{0}% of the CPU", limit) : T("{0} GB of RAM", (limit / 1024.0).ToString("0.#")), r.WatchSeconds);
                if (r.WatchAction == 0)
                    log.Add(LogKind.Notice, p.Name + " (PID " + p.Pid + ") " + why);
                else if (r.WatchAction == 1)
                {
                    if (!calmed.ContainsKey(p.Pid) && Calm(p))
                    {
                        p.WatchUntil = DateTime.Now.AddMinutes(5);
                        log.Add(LogKind.General, T("Lowered the priority of {0} (PID {1}) for 5 minutes: {2}", p.Name, p.Pid, why));
                    }
                }
                else
                {
                    p.ShouldRestore = r.WatchAction == 3;
                    p.HasExited = Kill(p, why);
                    if (!p.HasExited)
                        p.ShouldRestore = false;
                }
            }
        }

        private bool Calm(TrackedProcess p)
        {
            IntPtr h = NativeMethods.OpenProcess(PriorityAccess, false, p.Pid);
            if (h == IntPtr.Zero)
                return false;
            uint previousIndex = GetPriorityClass(h);
            bool ok = (previousIndex == 0x20 || previousIndex == 0x8000) && SetPriorityClass(h, 0x4000);
            NativeMethods.CloseHandle(h);
            if (ok)
            {
                calmed[p.Pid] = previousIndex;
                p.StartedAt = DateTime.Now;
                p.CalmCount = 0;
            }
            else
                p.DoNotTouch = DateTime.Now.AddMinutes(1);
            return ok;
        }

        private void ReleaseOne(uint pid, TrackedProcess p)
        {
            uint previousIndex;
            if (!calmed.TryGetValue(pid, out previousIndex))
                return;
            calmed.Remove(pid);
            IntPtr h = NativeMethods.OpenProcess(PriorityAccess, false, pid);
            if (h == IntPtr.Zero)
                return;
            if (GetPriorityClass(h) == 0x4000)
                SetPriorityClass(h, previousIndex);
            NativeMethods.CloseHandle(h);
        }

        // When the apps CPU fills up, heavy background programs give way until it calms down.
        private void Balance(Dictionary<uint, TrackedProcess> processes, Engine m)
        {
            uint foreground;
            NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out foreground);
            double total = 0;
            foreach (var p in processes.Values)
            {
                if (p.Role == ProcessRole.App)
                    total += p.GuardLoad;
            }

            foreach (var p in processes.Values)
            {
                if (calmed.ContainsKey(p.Pid))
                {
                    if (p.WatchUntil > DateTime.Now)
                        continue;
                    p.CalmCount = total < 40 || p.GuardLoad < 4 ? p.CalmCount + 1 : 0;
                    if (p.Pid == foreground || p.CalmCount >= 5 && (DateTime.Now - p.StartedAt).TotalSeconds > 5)
                    {
                        ReleaseOne(p.Pid, p);
                        p.HeavyCount = 0;
                        log.Add(LogKind.Moved, T("Balance: {0} (PID {1}) is back to normal priority", p.Name, p.Pid));
                    }

                    continue;
                }

                bool isHeavy = total >= 60 && p.GuardLoad >= 8 && p.Role == ProcessRole.App && !p.IsNearGpu && p.Pid != foreground
                    && !IsProtected(p) && p.DoNotTouch < DateTime.Now
                    && (p.Rule == null || !p.Rule.ExcludeFromBalance && p.Rule.Priority < 0);
                p.HeavyCount = isHeavy ? p.HeavyCount + 1 : 0;
                if (p.HeavyCount < 3)
                    continue;
                p.HeavyCount = 0;
                if (Calm(p))
                    log.Add(LogKind.Moved,
                        T("Balance: {0} (PID {1}) uses {2}% of CPU{3}, which is at {4}%. Priority lowered until it calms down", p.Name,
                            p.Pid, ParseNumber(p.GuardLoad), m.AppSocket, ParseNumber(total)));
            }
        }

        private void KeepAwake(bool wanted)
        {
            if (wanted == isAwakeRequested)
                return;
            isAwakeRequested = wanted;
            if (powerRequest == IntPtr.Zero && wanted)
            {
                IntPtr c = Marshal.AllocHGlobal(32), t = Marshal.StringToHGlobalUni(T("Game open"));
                for (int i = 0; i < 32; i++)
                    Marshal.WriteByte(c, i, 0);
                Marshal.WriteInt32(c, 4, 1);
                Marshal.WriteIntPtr(c, 8, t);
                powerRequest = PowerCreateRequest(c);
                Marshal.FreeHGlobal(c);
                Marshal.FreeHGlobal(t);
                if (powerRequest == new IntPtr(-1))
                    powerRequest = IntPtr.Zero;
            }

            if (powerRequest == IntPtr.Zero)
            {
                if (wanted)
                    log.Add(LogKind.Notice, T("Windows did not accept the request to stay awake"));
                return;
            }

            for (int i = 0; i < 2; i++)
            {
                if (wanted)
                    PowerSetRequest(powerRequest, i);
                else
                    PowerClearRequest(powerRequest, i);
            }

            log.Add(LogKind.General, wanted ? T("The PC will not sleep while the game is open") : T("The PC may sleep again"));
        }

        public static double IdleTime()
        {
            var v = new uint[]
            {
                8,
                0
            };
            return GetLastInputInfo(v) ? unchecked(GetTickCount() - v[1]) / 60000.0 : 0;
        } // Minutes without keyboard or mouse.

        // A rule changed: restore processes and let the next cycle apply it again.
        public void ReapplyAll()
        {
            foreach (var x in applied)
                Restore(x.Key, x.Value);
            applied.Clear();
            gaveUp.Clear();
            reopenHistory.Clear();
            reopenAt.Clear();
        }

        public void UndoAll()
        {
            ReapplyAll();
            foreach (var k in new List<uint>(calmed.Keys))
                ReleaseOne(k, null);
            KeepAwake(false);
        }
    }
}
