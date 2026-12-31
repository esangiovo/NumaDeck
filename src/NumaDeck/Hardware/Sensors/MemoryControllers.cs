using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace NumaDeck
{
    /// <summary>
    /// Temperature of the memory of the Xeon and Core X processors, which measure it themselves: the sensors are behind the processor, where
    /// no signed module of PawnIO reaches them yet. The registers come from a CPU-Z report.
    /// </summary>
    internal static class MemoryControllers
    {
        // Offsets in the configuration space of the devices of each channel.
        private const double UsualLimit = 85;
        private const int Slots = 3, TemperatureOffset = 0x150, SlotOffset = 0x80;

        /// <summary>Haswell and Broadwell, slot by slot. By the low byte of the device ID: the part of the channel that measures and the one that knows which slots are in use.</summary>
        private static readonly int[][] Channels =
        {
            new[] { 0xB0, 0xAA }, new[] { 0xB1, 0xAB }, new[] { 0xB4, 0xAC }, new[] { 0xB5, 0xAD },
            new[] { 0xD0, 0x6A }, new[] { 0xD1, 0x6B }, new[] { 0xD4, 0x6C }, new[] { 0xD5, 0x6D }
        };

        /// <summary>The others, channel by channel: ID of the power control unit and where it keeps each temperature. Empty channels say 0.</summary>
        private static readonly Dictionary<int, int[]> PowerUnits = new Dictionary<int, int[]>
        {
            { 0x3CC0, new[] { 0x60, 0x61, 0x62, 0x63 } }, // Sandy Bridge
            { 0x0EC0, new[] { 0x60, 0x61, 0x62, 0x63 } }, // Ivy Bridge
            { 0x345A, new[] { 0xC8, 0xC9, 0xCC, 0xCD, 0xD0, 0xD1, 0xD4, 0xD5 } }, // Ice Lake
            { 0x325A, new[] { 0xC8, 0xC9, 0xCC, 0xCD, 0xD0, 0xD1, 0xD4, 0xD5 } } // Sapphire Rapids and Emerald Rapids
        };

        /// <param name="identifier">What Windows says of the processor, such as "Intel64 Family 6 Model 79 Stepping 1".</param>
        public static bool AreIn(string identifier) => Regex.IsMatch(identifier ?? "", @"Family 6 Model (45|62|63|79|106|143|207)\b");

        /// <summary>One list for each processor, with the modules in the order of the channels.</summary>
        public static List<List<Temperature>> Parse(string report)
        {
            var found = new List<List<Temperature>>();
            foreach (var bus in ReadDevices(report))
            {
                var modules = new List<Temperature>();
                foreach (var channel in Channels)
                {
                    byte[] sensor = Find(bus.Value, channel[0]), slots = Find(bus.Value, channel[1]);
                    if (sensor == null || slots == null)
                        continue;
                    for (int i = 0; i < Slots; i++)
                    {
                        bool isUsed = (slots[SlotOffset + i * 4 + 1] & 0x40) != 0;
                        var value = isUsed ? Temperature.Create(sensor[TemperatureOffset + i * 4], 0, UsualLimit) : null;
                        if (value != null)
                            modules.Add(value);
                    }
                }

                foreach (var unit in PowerUnits)
                {
                    byte[] registers;
                    if (!bus.Value.TryGetValue(unit.Key, out registers))
                        continue;
                    foreach (int offset in unit.Value)
                    {
                        var value = Temperature.Create(registers[offset], 0, UsualLimit);
                        if (value != null)
                            modules.Add(value);
                    }
                }

                if (modules.Count > 0)
                    found.Add(modules);
            }

            return found;
        }

        /// <summary>The same device in Haswell and in Broadwell; null if it is not there.</summary>
        private static byte[] Find(Dictionary<int, byte[]> devices, int lowByte)
        {
            byte[] registers;
            return devices.TryGetValue(0x2F00 | lowByte, out registers) || devices.TryGetValue(0x6F00 | lowByte, out registers) ? registers : null;
        }

        /// <summary>Registers of the Intel devices, by bus and then by ID. Each processor has a bus of its own.</summary>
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
                bool isIntel = device[0] == 0x86 && device[1] == 0x80;
                if (offset != 0 || !isIntel)
                    continue;
                if (!buses.ContainsKey(bus))
                    buses[bus] = new Dictionary<int, byte[]>();
                buses[bus][device[3] << 8 | device[2]] = device; // The next lines fill the rest.
            }

            return buses;
        }
    }
}
