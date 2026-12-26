namespace NumaDeck
{
    /// <summary>
    /// One disk in a <see cref="StorageCard"/>.
    /// </summary>
    internal class DiskRow
    {
        public string Name, Detail, Activity;

        /// <summary>Space in use, from 0 to 100; negative if the disk has no drive letter.</summary>
        public double UsedPercent = -1;

        /// <summary>First drive on the disk, such as "C:\", or null.</summary>
        public string Drive;
    }
}
