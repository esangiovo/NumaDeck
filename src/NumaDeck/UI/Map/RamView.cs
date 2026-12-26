using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// What the hardware map shows about the RAM of one CPU.
    /// </summary>
    internal class RamView
    {
        public string Line1, Line2, Tip;

        /// <summary>Something wrong with the memory, in a few words; null if all is well.</summary>
        public string Warning;
        public int Channels, MaxChannels;
        public List<bool> Modules = new List<bool>();
        public bool HasEmptyChannels;

        /// <summary>With the RAM shared between the CPUs: the slots next to each one, because the board does not change with NUMA off.</summary>
        public List<List<bool>> ModulesByCpu = new List<List<bool>>();
    }
}
