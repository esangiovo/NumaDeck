
namespace NumaDeck
{
    /// <summary>
    /// PCI Express lanes used by one device.
    /// </summary>
    internal class LaneUsage
    {
        public string Name;
        public int Lanes, SlotLanes, Generation, Cpu = -1;
        public bool IsChipset;
    }
}
