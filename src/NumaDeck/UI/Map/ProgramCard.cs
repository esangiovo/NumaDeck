using System;
using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// One program on the hardware map, adding up all of its processes.
    /// </summary>
    internal class ProgramCard
    {
        /// <summary>To compare disks with percents: 10 MB/s is worth one point, up to 20.</summary>
        private const double BytesPerPoint = 10 * 1024 * 1024, MostDiskWeight = 20;

        public string Name, Title, Path, Situation, Reason;
        public int Instances, WorkOnCpu0, WorkOnCpu1, Target;
        public bool IsGame, IsReadOnly, IsMeasured;
        /// <summary>RAM of all of its processes, in MB.</summary>
        public double Ram;

        public double[] Cpu, GpuPercent, Memory; // TargetSocket -1: belongs to no CPU. IsReadOnly: no actions.

        /// <summary>Bytes per second on each disk, by the number of the disk.</summary>
        public readonly Dictionary<int, double> Disks = new Dictionary<int, double>();

        /// <summary>How much it is using of everything, to show the busiest programs first.</summary>
        public double AddUp
        {
            get
            {
                double s = Sum(Cpu) + Sum(GpuPercent);
                foreach (var x in Disks.Values)
                    s += Math.Min(MostDiskWeight, x / BytesPerPoint);
                return s;
            }
        }

        public double CpuTotal => Sum(Cpu);

        public double GpuBusiest
        {
            get
            {
                double most = 0;
                foreach (var x in GpuPercent)
                    most = Math.Max(most, x);
                return most;
            }
        }

        /// <summary>For List.Sort: the one that uses the most comes first. Rounded, so small changes do not shuffle the list.</summary>
        public static int Compare(ProgramCard a, ProgramCard b, ProgramOrder order)
        {
            int r = order == ProgramOrder.Cpu ? Largest(a.CpuTotal, b.CpuTotal, 0.1)
                : order == ProgramOrder.Ram ? Largest(a.Ram, b.Ram, 1)
                : order == ProgramOrder.Gpu ? Largest(a.GpuBusiest, b.GpuBusiest, 0.1) : 0;
            if (r == 0 && order == ProgramOrder.Gpu)
                r = Largest(a.MemoryTotal, b.MemoryTotal, 1);
            if (r == 0)
                r = Largest(a.AddUp, b.AddUp, 0.1);
            if (r == 0)
                r = Largest(a.MemoryTotal, b.MemoryTotal, 5);
            return r != 0 ? r : string.Compare(a.Title ?? a.Name, b.Title ?? b.Name, StringComparison.CurrentCultureIgnoreCase);
        }

        private static int Largest(double a, double b, double step) => Math.Round(b / step).CompareTo(Math.Round(a / step));

        private static double Sum(double[] values)
        {
            double s = 0;
            foreach (var x in values)
                s += x;
            return s;
        }

        public bool UsesGpu(int q) => GpuPercent[q] >= 0.3 || Memory[q] >= 0.5;

        /// <summary>Memory of the graphics cards, in MB.</summary>
        public double MemoryTotal => Sum(Memory);
    }
}
