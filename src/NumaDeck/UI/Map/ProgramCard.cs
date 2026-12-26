
namespace NumaDeck
{
    /// <summary>
    /// One program on the hardware map, adding up all of its processes.
    /// </summary>
    internal class ProgramCard
    {
        public string Name, Title, Path, Situation, Reason;
        public int Instances, WorkOnCpu0, WorkOnCpu1, Target;
        public bool IsGame, IsReadOnly, IsMeasured;
        public double[] Cpu, GpuPercent, Memory; // TargetSocket -1: belongs to no CPU. IsReadOnly: no actions.

        public double AddUp
        {
            get
            {
                double s = 0;
                foreach (var x in Cpu)
                    s += x;
                foreach (var x in GpuPercent)
                    s += x;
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
