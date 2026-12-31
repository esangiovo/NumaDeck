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
        private PdhQuery query;
        private IntPtr totalCounter, freeCounter, engineCounter, processVramCounter, gpuMemCounter, diskCounter, diskIdleCounter;
        private DateTime openedAt;
        private readonly bool numa;
        private readonly int cpus;
        private Dictionary<string, int> luids;
        private bool pdhFailed;
        private readonly DiskTemperatures diskTemperatures = new DiskTemperatures();
        private readonly SensorReader sensors;
        public HardwareSnapshot Last = new HardwareSnapshot();

        public HardwareMonitor(CpuTopology t)
        {
            numa = t.IsNumaEnabled;
            cpus = t.SocketMasks.Count;
            sensors = new SensorReader(t);
        }

        /// <summary>Whether to read the temperature of the processors and of the memory, if the driver is installed.</summary>
        public bool ReadsSensors { get; set; } = true;

        /// <summary>Also the ones that few PCs tried.</summary>
        public bool ReadsUntestedSensors { get; set; }

        /// <summary>Looks for the driver again right away.</summary>
        public void RetrySensors() => sensors.Retry();

        public bool RamNeedsCpuZ => sensors.NeedsCpuZ;

        /// <summary>Temperature of the memory modules by processor, when it comes from CPU-Z.</summary>
        public CpuZSensors CpuZ { get; set; }

        private void Open()
        {
            Release();
            openedAt = DateTime.Now;
            query = PdhQuery.Open();
            if (query == null)
            {
                pdhFailed = true;
                return;
            }

            if (numa)
            {
                totalCounter = query.Add("\\NUMA Node Memory(*)\\Total MBytes");
                freeCounter = query.Add("\\NUMA Node Memory(*)\\Available MBytes");
            }

            engineCounter = query.Add("\\GPU Engine(*)\\Utilization Percentage");
            processVramCounter = query.Add("\\GPU Adapter Memory(*)\\Dedicated Usage");
            gpuMemCounter = query.Add("\\GPU Process Memory(*)\\Dedicated Usage");
            diskCounter = query.Add("\\PhysicalDisk(*)\\Disk Bytes/sec");
            diskIdleCounter = query.Add("\\PhysicalDisk(*)\\% Idle Time");
            previousTicks.Clear();
            if (luids == null)
                luids = RefreshLuids();
            query.Collect();
        }

        public void Release()
        {
            if (query != null)
                query.Dispose();
            query = null;
            totalCounter = freeCounter = engineCounter = processVramCounter = gpuMemCounter = diskCounter = diskIdleCounter = IntPtr.Zero;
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

        internal static bool ParsePid(string instruction, out uint pid)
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

        /// <summary>Asks the driver of the card, through Windows; returns false if it does not answer.</summary>
        private static bool QueryAdapter(uint adapter, int kind, IntPtr data, int size)
        {
            IntPtr query = Marshal.AllocHGlobal(24);
            try
            {
                for (int i = 0; i < size; i++)
                    Marshal.WriteByte(data, i, 0);
                Marshal.WriteInt32(query, 0, (int)adapter);
                Marshal.WriteInt32(query, 4, kind);
                Marshal.WriteIntPtr(query, 8, data);
                Marshal.WriteInt64(query, 16, size);
                return D3DKMTQueryAdapterInfo(query) == 0;
            }
            catch (EntryPointNotFoundException)
            {
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(query);
            }
        }

        /// <summary>The same sensor that Task Manager shows. Windows gives tenths of a degree.</summary>
        private void ReadGpuTemperatures(HardwareSnapshot r)
        {
            // D3DKMT_ADAPTER_PERFDATA and D3DKMT_ADAPTER_PERFDATACAPS.
            const int Now = 62, NowSize = 64, FanOffset = 48, TemperatureOffset = 56;
            const int Limits = 63, LimitsSize = 40, WarningOffset = 32;
            const double UsualLimit = 90;
            IntPtr data = Marshal.AllocHGlobal(NowSize);
            try
            {
                foreach (var x in r.Gpus)
                {
                    uint adapter;
                    if (!openAdapters.TryGetValue(x.Key, out adapter) || !QueryAdapter(adapter, Now, data, NowSize))
                        continue;
                    double celsius = Marshal.ReadInt32(data, TemperatureOffset) / 10.0;
                    x.Value.FanRpm = Math.Max(0, Marshal.ReadInt32(data, FanOffset));
                    double limit = QueryAdapter(adapter, Limits, data, LimitsSize) ? Marshal.ReadInt32(data, WarningOffset) / 10.0 : 0;
                    x.Value.Temperature = Temperature.Create(celsius, limit, UsualLimit);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(data);
            }
        }

        public void Step(List<GpuDevice> gpus, List<StorageGroup> storage, string memoryKind)
        {
            var r = new HardwareSnapshot();
            if (!pdhFailed)
            {
                try
                {
                    if (query == null || (DateTime.Now - openedAt).TotalMinutes > 2)
                        Open();
                    else
                        query.Collect();
                    ReadMemory(r);
                    ReadDisks(r);

                    // A card has several engines (3D, video, copy). The busiest one counts, as in Task Manager.
                    var engines = new Dictionary<string, double>();
                    var owners = new Dictionary<string, int>();
                    int lastRead;
                    double rawValue = 0;
                    foreach (var x in PdhQuery.Read(engineCounter))
                        rawValue = Math.Max(rawValue, x.Value);
                    lastRead = ReadEngineLoad(gpus, r, engines, owners);

                    foreach (var x in PdhQuery.Read(processVramCounter))
                    {
                        int b = BusOf(x.Key, gpus);
                        if (b >= 0)
                            r.Gpus[b].Vram += x.Value / 1073741824.0;
                    }

                    var sums = new Dictionary<int, double>();
                    double previous = 0, failures = 0;
                    foreach (var x in PdhQuery.Read(gpuMemCounter))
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

            ReadGpuTemperatures(r);
            AmdSensors.ReadTemperatures(r.Gpus);
            diskTemperatures.Step(storage, r.DiskBytesPerSecond, ReadsSensors);
            r.DiskTemperatures = diskTemperatures.Copy();
            sensors.Step(ReadsSensors, ReadsUntestedSensors, memoryKind, gpus, r.Gpus);
            r.CpuTemperatures = sensors.Cpus;
            r.RamTemperature = sensors.Ram;
            if (CpuZ != null && ReadsSensors && RamNeedsCpuZ)
                r.ModuleTemperatures = CpuZ.Values;
            Last = r;
        }

        /// <summary>The counters of disks name their instances "0 C: D:", with the number first. -1 for the total.</summary>
        internal static int DiskNumberOf(string instance)
        {
            int number;
            return int.TryParse(instance.Split(' ')[0], out number) ? number : -1;
        }

        private void ReadDisks(HardwareSnapshot r)
        {
            foreach (var x in PdhQuery.Read(diskCounter))
                r.DiskBytesPerSecond[DiskNumberOf(x.Key)] = x.Value;
            foreach (var x in PdhQuery.Read(diskIdleCounter))
                r.DiskBusy[DiskNumberOf(x.Key)] = Math.Max(0, 100 - x.Value);
        }

        private void ReadMemory(HardwareSnapshot r)
        {
            if (numa)
            {
                var total = PdhQuery.Read(totalCounter);
                var freeCore = PdhQuery.Read(freeCounter);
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
