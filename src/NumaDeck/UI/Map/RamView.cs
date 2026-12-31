using System.Collections.Generic;
using static NumaDeck.Localizer;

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

        /// <summary>Of the hottest module; null if unknown.</summary>
        public Temperature Temperature;

        /// <summary>In millions of transfers per second; 0 if unknown.</summary>
        public int Speed;

        /// <summary>Texts for the lines that link the RAM to a processor, from the longest to the shortest.</summary>
        /// <param name="processors">How many processors share these channels.</param>
        public string[] LinkTexts(int processors)
        {
            int used = Channels / processors, all = MaxChannels / processors;
            if (used <= 0)
                return new string[0];
            string count = used < all ? T("{0} of {1} channels", used, all) : used == 1 ? T("1 channel") : T("{0} channels", used);
            string shortest = "x" + used;
            return Speed <= 0 ? new[] { count, shortest }
                : new[] { T("{0}, up to {1} GB/s", count, MachineInfo.MemoryBandwidth(used, Speed).ToString("0.0")), count, shortest };
        }
        public List<bool> Modules = new List<bool>();
        public bool HasEmptyChannels;

        /// <summary>With the RAM shared between the CPUs: the slots next to each one, because the board does not change with NUMA off.</summary>
        public List<List<bool>> ModulesByCpu = new List<List<bool>>();
    }
}
