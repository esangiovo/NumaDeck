using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NumaDeck
{
    /// <summary>
    /// Finds the processor and the channel of each memory slot. There is no standard for the names of the slots, so several clues are
    /// tried, from the most explicit to the weakest, and one only counts if it splits all the slots evenly between the processors.
    /// </summary>
    internal static class MemoryLayout
    {
        /// <summary>Such as "CPU1_DIMM_A1", "PROC 2 DIMM 4" and "Socket0".</summary>
        private static readonly Regex Processor = new Regex(@"(?:CPU|SOCKET|PROC(?:ESSOR)?)[ _#-]*(\d)");

        /// <summary>Such as "P1-DIMMA1" and "P0_Node0_Channel0_Dimm0".</summary>
        private static readonly Regex ShortProcessor = new Regex(@"(?:^|[^A-Z0-9])P(\d)(?:[^0-9]|$)");

        /// <summary>A node may be a processor or one of its memory controllers.</summary>
        private static readonly Regex Node = new Regex(@"NODE[ _-]*(\d)");

        private static readonly Regex Controller = new Regex(@"(?:CONTROLLER|\bMC)[ _-]*(\d)");
        private static readonly Regex ExplicitChannel = new Regex(@"(?:CHANNEL|CHAN|\bCH)[ _-]*([A-P](?![A-Z])|\d)");

        private static readonly Regex[] ChannelLetters =
        {
            new Regex(@"DIMM[ _-]*([A-P])[ _-]*\d?(?![A-Z])"),
            new Regex(@"(?:^|[ _|-])([A-P])[ _-]?\d{1,2}(?:$|[ _|-])")
        };

        /// <summary>Fills in Cpu and Channel. Returns true if the processors were only estimated from the order of the slots.</summary>
        /// <param name="modules">In the order of the BIOS, empty slots included.</param>
        public static bool Assign(List<MemoryModule> modules, int cpus)
        {
            foreach (var m in modules)
            {
                m.Channel = FindChannel(TextOf(m));
                m.Cpu = cpus < 2 ? 0 : -1;
            }

            if (cpus < 2 || modules.Count == 0)
                return false;
            bool isKnown = Split(modules, cpus, m => NumberIn(Processor, m)) || Split(modules, cpus, m => NumberIn(ShortProcessor, m))
                || Split(modules, cpus, m => m.Array) || Split(modules, cpus, m => NumberIn(Node, m));
            if (!isKnown && SplitRepeatedNames(modules, cpus))
                return true;
            if (!isKnown && Split(modules, cpus, m => m.Channel == null || !char.IsLetter(m.Channel[0]) ? -1 : m.Channel[0]))
            {
                isKnown = true;
                ForgetLettersOfProcessors(modules);
            }

            if (isKnown)
                return false;
            var order = 0;
            return modules.Count % cpus == 0 && Split(modules, cpus, m => order++);
        }

        /// <summary>
        /// Puts the values in order and gives an equal share of them to each processor: with two processors, controllers 1 to 4 become
        /// 1 and 2 for the first one, 3 and 4 for the second.
        /// </summary>
        /// <param name="clue">Returns a negative number if the slot does not have this clue.</param>
        private static bool Split(List<MemoryModule> modules, int cpus, Func<MemoryModule, int> clue)
        {
            var values = modules.ConvertAll(m => clue(m));
            var distinct = new List<int>(new HashSet<int>(values));
            distinct.Sort();
            if (distinct[0] < 0 || distinct.Count < cpus || distinct.Count % cpus != 0)
                return false;
            for (int i = 0; i < modules.Count; i++)
                modules[i].Cpu = distinct.IndexOf(values[i]) * cpus / distinct.Count;
            return true;
        }

        /// <summary>If every name appears once for each processor (A1, B1, A1, B1), the first time is the first processor.</summary>
        private static bool SplitRepeatedNames(List<MemoryModule> modules, int cpus)
        {
            var seen = new Dictionary<string, int>();
            foreach (var m in modules)
            {
                int count;
                seen.TryGetValue(TextOf(m), out count);
                m.Cpu = count;
                seen[TextOf(m)] = count + 1;
            }

            if (seen.Count > 1 && new List<int>(seen.Values).TrueForAll(count => count == cpus))
                return true;
            modules.ForEach(m => m.Cpu = -1);
            return false;
        }

        /// <summary>On some boards, such as Dell servers, the letter is the processor (A1 to A12, B1 to B12) and not the channel.</summary>
        private static void ForgetLettersOfProcessors(List<MemoryModule> modules)
        {
            const int MostSlotsPerChannel = 3;
            var slots = new Dictionary<string, int>();
            foreach (var m in modules)
            {
                int count;
                slots.TryGetValue(m.Channel, out count);
                slots[m.Channel] = count + 1;
            }

            foreach (var count in slots.Values)
            {
                if (count > MostSlotsPerChannel)
                {
                    modules.ForEach(m => m.Channel = null);
                    return;
                }
            }
        }

        private static string FindChannel(string text)
        {
            var channel = ExplicitChannel.Match(text);
            for (int i = 0; !channel.Success && i < ChannelLetters.Length; i++)
                channel = ChannelLetters[i].Match(text);
            if (!channel.Success)
                return null;
            // Two controllers in the same processor may each have a channel A.
            var controller = Controller.Match(text);
            return channel.Groups[1].Value + (controller.Success ? controller.Groups[1].Value : "");
        }

        private static int NumberIn(Regex pattern, MemoryModule module)
        {
            var match = pattern.Match(TextOf(module));
            return match.Success ? match.Groups[1].Value[0] - '0' : -1;
        }

        private static string TextOf(MemoryModule m) => ((m.Bank ?? "") + " | " + (m.Slot ?? "")).ToUpperInvariant();
    }
}
