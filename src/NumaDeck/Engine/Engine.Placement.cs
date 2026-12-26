using System;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class Engine
    {
        private void CountPlacement(TrackedProcess p)
        {
            ReadPlacement(p);
            int target = TargetSocket(p);
            if (p.Role == ProcessRole.Game)
            {
                if (p.Placement == target)
                    Log.Add(LogKind.Game,
                        T("{0} (PID {1}) running {2}. {3}.", p.Name, p.Pid,
                            target == 2 ? T("on both CPUs")
                                : T("only on CPU{0}{1}", target, target == GameSocket ? CpuTopology.ModeSuffix(Config.GameCores) : ""),
                            p.Reason));
                else
                    Log.Add(LogKind.Notice, T("{0} (PID {1}) could not be moved. An anti-cheat may be blocking it.", p.Name, p.Pid));
            }
            else if (!isFirstPass && !p.Name.Equals("NumaDeck.exe", StringComparison.OrdinalIgnoreCase))
                Log.Add(LogKind.Moved,
                    p.Name + " (PID " + p.Pid + ") "
                        + (p.Placement == target
                            ? target == 2 ? T("on both CPUs, by rule") : T("on CPU{0}", target)
                            : T("protected, stays free")));
        }

        private void Apply(TrackedProcess p)
        {
            if (p.Role == ProcessRole.System)
                return;
            if (p.Role == ProcessRole.Game)
            {
                IntPtr h = NativeMethods.OpenProcess(NativeMethods.QUERY | NativeMethods.SET_INFO | NativeMethods.SET_LIMITED, false,
                    p.Pid);
                bool ok = false;
                if (h != IntPtr.Zero)
                {
                    NativeMethods.SetProcessDefaultCpuSets(h, null, 0);
                    ok = NativeMethods.SetProcessAffinityMask(h, new UIntPtr(TargetCores(p)));
                    NativeMethods.CloseHandle(h);
                }

                p.IsApplied = ok;
                p.IsDenied = !ok;
                return;
            }

            IntPtr r = NativeMethods.OpenProcess(NativeMethods.QUERY | NativeMethods.SET_LIMITED, false, p.Pid);
            if (r == IntPtr.Zero)
            {
                p.IsDenied = true;
                p.IsApplied = false;
                return;
            }

            var ids = Cpu.SetIdsOf(TargetCores(p));
            bool done = isLimiting
                ? NativeMethods.SetProcessDefaultCpuSets(r, ids, (uint)ids.Length)
                : NativeMethods.SetProcessDefaultCpuSets(r, null, 0);
            UIntPtr a, s;
            bool pinned = isLimiting && NativeMethods.GetProcessAffinityMask(r, out a, out s) && a.ToUInt64() != 0
                && (a.ToUInt64() & TargetCores(p)) == 0;
            NativeMethods.CloseHandle(r);
            bool limits = isLimiting && p.Rule != null && p.Rule.CpuLimit > 0;
            if (limits)
            {
                r = NativeMethods.OpenProcess(NativeMethods.QUERY | NativeMethods.SET_INFO, false, p.Pid);
                done = r != IntPtr.Zero && NativeMethods.SetProcessAffinityMask(r, new UIntPtr(TargetCores(p)));
                if (r != IntPtr.Zero)
                    NativeMethods.CloseHandle(r);
                p.IsPinned = done;
            }
            else if (pinned || p.IsPinned)
            {
                Release(p.Pid);
                p.IsPinned = false;
            }

            p.IsApplied = done && isLimiting;
            p.IsDenied = !done;
        }

        private void Release(uint pid)
        {
            IntPtr h = NativeMethods.OpenProcess(NativeMethods.QUERY | NativeMethods.SET_INFO, false, pid);
            if (h == IntPtr.Zero)
                return;
            NativeMethods.SetProcessAffinityMask(h, new UIntPtr(Cpu.AllCores));
            NativeMethods.CloseHandle(h);
        }

        private static void Close(TrackedProcess p)
        {
            if (p.Handle != IntPtr.Zero)
            {
                NativeMethods.CloseHandle(p.Handle);
                p.Handle = IntPtr.Zero;
            }
        }

        private void ReadPlacement(TrackedProcess p)
        {
            if (p.Handle == IntPtr.Zero)
                p.Handle = NativeMethods.OpenProcess(NativeMethods.QUERY, false, p.Pid);
            IntPtr h = p.Handle;
            if (h == IntPtr.Zero)
            {
                p.Placement = -1;
                p.AllowedMask = 0;
                if (p.Role != ProcessRole.System)
                    p.IsDenied = true;
                return;
            }

            UIntPtr a, s;
            ulong affinity = NativeMethods.GetProcessAffinityMask(h, out a, out s) ? a.ToUInt64() : 0;
            var ids = coreTimes;
            uint n;
            ulong cs = 0;
            if (NativeMethods.GetProcessDefaultCpuSets(h, ids, 256, out n))
            {
                for (int i = 0; i < n && i < 256; i++)
                {
                    int lp;
                    if (Cpu.LogicalBySetId.TryGetValue(ids[i], out lp))
                        cs |= 1UL << lp;
                }
            }

            long c, e, k, u;
            if (NativeMethods.GetProcessTimes(h, out c, out e, out k, out u))
            {
                p.CpuPercent = p.CpuTime >= 0 ? k + u - p.CpuTime : 0;
                p.CpuTime = k + u;
            }

            p.AllowedMask = cs != 0 && (cs & affinity) != 0 ? cs & affinity : affinity;
            p.Placement = Cpu.PlacementOf(p.AllowedMask);
            p.UsesBothCpus = p.Role != ProcessRole.System && (p.Role == ProcessRole.Game || isLimiting) && p.Placement == TargetSocket(p)
                && (p.AllowedMask & ~TargetCores(p)) != 0;
        }

        private void Verify(bool corrected)
        {
            double ms = verifiedAt == DateTime.MinValue ? 0 : (DateTime.Now - verifiedAt).TotalMilliseconds;
            int total = CountBits(Cpu.AllCores);
            foreach (var p in tracked.Values)
            {
                long before = p.CpuTime;
                ReadPlacement(p);
                p.CpuPercent = before >= 0 && ms > 200 && total > 0 ? Math.Max(0, p.CpuPercent / 10000.0 / ms / total * 100) : 0;
                if (!corrected || p.Role == ProcessRole.System || p.IsDenied || p.Placement < 0
                    || (p.Role == ProcessRole.App && !isLimiting))
                    continue;
                int target = TargetSocket(p);
                if (p.Placement == target && !p.UsesBothCpus)
                    continue;
                if (++p.Attempts > 4)
                    continue;
                string slot = target == 2 ? T("of both CPUs") : T("of CPU{0}", target);
                if (p.Attempts == 4)
                {
                    Log.Add(LogKind.Notice,
                        T("{0} (PID {1}) contested: another program keeps changing its CPU. No longer correcting it.", p.Name, p.Pid));
                    continue;
                }

                Apply(p);
                ReadPlacement(p);
                Log.Add(LogKind.Notice,
                    T("{0} (PID {1}) was out {2}{3}", p.Name, p.Pid, slot,
                        p.Placement == target && !p.UsesBothCpus ? T(". Corrected.") : T(" and did not accept the correction.")));
            }

            verifiedAt = DateTime.Now;
        }

        public static int CountBits(ulong m)
        {
            int n = 0;
            while (m != 0)
            {
                n += (int)(m & 1);
                m >>= 1;
            }

            return n;
        }

        private void ApplyGpuPreference(TrackedProcess p)
        {
            var apps = AppsGpu;
            uint session;
            if (GpuPreferences == null || apps == null || HasIdenticalGpus || p.Path == null || p.Pid == ownPid)
                return;
            if (p.Role != ProcessRole.Game
                && (!NativeMethods.ProcessIdToSessionId(p.Pid, out session) || session == 0
                    || IsInside(p.Path, Environment.GetFolderPath(Environment.SpecialFolder.Windows))
                    || p.Path.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0))
                return;
            var g = p.Role == ProcessRole.Game ? GamesGpu : apps;
            if (GpuPreferences.Apply(p.Path, g.AdapterKey, p.Role == ProcessRole.Game))
                Log.Add(LogKind.General, T("{0}: uses the {1} the next time it opens", p.Name, g.Name));
        }

        // A rule changed: reclassify processes and apply again.
        public void Reapply()
        {
            lock (gate)
            {
                if (Guard != null)
                    Guard.ReapplyAll();
                librariesReadAt = DateTime.MinValue;
                LibraryFolders = GameLibraries.FindAll();
                foreach (var p in tracked.Values)
                {
                    if (p.Role == ProcessRole.System)
                        continue;
                    p.Rule = RuleFor(p.Name);
                    p.WatchSince = p.WatchUntil = DateTime.MinValue;
                    p.HasExited = false;
                    var previousIndex = p.Role;
                    string m = p.Pid == ownPid ? null : WhyGame(p.Name, p.Path);
                    bool wasNearGpu = p.IsNearGpu;
                    p.IsCompiling = false;
                    p.Role = m != null ? ProcessRole.Game : ProcessRole.App;
                    p.IsNearGpu = m == null && BelongsNearGpu(p.Name);
                    p.Reason = m ?? (p.IsNearGpu ? DwmReason : T("Not a game"));
                    p.Attempts = 0;
                    p.MeasuredCpu0 = p.MeasuredCpu1 = -1;
                    p.Cpu0Share = -1;
                    if (previousIndex == ProcessRole.Game && p.Role == ProcessRole.App)
                        Release(p.Pid);
                    Apply(p);
                    ApplyGpuPreference(p);
                    if (p.Role != previousIndex || p.Role == ProcessRole.Game)
                        CountPlacement(p);
                    else
                        ReadPlacement(p);
                    if (p.IsNearGpu != wasNearGpu)
                        Log.Add(p.Placement == TargetSocket(p) ? LogKind.General : LogKind.Notice,
                            p.Name + (p.Placement == TargetSocket(p)
                                ? T(" is now on CPU{0}", TargetSocket(p))
                                : T(" did not accept changing CPU")));
                }
            }
        }
    }
}
