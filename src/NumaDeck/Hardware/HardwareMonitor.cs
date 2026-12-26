using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Reads RAM use per CPU, load per card and how much each program uses of the card.
    /// </summary>
    internal class HardwareMonitor
    {
        [DllImport("pdh", CharSet = CharSet.Unicode, EntryPoint = "PdhOpenQueryW")]
        private static extern uint PdhOpenQuery(string f, IntPtr u, out IntPtr q);
        [DllImport("pdh", CharSet = CharSet.Unicode, EntryPoint = "PdhAddEnglishCounterW")]
        private static extern uint PdhAddEnglishCounter(IntPtr q, string c, IntPtr u, out IntPtr h);
        [DllImport("pdh")]
        private static extern uint PdhCollectQueryData(IntPtr q);
        [DllImport("pdh")]
        private static extern uint PdhCloseQuery(IntPtr q);
        [DllImport("pdh", EntryPoint = "PdhGetFormattedCounterArrayW")]
        private static extern uint PdhGetFormattedCounterArray(IntPtr h, uint f, ref uint size, ref uint n, IntPtr buf);
        [DllImport("pdh", EntryPoint = "PdhGetRawCounterArrayW")]
        private static extern uint PdhGetRawCounterArray(IntPtr h, ref uint size, ref uint n, IntPtr buf);
        [DllImport("kernel32")]
        private static extern bool GlobalMemoryStatusEx(ulong[] m);
        [DllImport("gdi32")]
        private static extern int D3DKMTEnumAdapters2(IntPtr p);
        [DllImport("gdi32")]
        private static extern int D3DKMTQueryAdapterInfo(IntPtr p);
        [DllImport("gdi32")]
        private static extern int D3DKMTQueryVideoMemoryInfo(IntPtr p);
        private readonly Dictionary<int, uint> openAdapters = new Dictionary<int, uint>(); // Bus -> open card.
        private Dictionary<string, long[]> previousTicks = new Dictionary<string, long[]>();
        private IntPtr query, totalCounter, freeCounter, engineCounter, processVramCounter, gpuMemCounter;
        private DateTime openedAt;
        private readonly bool numa;
        private readonly int cpus;
        private Dictionary<string, int> luids;
        private bool pdhFailed;
        public HardwareSnapshot Last = new HardwareSnapshot();

        public HardwareMonitor(CpuTopology t)
        {
            numa = t.IsNumaEnabled;
            cpus = t.SocketMasks.Count;
        }

        private void Open()
        {
            Release();
            openedAt = DateTime.Now;
            if (PdhOpenQuery(null, IntPtr.Zero, out query) != 0)
            {
                query = IntPtr.Zero;
                pdhFailed = true;
                return;
            }

            if (numa)
            {
                SetLast("\\NUMA Node Memory(*)\\Total MBytes", out totalCounter);
                SetLast("\\NUMA Node Memory(*)\\Available MBytes", out freeCounter);
            }

            SetLast("\\GPU Engine(*)\\Utilization Percentage", out engineCounter);
            SetLast("\\GPU Adapter Memory(*)\\Dedicated Usage", out processVramCounter);
            SetLast("\\GPU Process Memory(*)\\Dedicated Usage", out gpuMemCounter);
            previousTicks.Clear();
            if (luids == null)
                luids = RefreshLuids();
            PdhCollectQueryData(query);
        }

        private void SetLast(string c, out IntPtr h)
        {
            if (PdhAddEnglishCounter(query, c, IntPtr.Zero, out h) != 0)
                h = IntPtr.Zero;
        }

        public void Release()
        {
            if (query != IntPtr.Zero)
                PdhCloseQuery(query);
            query = totalCounter = freeCounter = engineCounter = processVramCounter = gpuMemCounter = IntPtr.Zero;
        }

        private static List<KeyValuePair<string, double>> Read(IntPtr h)
        {
            var l = new List<KeyValuePair<string, double>>();
            if (h == IntPtr.Zero)
                return l;
            uint size = 0, n = 0;
            PdhGetFormattedCounterArray(h, 0x8200, ref size, ref n, IntPtr.Zero);
            if (size == 0)
                return l;
            IntPtr b = Marshal.AllocHGlobal((int)size);
            try
            {
                if (PdhGetFormattedCounterArray(h, 0x8200, ref size, ref n, b) != 0)
                    return l;
                for (int i = 0; i < n; i++)
                {
                    IntPtr p = new IntPtr(b.ToInt64() + i * 24);
                    if ((uint)Marshal.ReadInt32(p, 8) > 1)
                        continue;
                    l.Add(new KeyValuePair<string, double>(Marshal.PtrToStringUni(Marshal.ReadIntPtr(p)),
                        BitConverter.Int64BitsToDouble(Marshal.ReadInt64(p, 16))));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(b);
            }

            return l;
        }

        // Working time of each engine of the card: compares two raw readings instead of relying on Windows' own figure.
        private List<KeyValuePair<string, double>> ReadEngines(out int lastRead)
        {
            var l = new List<KeyValuePair<string, double>>();
            lastRead = 0;
            if (engineCounter == IntPtr.Zero)
                return l;
            uint size = 0, n = 0;
            PdhGetRawCounterArray(engineCounter, ref size, ref n, IntPtr.Zero);
            if (size == 0)
                return l;
            var now = new Dictionary<string, long[]>();
            IntPtr b = Marshal.AllocHGlobal((int)size);
            try
            {
                if (PdhGetRawCounterArray(engineCounter, ref size, ref n, b) != 0)
                    return l;
                for (int i = 0; i < n; i++)
                {
                    IntPtr p = new IntPtr(b.ToInt64() + i * 48);
                    if ((uint)Marshal.ReadInt32(p, 8) > 1)
                        continue;
                    string name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p));
                    lastRead++;
                    var v = new[]
                    {
                        Marshal.ReadInt64(p, 24),
                        Marshal.ReadInt64(p, 32),
                        Marshal.ReadInt64(p, 12)
                    };
                    long[] a;
                    now[name] = v;
                    if (!previousTicks.TryGetValue(name, out a))
                        continue;
                    double t = v[1] - a[1];
                    if (t <= 0)
                        t = v[2] - a[2];
                    if (t > 0 && v[0] > a[0])
                        l.Add(new KeyValuePair<string, double>(name, (v[0] - a[0]) / t * 100));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(b);
            }

            previousTicks = now;
            return l;
        }

        private static bool ParsePid(string instruction, out uint pid)
        {
            pid = 0;
            int u = instruction.IndexOf("_luid_", StringComparison.OrdinalIgnoreCase);
            return u > 4 && uint.TryParse(instruction.Substring(4, u - 4), out pid);
        }

        private static void SumByAdapter(Dictionary<uint, Dictionary<int, double>> d, uint pid, int b, double v, bool largest)
        {
            Dictionary<int, double> p;
            if (!d.TryGetValue(pid, out p))
                d[pid] = p = new Dictionary<int, double>();
            double a;
            p.TryGetValue(b, out a);
            p[b] = largest ? Math.Max(a, v) : a + v;
        }

        // Counters identify each card by a number (LUID). Windows tells which bus it is on.
        private Dictionary<string, int> RefreshLuids()
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            IntPtr e = Marshal.AllocHGlobal(16), l = Marshal.AllocHGlobal(20 * 32), a = Marshal.AllocHGlobal(12),
                k = Marshal.AllocHGlobal(24);
            try
            {
                Marshal.WriteInt64(e, 0, 32);
                Marshal.WriteIntPtr(e, 8, l);
                if (D3DKMTEnumAdapters2(e) != 0)
                    return d;
                int n = Math.Min(32, Marshal.ReadInt32(e));
                for (int i = 0; i < n; i++)
                {
                    uint h = (uint)Marshal.ReadInt32(l, i * 20);
                    uint lo = (uint)Marshal.ReadInt32(l, i * 20 + 4), hi = (uint)Marshal.ReadInt32(l, i * 20 + 8);
                    Marshal.WriteInt32(k, 0, (int)h);
                    Marshal.WriteInt32(k, 4, 6);
                    Marshal.WriteIntPtr(k, 8, a);
                    Marshal.WriteInt64(k, 16, 12);
                    if (D3DKMTQueryAdapterInfo(k) == 0)
                    {
                        d["luid_0x" + hi.ToString("X8") + "_0x" + lo.ToString("X8")] = Marshal.ReadInt32(a);
                        openAdapters[Marshal.ReadInt32(a)] = h;
                    }
                }
            }
            catch (EntryPointNotFoundException)
            {
            }
            finally
            {
                Marshal.FreeHGlobal(e);
                Marshal.FreeHGlobal(l);
                Marshal.FreeHGlobal(a);
                Marshal.FreeHGlobal(k);
            }

            return d;
        }

        // Card memory Windows assigns to a process, in MB. The ready-made counter (GPU Process Memory) has a known error and exceeds the total.
        private double VideoMemoryOf(uint pid, int bus)
        {
            uint ad;
            if (!openAdapters.TryGetValue(bus, out ad))
                return -1;
            IntPtr h = NativeMethods.OpenProcess(0x0400, false, pid);
            if (h == IntPtr.Zero)
                return -1;
            IntPtr p = Marshal.AllocHGlobal(56);
            try
            {
                for (int i = 0; i < 56; i += 8)
                    Marshal.WriteInt64(p, i, 0);
                Marshal.WriteIntPtr(p, h);
                Marshal.WriteInt32(p, 8, (int)ad);
                return D3DKMTQueryVideoMemoryInfo(p) == 0 ? Marshal.ReadInt64(p, 24) / 1048576.0 : -1;
            }
            catch (EntryPointNotFoundException)
            {
                return -1;
            }
            finally
            {
                Marshal.FreeHGlobal(p);
                NativeMethods.CloseHandle(h);
            }
        }

        private int BusOf(string instruction, List<GpuDevice> gpus)
        {
            int i = instruction.IndexOf("luid_", StringComparison.OrdinalIgnoreCase);
            if (i < 0 || instruction.Length < i + 26)
                return -1;
            int b;
            if (luids.TryGetValue(instruction.Substring(i, 26), out b) && gpus.Exists(g => g.Bus == b))
                return b;
            return luids.Count == 0 && gpus.Count == 1 ? gpus[0].Bus : -1;
        }

        public void Step(List<GpuDevice> gpus)
        {
            var r = new HardwareSnapshot();
            if (!pdhFailed)
            {
                try
                {
                    if (query == IntPtr.Zero || (DateTime.Now - openedAt).TotalMinutes > 2)
                        Open();
                    else
                        PdhCollectQueryData(query);
                    ReadMemory(r);

                    // A card has several engines (3D, video, copy). The busiest one counts, as in Task Manager.
                    var engines = new Dictionary<string, double>();
                    var owners = new Dictionary<string, int>();
                    int lastRead;
                    double rawValue = 0;
                    foreach (var x in Read(engineCounter))
                        rawValue = Math.Max(rawValue, x.Value);
                    lastRead = ReadEngineLoad(gpus, r, engines, owners);

                    foreach (var x in Read(processVramCounter))
                    {
                        int b = BusOf(x.Key, gpus);
                        if (b >= 0)
                            r.Gpus[b].Vram += x.Value / 1073741824.0;
                    }

                    var sums = new Dictionary<int, double>();
                    double previous = 0, failures = 0;
                    foreach (var x in Read(gpuMemCounter))
                    {
                        int b = BusOf(x.Key, gpus);
                        uint pid;
                        if (b < 0 || x.Value <= 0 || !ParsePid(x.Key, out pid))
                            continue;
                        previous += x.Value / 1048576;
                        double v = VideoMemoryOf(pid, b);
                        if (v < 0)
                        {
                            failures++;
                            v = 0;
                        }

                        SumByAdapter(r.VramByPid, pid, b, v, false);
                        double z;
                        sums.TryGetValue(b, out z);
                        sums[b] = z + v;
                    }

                    // Shows the values only if the sum fits what the card says it is using.
                    foreach (var x in sums)
                    {
                        r.Gpus[x.Key].IsVramConsistent = x.Value <= r.Gpus[x.Key].Vram * 1024 * 1.05 + 20;
                        r.Gpus[x.Key].ProgramsVram = x.Value;
                    }

                    double header = 0;
                    foreach (var x in engines)
                        header = Math.Max(header, x.Value);
                    r.EngineSample = T("engines read {0}, active {1}, busiest {2}% (as Windows counts it {3}%), programs with memory on the card {4}",
                        lastRead, engines.Count, header.ToString("0.00"), rawValue.ToString("0.00"), r.VramByPid.Count);
                    foreach (var x in r.Gpus)
                        r.EngineSample += T("\r\n  bus {0}: card uses {1} MB, sum of programs {2} MB, by the faulty counter {3} MB, no answer {4}",
                            x.Key, (x.Value.Vram * 1024).ToString("0"), x.Value.ProgramsVram.ToString("0"), previous.ToString("0"),
                            failures);
                }
                catch (DllNotFoundException)
                {
                    pdhFailed = true;
                }
            }

            if (r.Ram.Count == 0)
            {
                var m = new ulong[8];
                m[0] = 64;
                if (GlobalMemoryStatusEx(m))
                    r.Ram.Add(new NodeMemory { Cpu = cpus == 1 ? 0 : -1, Total = m[1] / 1073741824.0,
                        Used = (m[1] - m[2]) / 1073741824.0 });
            }

            Last = r;
        }

        private void ReadMemory(HardwareSnapshot r)
        {
            if (numa)
            {
                var total = Read(totalCounter);
                var freeCore = Read(freeCounter);
                foreach (var t in total)
                {
                    int node;
                    if (!int.TryParse(t.Key, out node) || node >= cpus || t.Value < 1)
                        continue;
                    double f = 0;
                    foreach (var x in freeCore)
                    {
                        if (x.Key == t.Key)
                            f = x.Value;
                    }

                    r.Ram.Add(new NodeMemory { Cpu = node, Total = t.Value / 1024, Used = Math.Max(0, t.Value - f) / 1024 });
                }

                r.Ram.Sort((a, b) => a.Cpu.CompareTo(b.Cpu));
            }
        }

        private int ReadEngineLoad(List<GpuDevice> gpus, HardwareSnapshot r, Dictionary<string, double> engines,
            Dictionary<string, int> owners)
        {
            int lastRead;
            foreach (var x in ReadEngines(out lastRead))
            {
                if (x.Value <= 0)
                    continue;
                int b = BusOf(x.Key, gpus);
                if (b < 0)
                    continue;
                uint pid;
                if (!ParsePid(x.Key, out pid))
                    continue;
                string engine = x.Key.Substring(x.Key.IndexOf("_luid_", StringComparison.OrdinalIgnoreCase));
                double v;
                engines.TryGetValue(engine, out v);
                engines[engine] = v + x.Value;
                owners[engine] = b;
                SumByAdapter(r.GpuByPid, pid, b, Math.Min(100, x.Value), true);
            }

            foreach (var g in gpus)
            {
                if (!r.Gpus.ContainsKey(g.Bus))
                    r.Gpus[g.Bus] = new GpuUsage();
            }

            foreach (var x in engines)
            {
                var p = r.Gpus[owners[x.Key]];
                p.Load = Math.Max(p.Load, Math.Min(100, x.Value));
            }

            return lastRead;
        }

        public static string CpuName()
        {
            string s = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString",
                null) as string
                ?? "";
            int i = s.IndexOf(" @");
            if (i > 0)
                s = s.Substring(0, i);
            foreach (var x in new[]
            {
                "(R)",
                "(TM)",
                "(r)",
                "(tm)",
                "Intel ",
                "AMD ",
                " CPU",
                " Processor"
            }

            )
                s = s.Replace(x, x == " CPU" ? "" : x.EndsWith(" ") ? "" : "");
            while (s.Contains("  "))
                s = s.Replace("  ", " ");
            return s.Trim();
        }
    }
}
