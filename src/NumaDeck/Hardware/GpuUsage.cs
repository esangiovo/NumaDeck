
namespace NumaDeck
{
    /// <summary>
    /// Load and memory of one graphics card.
    /// </summary>
    internal class GpuUsage
    {
        public double Load, Vram, ProgramsVram;
        public bool IsVramConsistent = true;
    } // Percent and GB.
}
