using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// What the hardware map shows about the RAM of one CPU.
    /// </summary>
    internal class RamView
    {
        public string Line1, Line2, Tip;
        public int Channels, MaxChannels;
        public List<bool> Modules = new List<bool>();
        public bool HasEmptyChannels;
    }
}
