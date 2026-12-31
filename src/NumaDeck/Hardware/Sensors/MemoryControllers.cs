using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace NumaDeck
{
    /// <summary>
    /// Temperature of each memory module, as the memory controllers of the processor measure it. Only for the processors of the LGA 2011-3
    /// socket (Haswell-E and Broadwell-E), where the modules are attached to the processor and no signed module of PawnIO reaches them.
    /// The registers come from a CPU-Z report.
    /// </summary>
    internal static class MemoryControllers
    {
        // Offsets in the configuration space of the devices of each channel.
        private const int Slots = 3, TemperatureOffset = 0x150, SlotOffset = 0x80;

        /// <summary>By the low byte of the device ID: the part of the channel that measures and the one that knows which slots are in use.</summary>
        private static readonly int[][] Channels =
        {
            new[] { 0xB0, 0xAA }, new[] { 0xB1, 0xAB }, new[] { 0xB4, 0xAC }, new[] { 0xB5, 0xAD },
            new[] { 0xD0, 0x6A }, new[] { 0xD1, 0x6B }, new[] { 0xD4, 0x6C }, new[] { 0xD5, 0x6D }
        };

        /// <param name="identifier">What Windows says of the processor, such as "Intel64 Family 6 Model 79 Stepping 1".</param>
        public static bool AreIn(string identifier) => Regex.IsMatch(identifier ?? "", @"Family 6 Model (63|79)\b");

        /// <summary>One list for each processor, with the modules in the order of the channels.</summary>
        public static List<List<Temperature>> Parse(string report)
        {
            const double UsualLimit = 85;
            var found = new List<List<Temperature>>();
            foreach (var bus in ReadDevices(report))
            {
                var modules = new List<Temperature>();
                foreach (var channel in Channels)
                {
                    byte[] sensor, slots;
                    if (!bus.Value.TryGetValue(channel[0], out sensor) || !bus.Value.TryGetValue(channel[1], out slots))
                        continue;
                    for (int i = 0; i < Slots; i++)
                    {
                        bool isUsed = (slots[SlotOffset + i * 4 + 1] & 0x40) != 0;
                        var value = isUsed ? Temperature.Create(sensor[TemperatureOffset + i * 4], 0, UsualLimit) : null;
                        if (value != null)
                            modules.Add(value);
                    }
                }

                if (modules.Count > 0)
                    found.Add(modules);
            }

            return found;
        }

        /// <summary>Registers of the devices of these processors, by bus and then by the low byte of the ID. Each processor has its own bus.</summary>
        private static SortedDictionary<int, Dictionary<int, byte[]>> ReadDevices(string report)
        {
            const int Size = 512, RowSize = 16;
            var place = new Regex(@"^Location\s+bus (\d+) ", RegexOptions.IgnoreCase);
            var row = new Regex(@"^\s+([0-9A-F]{2,3})\s+((?:[0-9A-F]{2}\s+){16})$", RegexOptions.IgnoreCase);
            var buses = new SortedDictionary<int, Dictionary<int, byte[]>>();
            int bus = -1;
            byte[] device = null;
            foreach (var line in report.Split('\n'))
            {
                var m = place.Match(line);
                if (m.Success)
                {
                    bus = int.Parse(m.Groups[1].Value);
                    device = null;
                    continue;
                }

                if (bus < 0 || !(m = row.Match(line)).Success)
                    continue;
                int offset = int.Parse(m.Groups[1].Value, NumberStyles.HexNumber);
                if (offset + RowSize > Size)
                    continue;
                if (offset == 0)
                    device = new byte[Size];
                if (device == null)
                    continue;
                var bytes = m.Groups[2].Value.Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < RowSize; i++)
                    device[offset + i] = byte.Parse(bytes[i], NumberStyles.HexNumber);
                bool isFromTheseProcessors = device[0] == 0x86 && device[1] == 0x80 && (device[3] == 0x2F || device[3] == 0x6F);
                if (offset != 0 || !isFromTheseProcessors)
                    continue;
                if (!buses.ContainsKey(bus))
                    buses[bus] = new Dictionary<int, byte[]>();
                buses[bus][device[2]] = device; // The next lines fill the rest.
            }

            return buses;
        }
    }
}
