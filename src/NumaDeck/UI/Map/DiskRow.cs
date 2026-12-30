namespace NumaDeck
{
    /// <summary>
    /// One disk in a <see cref="StorageCard"/>.
    /// </summary>
    internal class DiskRow
    {
        /// <summary>Number that Windows gave to it.</summary>
        public int Number;

        public string Name, Detail, Activity;

        /// <summary>Shown instead of the detail when another program disturbs the game, or null.</summary>
        public string Warning;

        /// <summary>Null if unknown.</summary>
        public Temperature Temperature;

        /// <summary>Space in use, from 0 to 100; negative if the disk has no drive letter.</summary>
        public double UsedPercent = -1;

        /// <summary>First drive on the disk, such as "C:\", or null.</summary>
        public string Drive;
    }
}
