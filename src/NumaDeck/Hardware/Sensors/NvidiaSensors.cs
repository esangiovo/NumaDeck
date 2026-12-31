using System;
using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// Video memory and hottest point of the NVIDIA cards that measure them. Their driver does not tell, so it comes from the PawnIO driver.
    /// </summary>
    internal sealed class NvidiaSensors : IDisposable
    {
        private const int MostFailures = 3, HotspotSensors = 6, MemorySensors = 48, MemoryHeader = 2;

        // Where these parts start to slow down or are close to it.
        private const double UsualMemoryLimit = 100, UsualHotspotLimit = 100;

        private readonly Dictionary<string, int> failures = new Dictionary<string, int>();
        private PawnIo module;
        private bool isMissing;

        public static bool IsNvidia(string deviceId) => (deviceId ?? "").IndexOf("VEN_10DE", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Fills what is missing in each card.</summary>
        public void Read(List<GpuDevice> cards, Dictionary<int, GpuUsage> usage)
        {
            foreach (var card in cards)
            {
                GpuUsage gpu;
                if (isMissing || !IsNvidia(card.Id) || !usage.TryGetValue(card.Bus, out gpu))
                    continue;
                if (module == null)
                    module = PawnIo.Load("Nvidia");
                isMissing = module == null;
                if (isMissing)
                    return;
                gpu.MemoryTemperature = gpu.MemoryTemperature
                    ?? DecodeMemory(Ask(card.Bus, "ioctl_read_memory_temperatures", MemorySensors + MemoryHeader));
                gpu.HotspotTemperature = gpu.HotspotTemperature
                    ?? DecodeHotspot(Ask(card.Bus, "ioctl_read_thermal_registers", HotspotSensors));
            }
        }

        /// <summary>Null if the card does not have these sensors. After some refusals it is not asked again.</summary>
        private long[] Ask(int bus, string function, int results)
        {
            string key = bus + function;
            int failed;
            failures.TryGetValue(key, out failed);
            if (failed >= MostFailures)
                return null;
            long[] values = null;
            // A busy bus says nothing about the card.
            if (HardwareLock.Run(HardwareLock.Pci, () => values = module.Run(function, results, bus, 0, 0)))
                failures[key] = values == null ? failed + 1 : 0;
            return values;
        }

        /// <summary>After two numbers of its own, one temperature for each sensor; the lowest number possible where there is none.</summary>
        internal static Temperature DecodeMemory(long[] values)
        {
            if (values == null || values[1] != MemorySensors)
                return null;
            int hottest = int.MinValue;
            for (int i = MemoryHeader; i < values.Length; i++)
                hottest = Math.Max(hottest, unchecked((int)values[i]));
            return hottest == int.MinValue ? null : Temperature.Create(hottest, 0, UsualMemoryLimit);
        }

        /// <summary>In parts of 256 of a degree, with one bit that says that the sensor is valid.</summary>
        internal static Temperature DecodeHotspot(long[] values)
        {
            const long IsValid = 1 << 30;
            if (values == null)
                return null;
            double hottest = 0;
            foreach (long value in values)
            {
                if ((value & IsValid) != 0)
                    hottest = Math.Max(hottest, (value & 0xFFFF) / 256.0);
            }

            return Temperature.Create(hottest, 0, UsualHotspotLimit);
        }

        public void Dispose()
        {
            if (module != null)
                module.Dispose();
            module = null;
            isMissing = false;
            failures.Clear();
        }
    }
}
