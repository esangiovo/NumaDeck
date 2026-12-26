using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Measures on which processor each process really runs.
    /// </summary>
    internal static class CoreProfiler
    {
        public static volatile Measurement Last = new Measurement();

        /// <summary>The newest one with the use of the disks: every measurement has it, and some have nothing else.</summary>
        public static volatile Measurement LastDisks = new Measurement();

        private delegate void EventRecordCallback(IntPtr log);
        [DllImport("advapi32", CharSet = CharSet.Unicode, EntryPoint = "StartTraceW")]
        private static extern uint StartTrace(out ulong h, string name, IntPtr portion);
        [DllImport("advapi32", CharSet = CharSet.Unicode, EntryPoint = "ControlTraceW")]
        private static extern uint ControlTrace(ulong h, string name, IntPtr portion, uint command);
        [DllImport("advapi32", CharSet = CharSet.Unicode, EntryPoint = "OpenTraceW", SetLastError = true)]
        private static extern ulong OpenTrace(IntPtr log);
        [DllImport("advapi32")]
        private static extern uint ProcessTrace([In] ulong[] h, uint n, IntPtr a, IntPtr b);
        [DllImport("advapi32")]
        private static extern uint CloseTrace(ulong h);
        private const string SessionName = "NumaDeck profiler";
        private const int CoresAndDisks = 0x01000000 | DiskEvents.TraceFlags; // EVENT_TRACE_FLAG_PROFILE
        private const int PropertiesSize = 120, LogfileSize = 448;

        private static IntPtr BuildProperties(int flags = CoresAndDisks)
        {
            int n = PropertiesSize + 1024;
            IntPtr p = Marshal.AllocHGlobal(n);
            for (int i = 0; i < n; i++)
                Marshal.WriteByte(p, i, 0);
            Marshal.WriteInt32(p, 0, n); // Wnode.BufferSize
            Marshal.Copy(Guid.NewGuid().ToByteArray(), 0, new IntPtr(p.ToInt64() + 24), 16);
            Marshal.WriteInt32(p, 40, 1); // QPC clock.
            Marshal.WriteInt32(p, 44, 0x20000); // WNODE_FLAG_TRACED_GUID
            Marshal.WriteInt32(p, 48, 64); // KB per buffer.
            Marshal.WriteInt32(p, 52, 160);
            Marshal.WriteInt32(p, 56, 640);
            Marshal.WriteInt32(p, 64, 0x02000000 | 0x100); // System logger + real time.
            Marshal.WriteInt32(p, 68, 1);
            Marshal.WriteInt32(p, 72, flags); // EnableFlags
            Marshal.WriteInt32(p, 116, PropertiesSize); // LoggerNameOffset
            return p;
        }

        // Returns the number of samples per socket for each PID; error != null if it failed.
        private static readonly object sessionLock = new object (); // One measurement at a time.

        public static Dictionary<uint, int[]> Measure(int ms, uint focus, out string error)
        {
            lock (sessionLock)
            {
                IsRunning = true;
                try
                {
                    return MeasureOutOfProcess(ms, focus, out error);
                }
                finally
                {
                    IsRunning = false;
                    FinishedAt = DateTime.Now;
                }
            }
        }

        /// <summary>Only who uses each disk, without interrupting the cores to see what they run. Returns null if it failed.</summary>
        public static Measurement MeasureDisks(int ms, out string error)
        {
            lock (sessionLock)
            {
                IsRunning = true;
                try
                {
                    var reader = RunMeasurement(ms, 0, true, out error);
                    return reader == null ? null : reader.Result;
                }
                finally
                {
                    IsRunning = false;
                }
            }
        }

        public static volatile bool IsRunning;
        public static DateTime FinishedAt = DateTime.MinValue;

        private static Dictionary<uint, int[]> MeasureOutOfProcess(int ms, uint focus, out string error)
        {
            var reader = RunMeasurement(ms, focus, false, out error);
            if (reader == null)
                return null;
            if (reader.Placement.Count == 0)
            {
                error = T("Windows sent no samples");
                return null;
            }

            RememberDrivers(reader.Result);
            Last = reader.Result;
            return reader.Placement;
        }

        // The measurement runs in another process (NumaDeck.exe /measure): if it fails, the main program goes on.
        private static MeasurementReader RunMeasurement(int ms, uint focus, bool onlyDisks, out string error)
        {
            error = null;
            var si = new ProcessStartInfo(System.Windows.Forms.Application.ExecutablePath,
                "/measure " + ms + " " + focus + (onlyDisks ? " 1" : ""))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            using (var p = Process.Start(si))
            {
                var text = new StringBuilder();
                p.OutputDataReceived += (s, e) =>
                {
                    if (e.Data != null)
                    {
                        lock (text)
                            text.Append(e.Data).Append('\n');
                    }
                };
                p.BeginOutputReadLine();
                if (!p.WaitForExit(ms + 15000))
                {
                    try
                    {
                        p.Kill();
                    }
                    catch (Exception ignored)
                    {
                        Suppressed.Note(ignored);
                    }

                    error = T("the measurement did not finish");
                    return null;
                }

                p.WaitForExit();
                if (p.ExitCode != 0 && p.ExitCode != 3)
                {
                    error = T("the profiler closed by itself (code 0x{0})", p.ExitCode.ToString("X8"));
                    return null;
                }

                string t;
                lock (text)
                    t = text.ToString();
                var reader = new MeasurementReader(focus, (uint)p.Id);
                reader.Read(t);
                error = reader.Error;
                if (error != null)
                    return null;
                reader.Result.Seconds = ms / 1000.0;
                LastDisks = reader.Result;
                return reader;
            }
        }

        // Use of each driver over the last 60 measurements, in percent of one core.
        private static readonly Dictionary<string, List<double>> driverHistory = new Dictionary<string, List<double>>(StringComparer.OrdinalIgnoreCase);
        private static int measurementCount;

        private static void RememberDrivers(Measurement q)
        {
            var t = q.ByDriver();
            lock (driverHistory)
            {
                foreach (var x in t)
                {
                    if (!driverHistory.ContainsKey(x.Key))
                    {
                        var z = new List<double>();
                        for (int i = 0; i < Math.Min(59, measurementCount); i++)
                            z.Add(0);
                        driverHistory[x.Key] = z;
                    }
                }

                measurementCount++;
                foreach (var x in driverHistory)
                {
                    double v;
                    t.TryGetValue(x.Key, out v);
                    x.Value.Add(v);
                    if (x.Value.Count > 60)
                        x.Value.RemoveAt(0);
                }
            }
        }

        public static double[] HistoryOf(string n)
        {
            lock (driverHistory)
            {
                List<double> l;
                return driverHistory.TryGetValue(n, out l) ? l.ToArray() : null;
            }
        }

        [DllImport("kernel32")]
        private static extern uint SetErrorMode(uint m);

        // This is the side of the separate process.
        public static int RunHelper(int ms, uint focus, bool onlyDisks)
        {
            SetErrorMode(0x8003);
            NativeMethods.EnablePrivilege("SeDebugPrivilege");
            string error;
            var sb = new StringBuilder();
            var r = Capture(CpuTopology.Read(), Math.Max(100, Math.Min(ms, 30000)), focus, onlyDisks, sb, out error);
            if (r == null)
                sb = new StringBuilder("error " + error + "\n");
            else
            {
                foreach (var x in r)
                    sb.Append(x.Key).Append(' ').Append(x.Value[0]).Append(' ').Append(x.Value[1]).Append('\n');
            }

            var b = Encoding.UTF8.GetBytes(sb.ToString());
            using (var o = Console.OpenStandardOutput())
            {
                o.Write(b, 0, b.Length);
                o.Flush();
            }

            return r == null ? 3 : 0;
        }

        /// <summary>
        /// Memory range of a loaded module.
        /// </summary>
        // Loaded drivers: start address, size and name.
        private class AddressRange
        {
            public ulong A, B;
            public string Name;
        }

        private static List<AddressRange> Drivers()
        {
            var l = new List<AddressRange>();
            int n = 1 << 20, returned;
            IntPtr p = Marshal.AllocHGlobal(n);
            try
            {
                if (NativeMethods.NtQuerySystemInformation(11, p, n, out returned) != 0)
                    return l;
                int q = Marshal.ReadInt32(p);
                for (int i = 0; i < q && 8 + (i + 1) * 296 <= n; i++)
                {
                    IntPtr m = new IntPtr(p.ToInt64() + 8 + i * 296);
                    ulong a = (ulong)Marshal.ReadInt64(m, 16);
                    if (a == 0)
                        continue;
                    string s = Marshal.PtrToStringAnsi(new IntPtr(m.ToInt64() + 40)) ?? "";
                    int o = Marshal.ReadInt16(m, 38);
                    l.Add(new AddressRange { A = a, B = a + (uint)Marshal.ReadInt32(m, 24),
                        Name = o > 0 && o < s.Length ? s.Substring(o) : s });
                }
            }
            finally
            {
                Marshal.FreeHGlobal(p);
            }

            l.Sort((x, y) => x.A.CompareTo(y.A));
            return l;
        }

        private static int FindRange(List<AddressRange> l, ulong ip)
        {
            int a = 0, b = l.Count - 1;
            while (a <= b)
            {
                int m = (a + b) / 2;
                if (ip < l[m].A)
                    b = m - 1;
                else if (ip >= l[m].B)
                    a = m + 1;
                else
                    return m;
            }

            return -1;
        }

        // What a core does when it has no work, and Windows itself: these do not count as drivers.
        private static bool IsIdleModule(string n)
        {
            n = n.ToLowerInvariant();
            return n.StartsWith("ntoskrnl") || n.StartsWith("ntkrnl") || n == "hal.dll" || n == "intelppm.sys" || n == "amdppm.sys"
                || n == "processr.sys";
        }

        private static Dictionary<uint, int[]> Capture(CpuTopology cpu, int ms, uint focus, bool onlyDisks, StringBuilder extra, out string error)
        {
            error = null;
            var byThread = new Dictionary<uint, int[]>();
            var owners = new Dictionary<uint, uint>();
            var total = new int[64];
            var drivers = Drivers();
            var neutral = drivers.ConvertAll(d => IsIdleModule(d.Name)).ToArray();
            var totalByDriver = new int[drivers.Count][];
            var pageNames = new Dictionary<ulong, int>();
            var focused = new HashSet<uint>();
            var disks = new DiskEvents();
            int flags = onlyDisks ? DiskEvents.TraceFlags : CoresAndDisks;
            NativeMethods.EnablePrivilege("SeSystemProfilePrivilege");
            SnapshotThreads(owners);
            foreach (var x in owners)
            {
                if (focus != 0 && x.Value == focus)
                    focused.Add(x.Key);
            }

            IntPtr portion = BuildProperties(), log = IntPtr.Zero, name = IntPtr.Zero;
            ulong h = 0;
            uint e;
            EventRecordCallback ev = r =>
            {
                if (disks.Add(r))
                    return;
                if (Marshal.ReadByte(r, 45) != 46 || Marshal.ReadInt16(r, 86) < 12)
                    return; // PerfInfo / SampleProf
                IntPtr d = Marshal.ReadIntPtr(r, 96);
                uint tid = (uint)Marshal.ReadInt32(d, 8);
                int lp = Marshal.ReadByte(r, 80);
                if (lp >= 64)
                    return;
                total[lp]++;
                ulong ip = (ulong)Marshal.ReadInt64(d);
                if ((long)ip < 0)
                {
                    int q = FindRange(drivers, ip);
                    if (q >= 0 && !neutral[q])
                    {
                        if (totalByDriver[q] == null)
                            totalByDriver[q] = new int[64];
                        totalByDriver[q][lp]++;
                    }
                }

                if (tid == 0)
                    return;
                int[] v;
                if (!byThread.TryGetValue(tid, out v))
                    byThread[tid] = v = new int[64];
                v[lp]++;
                if ((long)ip >= 0 && focused.Contains(tid))
                {
                    int z;
                    pageNames.TryGetValue(ip >> 12, out z);
                    pageNames[ip >> 12] = z + 1;
                }
            };
            try
            {
                ControlTrace(0, SessionName, portion, 1);
                Marshal.FreeHGlobal(portion);
                portion = BuildProperties(flags); // Ends a session left over by a previous run.
                e = StartTrace(out h, SessionName, portion);
                if (e != 0)
                {
                    error = T("Windows refused the measurement (code {0})", e);
                    return null;
                }

                log = Marshal.AllocHGlobal(LogfileSize);
                for (int i = 0; i < LogfileSize; i++)
                    Marshal.WriteByte(log, i, 0);
                name = Marshal.StringToHGlobalUni(SessionName);
                Marshal.WriteIntPtr(log, 8, name);
                Marshal.WriteInt32(log, 28, 0x100 | 0x10000000);
                Marshal.WriteIntPtr(log, 424, Marshal.GetFunctionPointerForDelegate(ev));
                ulong t = OpenTrace(log);
                if (t == ulong.MaxValue)
                {
                    error = T("could not open the measurement (code {0})", Marshal.GetLastWin32Error());
                    return null;
                }

                uint end = 0;
                var th = new Thread(() => end = ProcessTrace(new[] { t }, 1, IntPtr.Zero, IntPtr.Zero))
                {
                    IsBackground = true
                };
                th.Start();
                Thread.Sleep(ms);
                SnapshotThreads(owners);
                IntPtr p2 = BuildProperties();
                ControlTrace(h, null, p2, 1);
                Marshal.FreeHGlobal(p2);
                h = 0;
                if (!th.Join(8000))
                {
                    CloseTrace(t);
                    th.Join(3000);
                }
                else
                    CloseTrace(t);
                if (th.IsAlive)
                {
                    error = T("the measurement did not finish");
                    return null;
                }

                if (end != 0)
                {
                    error = T("the read failed (code {0})", end);
                    return null;
                }
            }
            catch (Exception x)
            {
                error = x.Message;
                return null;
            }
            finally
            {
                if (h != 0)
                {
                    IntPtr p3 = BuildProperties();
                    ControlTrace(h, null, p3, 1);
                    Marshal.FreeHGlobal(p3);
                }

                Marshal.FreeHGlobal(portion);
                if (log != IntPtr.Zero)
                    Marshal.FreeHGlobal(log);
                if (name != IntPtr.Zero)
                    Marshal.FreeHGlobal(name);
                GC.KeepAlive(ev);
            }

            disks.Print(extra, owners);
            var r2 = new Dictionary<uint, int[]>();
            GroupByProcess(cpu, extra, byThread, owners, r2);

            for (int i = 0; i < 64; i++)
            {
                if (total[i] > 0)
                    extra.Append("t ").Append(i).Append(' ').Append(total[i]).Append('\n');
            }

            AddDriverSamples(extra, drivers, totalByDriver);

            AddModulesOfFocus(focus, extra, pageNames);

            if (r2.Count == 0 && !onlyDisks)
            {
                error = T("Windows sent no samples");
                return null;
            }

            return r2;
        }

        private static void GroupByProcess(CpuTopology cpu, StringBuilder extra, Dictionary<uint, int[]> byThread,
            Dictionary<uint, uint> owners, Dictionary<uint, int[]> r2)
        {
            foreach (var x in byThread)
            {
                uint pid;
                int[] v;
                if (!owners.TryGetValue(x.Key, out pid))
                    continue;
                if (!r2.TryGetValue(pid, out v))
                    r2[pid] = v = new int[2];
                for (int i = 0; i < 64; i++)
                {
                    if (x.Value[i] > 0)
                    {
                        v[(cpu.SocketMasks[0] & (1UL << i)) != 0 ? 0 : 1] += x.Value[i];
                        extra.Append("n ").Append(i).Append(' ').Append(pid).Append(' ').Append(x.Key).Append(' ').Append(x.Value[i]).Append('\n');
                    }
                }
            }
        }

        private static void AddDriverSamples(StringBuilder extra, List<AddressRange> drivers, int[][] totalByDriver)
        {
            for (int q = 0; q < totalByDriver.Length; q++)
            {
                if (totalByDriver[q] != null)
                {
                    for (int i = 0; i < 64; i++)
                    {
                        if (totalByDriver[q][i] > 0)
                            extra.Append("k ").Append(i).Append(' ').Append(totalByDriver[q][i]).Append(' ').Append(drivers[q].Name).Append('\n');
                    }
                }
            }
        }

        private static void AddModulesOfFocus(uint focus, StringBuilder extra, Dictionary<ulong, int> pageNames)
        {
            if (pageNames.Count > 0)
            {
                try
                {
                    var modules = new List<AddressRange>();
                    using (var p = Process.GetProcessById((int)focus))
                        foreach (ProcessModule m in p.Modules)
                        {
                            ulong a = (ulong)m.BaseAddress.ToInt64();
                            modules.Add(new AddressRange { A = a, B = a + (uint)m.ModuleMemorySize, Name = m.ModuleName });
                        }

                    modules.Sort((x, y) => x.A.CompareTo(y.A));
                    var sum = new Dictionary<string, int>();
                    foreach (var x in pageNames)
                    {
                        int q = FindRange(modules, x.Key << 12);
                        string n = q < 0 ? T("code generated on the fly") : modules[q].Name;
                        int z;
                        sum.TryGetValue(n, out z);
                        sum[n] = z + x.Value;
                    }

                    foreach (var x in sum)
                        extra.Append("u ").Append(x.Value).Append(' ').Append(x.Key).Append('\n');
                }
                catch (Exception ignored)
                {
                    Suppressed.Note(ignored);
                }
            }
        }

        private static void SnapshotThreads(Dictionary<uint, uint> d)
        {
            IntPtr s = NativeMethods.CreateToolhelp32Snapshot(4, 0);
            if (s == new IntPtr(-1))
                return;
            var e = new NativeMethods.THREADENTRY32();
            e.dwSize = (uint)Marshal.SizeOf(e);
            if (NativeMethods.Thread32First(s, ref e))
            {
                do
                {
                    d[e.tid] = e.pid;
                }
                while (NativeMethods.Thread32Next(s, ref e));
            }

            NativeMethods.CloseHandle(s);
        }
    }
}
