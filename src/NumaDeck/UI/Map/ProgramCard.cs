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
        public double[] Cpu, GpuPercent, Memory; // TargetSocket -1: belongs to no CPU. IsReadOnly: no actions.

        /// <summary>Bytes per second on each disk, by the number of the disk.</summary>
        public readonly Dictionary<int, double> Disks = new Dictionary<int, double>();

        /// <summary>How much it is using of everything, to show the busiest programs first.</summary>
        public double AddUp
        {
            get
            {
                double s = 0;
                foreach (var x in Cpu)
                    s += x;
                foreach (var x in GpuPercent)
                    s += x;
                foreach (var x in Disks.Values)
                    s += Math.Min(MostDiskWeight, x / BytesPerPoint);
                return s;
            }
        }

        public bool UsesGpu(int q) => GpuPercent[q] >= 0.3 || Memory[q] >= 0.5;

        public double MemoryTotal
        {
            get
            {
                double s = 0;
                foreach (var x in Memory)
                    s += x;
                return s;
            }
        }
    }
}
