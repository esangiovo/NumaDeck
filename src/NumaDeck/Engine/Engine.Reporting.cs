using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class Engine
    {
        private void LogStartup()
        {
            int ok = 0, protectedCount = 0;
            foreach (var p in tracked.Values)
            {
                if (p.Role == ProcessRole.App)
                {
                    if (p.Placement == TargetSocket(p))
                        ok++;
                    else if (p.IsDenied)
                        protectedCount++;
                }
            }

            Log.Add(LogKind.General,
                T("Programs already open: {0} confirmed on the right CPU, {1} protected by Windows", ok, protectedCount));
        }

        private void ReadCoreLoads()
        {
            int n = CountBits(Cpu.AllCores), returned;
            if (n == 0)
                return;
            IntPtr b = Marshal.AllocHGlobal(48 * n);
            try
            {
                if (NativeMethods.NtQuerySystemInformation(8, b, 48 * n, out returned) != 0)
                    return;
                var a = new long[n * 3];
                var u = new double[n];
                var z = new double[n];
                for (int i = 0; i < n; i++)
                {
                    long idle = Marshal.ReadInt64(b, i * 48), total = Marshal.ReadInt64(b, i * 48 + 8) + Marshal.ReadInt64(b, i * 48 + 16);
                    a[i * 3] = idle;
                    a[i * 3 + 1] = total;
                    a[i * 3 + 2] = Marshal.ReadInt64(b, i * 48 + 24) + Marshal.ReadInt64(b, i * 48 + 32); // DPCs + interrupts.
                    if (coreCounters == null || coreCounters.Length != n * 3 || total <= coreCounters[i * 3 + 1])
                        continue;
                    double d = total - coreCounters[i * 3 + 1];
                    u[i] = Math.Max(0, Math.Min(100, 100.0 * (1 - (idle - coreCounters[i * 3]) / d)));
                    z[i] = Math.Max(0, Math.Min(100, 100.0 * (a[i * 3 + 2] - coreCounters[i * 3 + 2]) / d));
                }

                coreCounters = a;
                coreLoad = u;
                coreInterrupts = z;
                double sum = 0;
                foreach (var v in z)
                    sum += v / 100;
                bool with = CoreProfiler.IsRunning || CoreProfiler.FinishedAt > coresReadAt;
                coresReadAt = DateTime.Now;
                if (with)
                    MeasuringInterrupts = MeasuringInterrupts < 0 ? sum : MeasuringInterrupts * 0.8 + sum * 0.2;
                else
                    IdleInterrupts = IdleInterrupts < 0 ? sum : IdleInterrupts * 0.8 + sum * 0.2;
            }
            finally
            {
                Marshal.FreeHGlobal(b);
            }
        }

        public EngineSummary Summarize()
        {
            var r = new EngineSummary();
            lock (gate)
            {
                r.IsLimiting = isLimiting;
                r.Cores = (double[])coreLoad.Clone();
                r.Interrupts = (double[])coreInterrupts.Clone();
                r.MeasuredAt = measuredAt;
                r.VerifiedAt = verifiedAt;
                foreach (var p in tracked.Values)
                {
                    r.Processes.Add(p.Copy());
                    if (p.Role == ProcessRole.Game)
                        r.Games++;
                    if (p.Role == ProcessRole.System)
                        continue;
                    string s = p.Situation(TargetSocket(p), isLimiting);
                    if (s == T("Confirmed") || s == T("Compiling"))
                        r.Confirmed++;
                    else if (s == T("Protected") || s == T("Blocked"))
                        r.Protected++;
                    else if (s == T("Misplaced") || s == T("Contested"))
                        r.Misplaced++;
                }
            }

            return r;
        }

        public void StoreMeasurement(Dictionary<uint, int[]> m)
        {
            lock (gate)
            {
                measuredAt = DateTime.Now;
                foreach (var p in tracked.Values)
                {
                    int[] v;
                    if (!m.TryGetValue(p.Pid, out v))
                    {
                        p.MeasuredCpu0 = p.MeasuredCpu1 = 0;
                        continue;
                    }

                    p.MeasuredCpu0 = v[0];
                    p.MeasuredCpu1 = v[1];
                    if (v[0] + v[1] > 0)
                        p.Cpu0Share = (double)v[0] / (v[0] + v[1]);
                }
            }
        }

        public string Report()
        {
            var r = Summarize();
            var sb = new StringBuilder();
            sb.AppendLine(T("NumaDeck {2} - {0}{1}", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), IsActive ? "" : T(" - PAUSED"),
                AppInfo.VersionText));
            sb.AppendLine("CPU0: " + CpuTopology.FormatRange(Cpu.SocketMasks.Count > 0 ? Cpu.SocketMasks[0] : 0) + "   CPU1: "
                + CpuTopology.FormatRange(Cpu.SocketMasks.Count > 1 ? Cpu.SocketMasks[1] : 0) + "   NUMA: "
                + (Cpu.IsNumaEnabled ? T("on") : T("off")));
            sb.AppendLine(T("Motherboard: {0}", Motherboard.Read().ToReport()));
            foreach (var g in Gpus)
                sb.AppendLine(T("Card: {0} | bus {1} | node {2} | CPU{3} ({4}){5}", g.Name, g.Bus, g.Node, g.Cpu, g.CpuSource,
                    g == GamesGpu ? T(" <- games") : ""));
            sb.AppendLine(T("Games on CPU{0}{1}, everything else on CPU{2}{3}{4}", GameSocket, CpuTopology.ModeSuffix(Config.GameCores),
                AppSocket, CpuTopology.ModeSuffix(Config.AppCores), r.IsLimiting ? "" : T(" (everything else free now)")));
            sb.AppendLine(T("Power: {0} | option {1}{2}",
                Power == null ? "?" : PowerPlanManager.GetName(PowerPlanManager.GetActive())
                    + (Power.IsChanged ? T(" (changed for the game)") : ""),
                Config.GamePowerPlan,
                GameClock.CurrentGhz > 0 ? T(" | CPU{0} at {1} GHz", GameSocket, GameClock.CurrentGhz.ToString("0.00")) : ""));
            if (Power != null)
            {
                sb.Append(T("Plans: "));
                foreach (var x in PowerPlanManager.GetPlans())
                    sb.Append(x.Name + " {" + x.Id + "}  ");
                sb.AppendLine();
            }

            sb.AppendLine(T("Balance: {0} | keep awake: {1} | idle saving: {2}",
                Config.AutoBalance ? T("on, {0} calmed", Guard == null ? 0 : Guard.CalmedCount) : T("off"),
                Config.KeepAwake ? "yes" : T("no"), Config.IdleMinutes > 0 ? Config.IdleMinutes + " min" : T("no")));
            foreach (var g in Config.Rules)
                sb.AppendLine(T("Rule: {0}: {1}", g.Name, g.Describe()));
            sb.AppendLine(T("Confirmed {0} | protected {1} | misplaced {2} | games {3}", r.Confirmed, r.Protected, r.Misplaced,
                r.Games)).AppendLine();
            sb.AppendLine(T("PID     PROCESS                           ROLE     MAY RUN ON     STATUS              CPU%   MEASURED CPU0/CPU1 REASON"));
            r.Processes.Sort((a, b) => a.Role != b.Role ? b.Role.CompareTo(a.Role)
                : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            foreach (var p in r.Processes)
                sb.AppendLine(p.Pid.ToString().PadRight(8) + (p.Name.Length > 33 ? p.Name.Substring(0, 33) : p.Name).PadRight(34)
                    + p.Role.ToString().PadRight(9) + (p.AllowedMask == 0 ? "?" : CpuTopology.FormatRange(p.AllowedMask)).PadRight(15)
                    + p.Situation(TargetSocket(p), r.IsLimiting).PadRight(20) + p.CpuPercent.ToString("0.0").PadRight(7)
                    + (p.MeasuredCpu0 < 0 ? "-" : p.MeasuredCpu0 + "/" + p.MeasuredCpu1).PadRight(19) + p.Reason);
            return sb.ToString();
        }
    }
}
