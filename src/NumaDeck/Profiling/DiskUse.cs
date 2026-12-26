namespace NumaDeck
{
    /// <summary>
    /// What one process read from and wrote to one disk during a measurement, in bytes.
    /// </summary>
    internal class DiskUse
    {
        public int Disk;
        public uint Pid;
        public long Read, Written;

        public long Total => Read + Written;
    }
}
