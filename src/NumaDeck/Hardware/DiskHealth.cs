using System;

namespace NumaDeck
{
    /// <summary>
    /// What an NVMe disk says about its own wear, in the health report that all of them keep.
    /// </summary>
    internal class DiskHealth
    {
        /// <summary>How much of the life its maker planned is left, in percent.</summary>
        public int LifeLeft;

        /// <summary>In bytes, since it was new.</summary>
        public double Written, Read;

        public double HoursOn, MediaErrors;

        /// <summary>The disk itself warns that something is wrong.</summary>
        public bool HasWarning;

        /// <param name="report">Log page 2 of NVMe.</param>
        /// <param name="start">Where it starts.</param>
        public static DiskHealth Parse(byte[] report, int start)
        {
            const double Unit = 512 * 1000; // The disk counts thousands of blocks of 512 bytes.
            if (report[start + 1] == 0 && report[start + 2] == 0) // Without even the temperature, it is empty.
                return null;
            return new DiskHealth
            {
                HasWarning = report[start] != 0,
                LifeLeft = Math.Max(0, 100 - report[start + 5]), // It can go past 100% and keep working.
                Read = BitConverter.ToUInt64(report, start + 32) * Unit,
                Written = BitConverter.ToUInt64(report, start + 48) * Unit,
                HoursOn = BitConverter.ToUInt64(report, start + 128),
                MediaErrors = BitConverter.ToUInt64(report, start + 160)
            };
        }
    }
}
