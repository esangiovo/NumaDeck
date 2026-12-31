using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// One reading of the hardware monitor.
    /// </summary>
    internal class HardwareSnapshot
    {
        public List<NodeMemory> Ram = new List<NodeMemory>();
        public Dictionary<int, GpuUsage> Gpus = new Dictionary<int, GpuUsage>(); // By PCI bus.
        public Dictionary<uint, Dictionary<int, double>> GpuByPid = new Dictionary<uint, Dictionary<int, double>>(),
            VramByPid = new Dictionary<uint, Dictionary<int, double>>(); // Percent of the card and MB of its memory, per process.
        public Dictionary<int, double> DiskBytesPerSecond = new Dictionary<int, double>(); // By number of the disk.
        public Dictionary<int, double> DiskBusy = new Dictionary<int, double>(); // Percent of the time working.
        public Dictionary<int, Temperature> DiskTemperatures = new Dictionary<int, Temperature>(); // By number of the disk.
        public List<Temperature> CpuTemperatures = new List<Temperature>(); // By processor; empty without the driver.
        public Temperature RamTemperature; // Of the hottest module.
        public string EngineSample = "";
    }
}
