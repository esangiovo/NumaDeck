using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace NumaDeck
{
    /// <summary>
    /// Temperatures that need the PawnIO driver: processors and memory. Without it, everything stays empty.
    /// </summary>
    internal sealed class SensorReader : IDisposable
    {
        private const string CpuKey = @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0";
        private const int SecondsBetweenTries = 30, SecondsBetweenRam = 10;

        private readonly CpuTopology topology;
        private readonly string vendor, name, identifier;
        private bool hasDriver;
        private CpuTemperatures cpu;
        private RamTemperatures ram;
        private readonly NvidiaSensors nvidia = new NvidiaSensors();
        private DateTime triedAt = DateTime.MinValue, cpuTriedAt = DateTime.MinValue, ramReadAt = DateTime.MinValue;

        /// <summary>One for each processor, or empty.</summary>
        public List<Temperature> Cpus = new List<Temperature>();

        /// <summary>The hottest memory module, or null.</summary>
        public Temperature Ram;

        public SensorReader(CpuTopology cpuTopology)
        {
            topology = cpuTopology;
            vendor = Registry.GetValue(CpuKey, "VendorIdentifier", null) as string ?? "";
            name = Registry.GetValue(CpuKey, "ProcessorNameString", null) as string ?? "";
            identifier = Registry.GetValue(CpuKey, "Identifier", null) as string ?? "";
        }

        /// <summary>True if the memory sensors are behind the processor, where no signed module of the driver reaches them yet.</summary>
        public bool NeedsCpuZ => MemoryControllers.AreIn(identifier);

        /// <param name="isEnabled">False if the user turned the reading off.</param>
        /// <param name="readsUntested">Also the readings that few PCs tried: memory through the motherboard and NVIDIA cards.</param>
        /// <param name="memoryKind">Such as "DDR4"; null if unknown.</param>
        public void Step(bool isEnabled, bool readsUntested, string memoryKind, List<GpuDevice> cards, Dictionary<int, GpuUsage> usage)
        {
            if (!isEnabled)
            {
                Dispose();
                return;
            }

            var now = DateTime.Now;
            if (!hasDriver)
            {
                if ((now - triedAt).TotalSeconds < SecondsBetweenTries)
                    return;
                triedAt = now;
                hasDriver = PawnIoDriver.IsInstalled;
            }

            if (!hasDriver)
                return;
            if (readsUntested)
            {
                nvidia.Read(cards, usage);
                if (!NeedsCpuZ)
                    ReadRam(now, memoryKind);
            }
            else
                Ram = null;
            if (cpu == null)
            {
                if ((now - cpuTriedAt).TotalSeconds < SecondsBetweenTries)
                    return;
                cpuTriedAt = now;
                cpu = new CpuTemperatures(topology, vendor, name, identifier);
                if (!cpu.Open())
                {
                    cpu = null;
                    return;
                }
            }

            Cpus = cpu.Read();
        }

        private void ReadRam(DateTime now, string memoryKind)
        {
            if ((now - ramReadAt).TotalSeconds < SecondsBetweenRam)
                return;
            ramReadAt = now;
            if (ram == null)
                ram = new RamTemperatures(vendor, memoryKind, Regex.IsMatch(identifier, @"Family 6 Model 85\b"));
            Ram = ram.Step();
        }

        /// <summary>Tries again right away, after the driver was installed.</summary>
        public void Retry() => triedAt = cpuTriedAt = ramReadAt = DateTime.MinValue;

        public void Dispose()
        {
            if (cpu != null)
                cpu.Dispose();
            if (ram != null)
                ram.Dispose();
            cpu = null;
            ram = null;
            Cpus = new List<Temperature>();
            nvidia.Dispose();
            hasDriver = false;
            Ram = null;
        }
    }
}
