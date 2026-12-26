
namespace NumaDeck
{
    /// <summary>
    /// RAM of one NUMA node.
    /// </summary>
    internal class NodeMemory
    {
        public int Cpu;
        public double Total, Used;
    } // GB. Cpu -1: a single pool shared by all.
}
