using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Sensors of the cards of AMD, from the library that comes with their driver (ADL). Without that driver it finds nothing.
    /// </summary>
    internal static class AmdSensors
    {
        private delegate IntPtr Allocate(int size);

        private const string Library = "atiadlxx";

        // Only the file that the driver installed with Windows, never one next to a program.
        [DllImport(Library), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int ADL2_Main_Control_Create(Allocate allocate, int onlyConnected, out IntPtr context);

        [DllImport(Library), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int ADL2_Adapter_NumberOfAdapters_Get(IntPtr context, out int count);

        [DllImport(Library), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int ADL2_Adapter_AdapterInfo_Get(IntPtr context, [In, Out] byte[] info, int size);

        [DllImport(Library), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int ADL2_New_QueryPMLogData_Get(IntPtr context, int adapter, [In, Out] byte[] data);

        // Positions in the list of sensors (ADLSensorType).
        private const int Edge = 8, Memory = 9, Fan = 14, Hotspot = 27;
        public const int LinkSpeed = 40, LinkLanes = 41;

        // ADLPMLogDataOutput: the size and 256 pairs of "exists" and value.
        internal const int SensorsSize = 4 + 256 * 8;

        /// <summary>AdapterInfo, and where it says the index and the PCI bus.</summary>
        internal const int AdapterSize = 1572, IndexOffset = 4, BusOffset = 264;

        // Where these parts start to slow down or are close to it.
        private const double UsualChipLimit = 95, UsualMemoryLimit = 100, UsualHotspotLimit = 108;

        private static readonly Allocate allocator = Marshal.AllocCoTaskMem; // The driver keeps this one, so it cannot be collected.
        private static readonly object sync = new object();
        private static Dictionary<int, int> adapterByBus;
        private static IntPtr context;

        /// <summary>What happened in the last reading, for the report.</summary>
        public static string Status = "";

        /// <summary>All the sensors of the card on this bus, or null.</summary>
        public static byte[] Read(int bus)
        {
            lock (sync)
            {
                try
                {
                    if (adapterByBus == null)
                        Open();
                    int adapter;
                    if (!adapterByBus.TryGetValue(bus, out adapter))
                    {
                        if (adapterByBus.Count > 0)
                            Status = T("AMD: bus {0} is not in the list", bus);
                        return null;
                    }

                    var data = new byte[SensorsSize];
                    BitConverter.GetBytes(SensorsSize).CopyTo(data, 0);
                    int error = ADL2_New_QueryPMLogData_Get(context, adapter, data);
                    if (error == 0)
                        return data;
                    Status = T("AMD: sensors {0}", error);
                }
                catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException)
                {
                    adapterByBus = new Dictionary<int, int>(); // No AMD driver, or one too old.
                    Status = "AMD: " + e.GetType().Name;
                }

                return null;
            }
        }

        private static void Open()
        {
            const int Fine = 0, FineWithWarning = 1, MostAdapters = 250;
            adapterByBus = new Dictionary<int, int>();
            int error = ADL2_Main_Control_Create(allocator, 1, out context), count;
            if (error != Fine && error != FineWithWarning)
            {
                Status = T("AMD: open {0}", error);
                return;
            }

            if (ADL2_Adapter_NumberOfAdapters_Get(context, out count) != 0 || count <= 0 || count > MostAdapters)
            {
                Status = T("AMD: no cards");
                return;
            }

            var info = new byte[count * AdapterSize];
            for (int i = 0; i < info.Length; i += AdapterSize)
                BitConverter.GetBytes(AdapterSize).CopyTo(info, i);
            error = ADL2_Adapter_AdapterInfo_Get(context, info, info.Length);
            if (error == 0)
                adapterByBus = ParseAdapters(info);
            else
                Status = T("AMD: list {0}", error);
        }

        /// <summary>Fills in what the driver knows of each card.</summary>
        public static void ReadTemperatures(Dictionary<int, GpuUsage> gpus)
        {
            foreach (var x in gpus)
            {
                var data = Read(x.Key);
                if (data != null)
                    Fill(x.Value, data);
            }
        }

        /// <summary>Each card appears once for each screen output; any of them answers for the whole card.</summary>
        internal static Dictionary<int, int> ParseAdapters(byte[] info)
        {
            var r = new Dictionary<int, int>();
            for (int i = 0; i + AdapterSize <= info.Length; i += AdapterSize)
            {
                int bus = BitConverter.ToInt32(info, i + BusOffset);
                if (!r.ContainsKey(bus))
                    r[bus] = BitConverter.ToInt32(info, i + IndexOffset);
            }

            return r;
        }

        internal static void Fill(GpuUsage gpu, byte[] data)
        {
            gpu.MemoryTemperature = TemperatureOf(data, Memory, UsualMemoryLimit);
            gpu.HotspotTemperature = TemperatureOf(data, Hotspot, UsualHotspotLimit);
            if (gpu.Temperature == null)
                gpu.Temperature = TemperatureOf(data, Edge, UsualChipLimit);
            if (gpu.FanRpm == 0)
                gpu.FanRpm = Math.Max(0, ValueOf(data, Fan));
        }

        private static Temperature TemperatureOf(byte[] data, int sensor, double usualLimit) => Temperature.Create(ValueOf(data, sensor), 0, usualLimit);

        /// <summary>0 if the card does not have the sensor.</summary>
        public static int ValueOf(byte[] data, int sensor)
            => BitConverter.ToInt32(data, 4 + sensor * 8) == 0 ? 0 : BitConverter.ToInt32(data, 8 + sensor * 8);
    }
}
