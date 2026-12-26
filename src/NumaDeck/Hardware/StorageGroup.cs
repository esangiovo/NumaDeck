using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// Disks that share a link to a processor: an NVMe SSD with its own lanes, a controller card, or everything behind the chipset.
    /// </summary>
    internal class StorageGroup
    {
        /// <summary>Name of the controller; null for an NVMe SSD, which is its own controller.</summary>
        public string Controller;

        public bool IsChipset;
        public int Cpu;

        /// <summary>0 if unknown.</summary>
        public int Lanes, Generation;

        public List<PhysicalDisk> Disks = new List<PhysicalDisk>();
    }
}
