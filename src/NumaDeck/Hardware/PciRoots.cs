using System;
using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// Where the PCI Express buses of the second processor start. Each processor owns one or more root buses, numbered in order, so the
    /// first half belongs to the first processor. Used when Windows does not say where a card is, as with NUMA off.
    /// </summary>
    internal static class PciRoots
    {
        /// <summary>On dual Xeon boards the buses are usually split in the middle: 0 to 127 and 128 to 255.</summary>
        private const int UsualStart = 128;

        public static int ReadStartOfSecondCpu() => FindStartOfSecondCpu(DriverDetails.ReadAllDevices());

        public static int FindStartOfSecondCpu(List<Device> devices)
        {
            try
            {
                var roots = new HashSet<int>();
                foreach (var device in devices)
                {
                    // PNP0A08 is a PCI Express root and PNP0A03 a PCI one.
                    if (!device.Id.StartsWith(@"ACPI\PNP0A08", StringComparison.OrdinalIgnoreCase)
                        && !device.Id.StartsWith(@"ACPI\PNP0A03", StringComparison.OrdinalIgnoreCase))
                        continue;
                    int first = int.MaxValue;
                    foreach (var child in device.Children)
                    {
                        int bus = MachineInfo.BusOf(child.NodeId);
                        if (bus >= 0)
                            first = Math.Min(first, bus);
                    }

                    if (first != int.MaxValue)
                        roots.Add(first);
                }

                return StartOfSecondCpu(new List<int>(roots));
            }
            catch (Exception e)
            {
                Suppressed.Note(e);
                return UsualStart;
            }
        }

        internal static int StartOfSecondCpu(List<int> roots)
        {
            if (roots.Count < 2 || roots.Count % 2 != 0)
                return UsualStart;
            roots.Sort();
            return roots[roots.Count / 2];
        }
    }
}
