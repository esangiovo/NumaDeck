using System;
using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// Follows each disk up through its controller to the processor, or to the chipset, it is attached to.
    /// </summary>
    internal static class StorageMap
    {
        /// <param name="devices">Every present device.</param>
        /// <param name="lanes">Links of the root ports, which are where the lanes of a processor or of the chipset start.</param>
        /// <param name="findDisk">Reads the disk of a device; null if it has none, such as an empty card reader.</param>
        public static List<StorageGroup> Build(List<Device> devices, List<LaneUsage> lanes, Func<Device, PhysicalDisk> findDisk)
        {
            var byNode = new Dictionary<uint, Device>();
            devices.ForEach(x => byNode[x.NodeId] = x);
            var groups = new Dictionary<uint, StorageGroup>();
            foreach (var device in devices)
            {
                if (!"disk".Equals(device.Service, StringComparison.OrdinalIgnoreCase))
                    continue;
                var path = PciPathOf(device, byNode);
                // Virtual disks and storage pools are not attached to anything.
                var disk = path.Count == 0 ? null : findDisk(device);
                if (disk == null)
                    continue;
                var link = lanes.Find(x => x.NodeId == path[path.Count - 1].NodeId);
                bool isNvme = disk.Kind.StartsWith("NVMe", StringComparison.Ordinal);
                // Without a root port the controller is built in: the SATA and USB ones are in the chipset.
                bool isChipset = link == null ? !isNvme : link.IsChipset || path.Exists(IsAmdChipset);
                uint key = isChipset ? 0 : path[0].NodeId;
                StorageGroup group;
                if (!groups.TryGetValue(key, out group))
                {
                    groups[key] = group = new StorageGroup
                    {
                        IsChipset = isChipset,
                        // The chipset hangs from the first processor.
                        Cpu = isChipset || link == null ? 0 : Math.Max(0, link.Cpu),
                        Lanes = isChipset || link == null ? 0 : link.Lanes,
                        Generation = isChipset || link == null ? 0 : link.Generation,
                        Controller = isChipset || isNvme ? null : path[0].Name
                    };
                }

                group.Disks.Add(disk);
            }

            var result = new List<StorageGroup>(groups.Values);
            result.ForEach(x => x.Disks.Sort((a, b) => a.Number.CompareTo(b.Number)));
            result.Sort((a, b) => a.IsChipset != b.IsChipset ? (a.IsChipset ? -1 : 1) : a.Disks[0].Number.CompareTo(b.Disks[0].Number));
            return result;
        }

        /// <summary>One line for each disk, with its number and the IDs from it up. Without the last part, which may have a serial number.</summary>
        public static List<string> DescribePaths(List<Device> devices, Func<Device, int> numberOf)
        {
            var byNode = new Dictionary<uint, Device>();
            devices.ForEach(x => byNode[x.NodeId] = x);
            var lines = new List<string>();
            foreach (var device in devices)
            {
                if (!"disk".Equals(device.Service, StringComparison.OrdinalIgnoreCase))
                    continue;
                var ids = new List<string>();
                Device current = device, parent;
                while (byNode.TryGetValue(current.Parent, out parent) && parent != current)
                {
                    ids.Add(WithoutInstance(parent.Id));
                    current = parent;
                }

                lines.Add(numberOf(device) + " | " + WithoutInstance(device.Id) + " < " + string.Join(" < ", ids));
            }

            return lines;
        }

        private static string WithoutInstance(string id)
        {
            int end = id.LastIndexOf('\\');
            return end > 0 ? id.Substring(0, end) : id;
        }

        /// <summary>PCI devices above the disk, from its controller to the root port.</summary>
        private static List<Device> PciPathOf(Device device, Dictionary<uint, Device> byNode)
        {
            var path = new List<Device>();
            Device parent;
            while (byNode.TryGetValue(device.Parent, out parent) && parent != device)
            {
                bool isPci = parent.Id.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase);
                if (isPci)
                    path.Add(parent);
                else if (path.Count > 0)
                    break;
                device = parent;
            }

            return path;
        }

        /// <summary>The bridges and controllers of the AMD chipsets for desktops.</summary>
        private static bool IsAmdChipset(Device device) => device.Id.IndexOf("VEN_1022&DEV_43", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
