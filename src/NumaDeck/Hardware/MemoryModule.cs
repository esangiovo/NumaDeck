
namespace NumaDeck
{
    /// <summary>
    /// One memory slot and the module in it.
    /// </summary>
    internal class MemoryModule
    {
        public string Slot, Bank, Brand, Model, Kind;
        public int Megabytes, RatedSpeed, CurrentSpeed, Ranks, Cpu = -1, Millivolts;
        public string Channel;
        public bool HasEcc, IsRegistered;
        public bool IsPopulated => Megabytes > 0;
    }
}
