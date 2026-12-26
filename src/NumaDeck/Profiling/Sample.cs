
namespace NumaDeck
{
    /// <summary>
    /// Work done by one process, module or thread during a measurement.
    /// </summary>
    internal class Sample
    {
        public uint Pid, Tid;
        public int N;
    }
}
