namespace NumaDeck
{
    /// <summary>
    /// What the hardware map shows about one graphics card.
    /// </summary>
    internal class GpuView
    {
        public string Name;
        public int Cpu;
        public double Load, Vram, Total, ProgramsVram;
        public bool HostsGames, IsVramConsistent;
        public int Lanes, LanesMax, Bus;
        public string LinkText, LinkTip;

        /// <summary>Null if unknown.</summary>
        public Temperature Temperature, MemoryTemperature, HotspotTemperature;

        /// <summary>AMD, NVIDIA or Intel; null for others.</summary>
        public string Maker;
    }
}
