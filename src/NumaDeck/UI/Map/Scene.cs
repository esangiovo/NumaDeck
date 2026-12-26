using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// Everything the hardware map needs to draw one frame.
    /// </summary>
    internal class Scene
    {
        public List<CpuView> Cpus = new List<CpuView>();
        public List<NodeMemory> Ram = new List<NodeMemory>();
        public List<GpuView> Gpus = new List<GpuView>();
        public List<StorageCard> Storage = new List<StorageCard>();
        public List<ProgramCard> Programs = new List<ProgramCard>();
        public Dictionary<int, RamView> Modules = new Dictionary<int, RamView>();
        public string Notice;
        public int GameCpu, SelectedCore = -1;
    } // SelectedCore: row of the core open in the drawer.
}
