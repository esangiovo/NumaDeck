
namespace NumaDeck
{
    /// <summary>
    /// PCI Express link of a card: lanes and generation in use, and what each side supports.
    /// </summary>
    internal class PcieLink
    {
        public int Lanes, MaxLanes, SlotLanes, Generation, MaxGeneration, SlotGeneration;
        public bool IsInternal, IsEstimated;
        public int CpuGeneration;
    } // Lanes in use, of the card and of the slot; PCIe generation.
}
