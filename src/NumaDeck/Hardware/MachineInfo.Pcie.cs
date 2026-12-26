using System;
using System.Collections.Generic;
using System.Text;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class MachineInfo
    {
        private static int ReadProperty(uint node, Guid g, uint pid, out uint t, out uint n, out int v)
        {
            var k = new DEVPROPKEY
            {
                Fmt = g,
                Pid = pid
            };
            n = 16;
            v = -1;
            var b = new byte[16];
            int e = PropNova(node, ref k, out t, b, ref n, 0);
            if (e == 0)
                v = n >= 4 ? BitConverter.ToInt32(b, 0) : n == 2 ? BitConverter.ToUInt16(b, 0) : n == 1 ? b[0] : -1;
            return e;
        }

        /// <summary>PCI bus of a device, or a negative number if it has none.</summary>
        internal static int BusOf(uint node) => ReadNumber(node, DeviceGuid, 23);

        private static int ReadNumber(uint node, Guid g, uint pid)
        {
            uint t, n;
            int v;
            return ReadProperty(node, g, pid, out t, out n, out v) == 0 ? v : -1;
        }

        private int LinkValue(uint node, uint pid)
        {
            int v = ReadNumber(node, PciGuid, pid);
            if (v > 0)
                return v;
            int bus = ReadNumber(node, DeviceGuid, 23), end = ReadNumber(node, DeviceGuid, 30);
            int[] t;
            return bus >= 0 && end >= 0 && linkByAddress.TryGetValue(bus << 8 | (end >> 16 & 31) << 3 | end & 7, out t) ? t[pid - 9] : -1;
        }

        private static int GenerationOf(string gigatransfers)
        {
            double v = ParseNumber(gigatransfers);
            return v >= 60 ? 6 : v >= 30 ? 5 : v >= 15 ? 4 : v >= 7 ? 3 : v >= 4 ? 2 : v > 0 ? 1 : -1;
        }

        private static bool IsPci(uint node) => Id(node).StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase);

        // The card's driver and Windows come first. The stored CPU-Z reading only fills in what is missing.
        private PcieLink ResolveLink(GpuDevice g)
        {
            PcieLink e = LinkFromPath(g.Id), chip = ChipLink(g.Id);
            int l, v;
            bool wasRead = GpuLinkReader.Read(g, out l, out v);
            if (chip == null && !wasRead)
                return e;
            if (e != null && !e.IsInternal && !wasRead)
            {
                e.CpuGeneration = CpuPcieGeneration;
                return e;
            }

            var r = new PcieLink
            {
                CpuGeneration = CpuPcieGeneration,
                SlotLanes = e == null ? 0 : e.SlotLanes,
                SlotGeneration = e == null ? 0 : e.SlotGeneration,
                MaxLanes = chip == null ? l : chip.MaxLanes,
                MaxGeneration = chip == null ? v : chip.MaxGeneration
            };
            r.Lanes = wasRead ? (chip == null ? l : Math.Min(l, chip.Lanes)) : chip.Lanes;
            int ceiling = r.SlotGeneration > 0 ? r.SlotGeneration : CpuPcieGeneration;
            r.Generation = wasRead && v > 0 ? v : e != null ? e.Generation : -1;
            if (ceiling > 0 && r.Generation > ceiling)
                r.Generation = ceiling;
            if (r.Generation <= 0 && ceiling > 0 && r.MaxGeneration > 0)
            {
                r.Generation = Math.Min(ceiling, r.MaxGeneration);
                r.IsEstimated = true;
            }

            r.IsInternal = !wasRead && (e == null || e.IsInternal);
            return r;
        }

        private PcieLink ChipLink(string id)
        {
            uint node;
            if (Localizar(out node, id, 0) != 0)
                return null;
            var e = new PcieLink
            {
                Lanes = ReadNumber(node, PciGuid, 10),
                Generation = ReadNumber(node, PciGuid, 9),
                MaxLanes = ReadNumber(node, PciGuid, 12),
                MaxGeneration = ReadNumber(node, PciGuid, 11)
            };
            return e.Lanes > 0 ? e : null;
        }

        private PcieLink LinkFromPath(string id)
        {
            uint node;
            if (Localizar(out node, id, 0) != 0)
                return null;
            uint chip = node, endpoint = node, parent, rootPort = 0;
            for (int i = 0; i < 12; i++)
            {
                if (PaiDe(out parent, node, 0) != 0 || !IsPci(parent))
                    break;
                endpoint = node;
                node = parent;
                rootPort = parent;
            }

            // Some cards have their own PCIe switch: the link to the CPU is that of the first device after the slot, not the chip's.
            var e = new PcieLink
            {
                Lanes = LinkValue(endpoint, 10),
                Generation = LinkValue(endpoint, 9),
                MaxLanes = LinkValue(chip, 12),
                MaxGeneration = LinkValue(chip, 11)
            };
            if (rootPort != 0)
            {
                e.SlotLanes = Math.Max(0, LinkValue(rootPort, 12));
                e.SlotGeneration = Math.Max(0, LinkValue(rootPort, 11));
                if (e.Lanes <= 0)
                    e.Lanes = LinkValue(rootPort, 10);
                if (e.Generation <= 0)
                    e.Generation = LinkValue(rootPort, 9);
            }

            if (e.Lanes <= 0)
            {
                e.Lanes = LinkValue(chip, 10);
                e.Generation = -1;
                e.IsInternal = true;
            }

            return e.Lanes > 0 ? e : null;
        }

        private static void CollectLeaves(Device a, List<Device> l)
        {
            if (a.Service != null && a.Service.Equals("pci", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var f in a.Children)
                    CollectLeaves(f, l);
            }
            else
                l.Add(a);
        }

        private void ReadLanes(List<GpuDevice> gpus)
        {
            var l = new List<LaneUsage>();
            var all = DriverDetails.ReadAllDevices();
            Chipset = Motherboard.FindChipset(all.ConvertAll(x => x.Name));
            int secondCpu = cpus > 1 ? PciRoots.FindStartOfSecondCpu(all) : int.MaxValue;
            var ids = new HashSet<uint>();
            foreach (var a in all)
            {
                if (a.Id.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase))
                    ids.Add(a.NodeId);
            }

            foreach (var a in all)
            {
                if (!ids.Contains(a.NodeId) || ids.Contains(a.Parent) || a.Children.Count == 0)
                    continue;
                int slot = Math.Max(0, LinkValue(a.NodeId, 12));
                var f = new List<Device>();
                foreach (var x in a.Children)
                    CollectLeaves(x, f);
                if (f.Count == 0)
                    continue;
                var g = gpus.Find(p => f.Exists(x => x.Id.Equals(p.Id, StringComparison.OrdinalIgnoreCase)));
                int uses = LinkValue(a.Children[0].NodeId, 10);
                if (uses <= 0)
                    uses = LinkValue(a.NodeId, 10);
                if (uses <= 0)
                    uses = LinkValue(f[0].NodeId, 10);
                if (uses <= 0)
                    continue;
                int generation = LinkValue(a.Children[0].NodeId, 9);
                if (generation <= 0)
                    generation = LinkValue(a.NodeId, 9);
                if (generation <= 0 && f.Count > 0 && f[0].Parent == a.NodeId)
                    generation = LinkValue(f[0].NodeId, 9);
                PcieLink eg;
                if (g != null && GpuLinks.TryGetValue(g.Bus, out eg))
                {
                    uses = eg.Lanes;
                    generation = eg.Generation;
                }

                var pr = f[0];
                string name = g != null
                    ? g.Name
                    : pr.Service != null && pr.Service.Equals("stornvme", StringComparison.OrdinalIgnoreCase) && pr.Children.Count > 0
                    ? pr.Children[0].Name
                    : pr.Name;
                int node = ReadNumber(a.NodeId, NumaGuid, 3), bus = ReadNumber(a.Children[0].NodeId, DeviceGuid, 23),
                    cpu = g != null ? g.Cpu : node >= 0 && node < cpus && cpus > 1 ? node : cpus == 1 ? 0 : bus >= 0 ? (bus >= secondCpu ? 1 : 0)
                        : -1;
                l.Add(new LaneUsage { Name = name, Lanes = uses, SlotLanes = slot, Generation = generation, Cpu = cpu, NodeId = a.NodeId,
                    IsChipset = IsChipsetPort(a.Name, a.Id, BusOf(a.NodeId), ReadNumber(a.NodeId, DeviceGuid, 30)) });
            }

            l.Sort((a, b) => b.Lanes.CompareTo(a.Lanes));
            Lanes = l;
            var disks = PhysicalDisk.FindAll();
            diskPaths = StorageMap.DescribePaths(all, device => PhysicalDisk.NumberOfDevice(device.Id));
            Storage = StorageMap.Build(all, l, device => disks.Find(x => x.Number == PhysicalDisk.NumberOfDevice(device.Id)));
        }

        /// <summary>
        /// Some names tell. For the others: Intel puts the root ports of the chipset on bus 0, from device 26 on, and those of the
        /// processor below that or on other buses.
        /// </summary>
        /// <param name="address">Device number in the upper 16 bits and function in the lower ones.</param>
        internal static bool IsChipsetPort(string name, string id, int bus, int address)
        {
            const int FirstDeviceOfChipset = 26;
            foreach (var word in new[] { "chipset", "C610", "PCH" })
            {
                if (name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return id.IndexOf("VEN_8086", StringComparison.OrdinalIgnoreCase) >= 0 && bus == 0 && address >> 16 >= FirstDeviceOfChipset;
        }

        public void Step(List<GpuDevice> gpus)
        {
            gpuIds = gpus.ConvertAll(g => g.Id);
            try
            {
                var d = new Dictionary<int, PcieLink>();
                foreach (var g in gpus)
                {
                    var e = ResolveLink(g);
                    if (e != null)
                        d[g.Bus] = e;
                }

                GpuLinks = d;
                if ((DateTime.Now - lanesReadAt).TotalSeconds > 60)
                {
                    lanesReadAt = DateTime.Now;
                    ReadLanes(gpus);
                }
            }
            catch (Exception e)
            {
                PciError = e.GetType().Name + ": " + e.Message;
            }
        }

        private string DescribePath(string id)
        {
            var s = new StringBuilder();
            uint node, parent;
            int e = Localizar(out node, id, 0);
            if (e != 0)
                return T("  {0} not found ({1})\r\n", id, e);
            for (int i = 0; i < 12; i++)
            {
                s.Append("  " + Id(node) + ":");
                for (uint p = 9; p <= 12; p++)
                {
                    uint t, n;
                    int v;
                    int r = ReadProperty(node, PciGuid, p, out t, out n, out v);
                    s.Append(" " + p + "=" + (r == 0 ? v + "(t" + t + ",n" + n + ")" : T("error {0}", r)));
                }

                s.Append("\r\n");
                if (PaiDe(out parent, node, 0) != 0 || !IsPci(parent))
                    break;
                node = parent;
            }

            return s.ToString();
        }

        public static string FormatGeneration(int g) => g <= 0 ? "PCIe" : "PCIe " + g + ".0";

        public List<LaneUsage> LanesOf(int cpu) => Lanes.FindAll(x => x.Cpu == cpu && !x.IsChipset);
    }
}
