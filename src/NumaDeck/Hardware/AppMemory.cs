using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// Memory and graphics card use of one app, adding up its processes. Sizes in bytes.
    /// </summary>
    internal class AppMemory
    {
        public string Key, Name, ExeName, Path;
        public readonly List<uint> Pids = new List<uint>();

        /// <summary>RAM used only by this app, as in the Memory column of Task Manager.</summary>
        public long Ram;

        /// <summary>Memory of the graphics card, and RAM lent to it.</summary>
        public long Vram, SharedVram;

        /// <summary>Load on the busiest graphics card, in percent.</summary>
        public double GpuPercent;

        /// <summary>PCI bus of the card it uses the most; -1 for none.</summary>
        public int GpuBus = -1;

        /// <summary>Part of Windows, so it cannot be ended here.</summary>
        public bool IsSystem;
    }
}
