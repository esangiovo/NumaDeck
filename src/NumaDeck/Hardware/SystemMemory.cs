using System;
using System.Runtime.InteropServices;

namespace NumaDeck
{
    /// <summary>
    /// RAM of the whole PC, in bytes.
    /// </summary>
    internal class SystemMemory
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX
        {
            public uint Length, Load;
            public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, Extended;
        }

        [DllImport("kernel32")]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status);

        public long Total, Used;

        /// <summary>What programs reserved, and the most they can reserve: RAM plus the paging file.</summary>
        public long Committed, CommitLimit;

        public static SystemMemory Read()
        {
            var m = new MEMORYSTATUSEX { Length = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
            if (!GlobalMemoryStatusEx(ref m))
                return new SystemMemory();
            return new SystemMemory
            {
                Total = (long)m.TotalPhysical,
                Used = (long)(m.TotalPhysical - m.AvailablePhysical),
                Committed = (long)(m.TotalPageFile - m.AvailablePageFile),
                CommitLimit = (long)m.TotalPageFile
            };
        }
    }
}
