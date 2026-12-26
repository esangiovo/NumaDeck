using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Memory modules, channels, timings and PCI Express links of the machine.
    /// </summary>
    internal partial class MachineInfo
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct DEVPROPKEY
        {
            public Guid Fmt;
            public uint Pid;
        }

        [DllImport("cfgmgr32", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_DevNode_PropertyW")]
        private static extern int PropNova(uint node, ref DEVPROPKEY k, out uint kind, byte[] b, ref uint n, uint f);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode, EntryPoint = "CM_Locate_DevNodeW")]
        private static extern int Localizar(out uint node, string id, uint f);
        [DllImport("cfgmgr32", EntryPoint = "CM_Get_Parent")]
        private static extern int PaiDe(out uint parent, uint node, uint f);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_IDW")]
        private static extern int IdDe(uint node, StringBuilder s, uint n, uint f);
        private static readonly Guid PciGuid = new Guid("3ab22e31-8264-4b4e-9af5-a8d2d8e33e62"),
            DeviceGuid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), NumaGuid = new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2");

        // Windows only reports the link of endpoint devices. Bridges and slots come from CPU-Z's direct reading, by PCI address.
        private Dictionary<int, int[]> linkByAddress = new Dictionary<int, int[]>(); // Bus, device and function -> generation, lanes, maximum generation, maximum lanes.

        private static string Id(uint node)
        {
            var s = new StringBuilder(400);
            return IdDe(node, s, 400, 0) == 0 ? s.ToString() : "";
        }

        private readonly string folder;
        private readonly int cpus;
        public List<MemoryModule> Modules = new List<MemoryModule>();
        public Dictionary<int, PcieLink> GpuLinks = new Dictionary<int, PcieLink>();
        public List<LaneUsage> Lanes = new List<LaneUsage>();
        public List<StorageGroup> Storage = new List<StorageGroup>();
        public int LanesPerCpu, CpuPcieGeneration;

        /// <summary>Such as "C610 series/X99"; null while it was not read or if no device names it.</summary>
        public string Chipset { get; private set; }

        private DateTime lanesReadAt = DateTime.MinValue;
        public string CurrentTimings, CommandLine, CpuZFrequency, SpdTimings, CpuZError;
        public List<string> Jedec = new List<string>(), Xmp = new List<string>();
        public DateTime CpuZReadAt;
        public volatile bool IsReading;

        public MachineInfo(string p, int n)
        {
            folder = p;
            cpus = n;
            var platform = ProcessorInfo.ReadPlatform();
            LanesPerCpu = platform.Lanes;
            CpuPcieGeneration = platform.PcieGeneration;
            try
            {
                ReadModules();
            }
            catch (Exception e)
            {
                MemoryError = e.Message;
            }

            try
            {
                ParseCpuZReport();
            }
            catch (Exception e)
            {
                CpuZError = e.Message;
            }
        }

        public string MemoryError;

        /// <summary>For the report: what is above each disk.</summary>
        private List<string> diskPaths = new List<string>();
        private int ghostSlots;

        /// <summary>No clue in the BIOS told which processor each slot belongs to; the order of the slots was used.</summary>
        public bool IsModuleCpuEstimated { get; private set; }

        public bool KnowsModuleCpu => Modules.Exists(p => p.IsPopulated) && Modules.TrueForAll(p => p.Cpu >= 0 || !p.IsPopulated);
        private string ReportPath => Path.Combine(folder, "cpu-z.txt");

        // Timings only change in the BIOS: one reading per boot is enough.
        [DllImport("kernel32")]
        private static extern ulong GetTickCount64();
        private bool attempted;
        private readonly DateTime startedAt = DateTime.Now;
        public bool IsCurrent => CurrentTimings != null && CpuZReadAt > DateTime.Now.AddMilliseconds(-(double)GetTickCount64());

        private List<string> gpuIds = new List<string>();

        // For the report: each step between the card and the CPU, with what Windows answered.
        private string PciError;

        public string Report()
        {
            var s = new StringBuilder(T("MEMORY: {0}, timings in use {1}, rated {2}{3}\r\n",
                MemoryError ?? T("{0} slots{1}", Modules.Count,
                    ghostSlots > 0 ? T(" (and {0} the BIOS lists but do not exist)", ghostSlots) : ""),
                CurrentTimings ?? T("not read"), SpdTimings ?? "?", CpuZError == null ? "" : ", CPU-Z: " + CpuZError));
            foreach (var p in Modules)
                s.Append(T("  {0} | {1} | CPU {2} channel {3} | {4}\r\n", p.Bank ?? "-", p.Slot ?? "-", p.Cpu, p.Channel ?? "?",
                    p.IsPopulated ? T("{0} MB {1}-{2} at {3}, {4} {5}, {6}R{7}{8}, {9} mV", p.Megabytes, p.Kind, p.RatedSpeed,
                        p.CurrentSpeed, p.Brand, p.Model, p.Ranks, p.HasEcc ? " ECC" : "", p.IsRegistered ? " REG" : "", p.Millivolts)
                        : T("empty")));
            s.Append(T("PCI EXPRESS:{0}, {1} read by CPU-Z, card driver: {2}, CPU supports gen {3}\r\n",
                PciError == null ? "" : " " + PciError, linkByAddress.Count, GpuLinkReader.LastStatus, CpuPcieGeneration));
            try
            {
                foreach (var i in gpuIds)
                    s.Append(DescribePath(i));
            }
            catch (Exception x)
            {
                s.Append("  " + x.Message + "\r\n");
            }

            foreach (var x in GpuLinks)
                s.Append(T("  card on bus {0}: uses x{1} gen {2}, card x{3} gen {4}, slot x{5} gen {6}\r\n", x.Key, x.Value.Lanes,
                    x.Value.Generation, x.Value.MaxLanes, x.Value.MaxGeneration, x.Value.SlotLanes, x.Value.SlotGeneration));
            foreach (var x in Lanes)
                s.Append(T("  CPU{0}{1}: x{2} of x{3} gen {4}, {5}\r\n", x.Cpu, x.IsChipset ? " (chipset)" : "", x.Lanes, x.SlotLanes,
                    x.Generation, x.Name));
            s.Append(T("DISKS:\r\n"));
            foreach (var group in Storage)
            {
                foreach (var disk in group.Disks)
                    s.Append(T("  {0} | {1}, {2} | {3} x{4} gen {5} | {6}\r\n", disk.Number, disk.Model, disk.Kind,
                        group.IsChipset ? "chipset" : "CPU" + group.Cpu, group.Lanes, group.Generation, group.Controller ?? "-"));
            }

            foreach (var path in diskPaths)
                s.Append("  ").Append(path).Append("\r\n");
            return s.ToString();
        }
    }
}
