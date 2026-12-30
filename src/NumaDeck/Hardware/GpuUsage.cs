
namespace NumaDeck
{
    /// <summary>
    /// Load and memory of one graphics card.
    /// </summary>
    internal class GpuUsage
    {
        public double Load, Vram, ProgramsVram;
        public bool IsVramConsistent = true;

        /// <summary>Null if the driver does not say.</summary>
        public Temperature Temperature;

        /// <summary>Of the video memory and of the hottest point of the chip; null if the driver does not say.</summary>
        public Temperature MemoryTemperature, HotspotTemperature;

        /// <summary>Turns per minute; 0 if stopped or unknown.</summary>
        public int FanRpm;
    } // Percent and GB.
}
