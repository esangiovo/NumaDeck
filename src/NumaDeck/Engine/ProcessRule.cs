using System;
using System.Collections.Generic;
using System.Text;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// What the user wants for one program: CPU, priorities, limits and watch. In every field, -1 means "leave as is".
    /// </summary>
    internal class ProcessRule
    {
        public const int Close = -1, Reopen = -2;
        public string Name = "", Path = "";
        public int Priority = -1; // 0 low, 1 below normal, 2 normal, 3 above normal, 4 high.
        public int DiskPriority = -1; // 0 very low, 1 low, 2 normal.
        public int MemoryPriority = -1; // 1 very low ... 5 normal.
        public int EcoMode = -1; // 0 off, 1 on.
        public int Cpu = -1; // 0, 1 or 2 (both).
        public int CpuLimit; // Percent of the CPU; 0 = no limit.
        public int LaunchPolicy; // Close, Reopen or the maximum number of instances; 0 = normal.
        public int WatchCpu, WatchRamMb; // Watch: percent of the CPU or MB of RAM; 0 = do not watch.
        public int WatchSeconds = 30, WatchAction; // 0 log, 1 lower the priority, 2 close, 3 restart.
        public bool ExcludeFromBalance; // Automatic balance leaves it alone.

        public ProcessRule Copy() => (ProcessRule)MemberwiseClone();

        public override string ToString()
        {
            var s = new StringBuilder(Name);
            Action<string, int, int> n = (k, v, p) =>
            {
                if (v != p)
                    s.Append('|').Append(k).Append('=').Append(v);
            };
            n("priority", Priority, -1);
            n("disk", DiskPriority, -1);
            n("memory", MemoryPriority, -1);
            n("efficiency", EcoMode, -1);
            n("cpu", Cpu, -1);
            n("limit", CpuLimit, 0);
            n("launch", LaunchPolicy, 0);
            n("watch_cpu", WatchCpu, 0);
            n("watch_ram", WatchRamMb, 0);
            if (WatchCpu + WatchRamMb > 0)
            {
                n("watch_seconds", WatchSeconds, 0);
                n("watch_action", WatchAction, 0);
            }

            n("unbalanced", ExcludeFromBalance ? 1 : 0, 0);
            if (Path != "")
                s.Append("|path=").Append(Path);
            return s.ToString();
        }

        private static int Clamp(int v, int a, int b, int p) => v < a || v > b ? p : v;

        public static ProcessRule Read(string l)
        {
            var c = l.Split('|');
            var r = new ProcessRule
            {
                Name = c[0].Trim()
            };
            if (r.Name.Length == 0 || Engine.IsProtected(r.Name))
                return null;
            for (int i = 1; i < c.Length; i++)
            {
                int q = c[i].IndexOf('=');
                if (q < 0)
                    continue;
                string k = c[i].Substring(0, q).Trim().ToLowerInvariant(), t = c[i].Substring(q + 1).Trim();
                if (k == "path")
                {
                    r.Path = t;
                    continue;
                }

                int v;
                if (!int.TryParse(t, out v))
                    continue;
                if (k == "priority")
                    r.Priority = Clamp(v, 0, 4, -1);
                if (k == "disk")
                    r.DiskPriority = Clamp(v, 0, 2, -1);
                if (k == "memory")
                    r.MemoryPriority = Clamp(v, 1, 5, -1);
                if (k == "efficiency")
                    r.EcoMode = Clamp(v, 0, 1, -1);
                if (k == "cpu")
                    r.Cpu = Clamp(v, 0, 2, -1);
                if (k == "limit")
                    r.CpuLimit = Clamp(v, 1, 99, 0);
                if (k == "launch")
                    r.LaunchPolicy = Clamp(v, -2, 100, 0);
                if (k == "watch_cpu")
                    r.WatchCpu = Clamp(v, 1, 100, 0);
                if (k == "watch_ram")
                    r.WatchRamMb = Clamp(v, 1, 1048576, 0);
                if (k == "watch_seconds")
                    r.WatchSeconds = Clamp(v, 1, 86400, 30);
                if (k == "watch_action")
                    r.WatchAction = Clamp(v, 0, 3, 0);
                if (k == "unbalanced")
                    r.ExcludeFromBalance = v == 1;
            }

            return r;
        }

        public static readonly string[] PriorityNames =
        {
            T("low"),
            T("below normal"),
            T("normal"),
            T("above normal"),
            T("high")
        }, DiskNames =
        {
            T("very low"),
            T("low"),
            T("normal")
        }, MemoryNames =
        {
            "",
            T("very low"),
            T("low"),
            T("medium"),
            T("below normal"),
            T("normal")
        }, ActionNames =
        {
            T("log it"),
            T("lower the priority"),
            T("close it"),
            T("restart it")
        };

        public string Describe()
        {
            var l = new List<string>();
            if (LaunchPolicy == Close)
                l.Add(T("always closed when it opens"));
            if (LaunchPolicy == Reopen)
                l.Add(T("reopens if it closes"));
            if (LaunchPolicy > 0)
                l.Add(LaunchPolicy == 1 ? T("only 1 instance") : T("up to {0} instances", LaunchPolicy));
            if (Cpu >= 0)
                l.Add(Cpu == 2 ? T("uses both CPUs") : T("runs on CPU{0}", Cpu));
            if (CpuLimit > 0)
                l.Add(T("up to {0}% of the CPU", CpuLimit));
            if (Priority >= 0)
                l.Add(T("{0} priority", PriorityNames[Priority]));
            if (DiskPriority >= 0)
                l.Add(T("disk at {0} priority", DiskNames[DiskPriority]));
            if (MemoryPriority >= 0)
                l.Add(T("memory at {0} priority", MemoryNames[MemoryPriority]));
            if (EcoMode >= 0)
                l.Add(T("efficiency mode {0}", EcoMode == 1 ? T("on") : T("off")));
            if (WatchCpu > 0)
                l.Add(T("if above {0}% of the CPU for {1} s, {2}", WatchCpu, WatchSeconds, ActionNames[WatchAction]));
            if (WatchRamMb > 0)
                l.Add(T("if above {0} GB for {1} s, {2}", (WatchRamMb / 1024.0).ToString("0.#"), WatchSeconds, ActionNames[WatchAction]));
            if (ExcludeFromBalance)
                l.Add(T("excluded from balance"));
            string s = string.Join(", ", l.ToArray());
            return s == "" ? T("nothing") : char.ToUpper(s[0]) + s.Substring(1);
        }
    }
}
