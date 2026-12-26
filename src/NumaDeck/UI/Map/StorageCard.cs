using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// What the hardware map shows about disks that share a link to a processor.
    /// </summary>
    internal class StorageCard
    {
        /// <summary>Null when there is a single disk that speaks for itself.</summary>
        public string Title;

        public int Cpu, Lanes;
        public string LinkText, Tip;
        public List<DiskRow> Disks = new List<DiskRow>();
    }
}
