using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Physical processors, cores, threads and CPU Sets.
    /// </summary>
    internal class CpuTopology
    {
        public List<ulong> SocketMasks = new List<ulong>(); // One per socket.
        public List<uint[]> CpuSetIds = new List<uint[]>(); // CPU Sets of each socket.
        public ulong AllCores;
        public Dictionary<uint, int> LogicalBySetId = new Dictionary<uint, int>();
        public bool HasMultipleGroups, IsNumaEnabled;

        public static CpuTopology Read()
        {
            var t = new CpuTopology();
            uint len = 0;
            NativeMethods.GetLogicalProcessorInformationEx(3, IntPtr.Zero, ref len);
            if (len > 0)
            {
                IntPtr p = Marshal.AllocHGlobal((int)len);
                try
                {
                    if (NativeMethods.GetLogicalProcessorInformationEx(3, p, ref len))
                    {
                        for (int o = 0; o < len;)
                        {
                            int size = Marshal.ReadInt32(p, o + 4);
                            if (size <= 0)
                                break;
                            int groups = Marshal.ReadInt16(p, o + 30);
                            ulong m = 0;
                            for (int g = 0; g < groups; g++)
                            {
                                if (Marshal.ReadInt16(p, o + 32 + g * 16 + 8) != 0)
                                    t.HasMultipleGroups = true;
                                else
                                    m |= (ulong)Marshal.ReadInt64(p, o + 32 + g * 16);
                            }

                            t.SocketMasks.Add(m);
                            t.AllCores |= m;
                            o += size;
                        }
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(p);
                }
            }

            uint node;
            t.IsNumaEnabled = NativeMethods.GetNumaHighestNodeNumber(out node) && node > 0;
            t.SocketMasks.Sort();
            t.ReadCores();
            foreach (var m in t.SocketMasks)
                t.CpuSetIds.Add(t.ReadCpuSets(m));
            return t;
        }

        // Windows shows each physical core as one or two threads (logical processors).
        public List<ulong> Cores = new List<ulong>();
        public ulong FirstThreads, SecondThreads;
        public bool HasSmt => SecondThreads != 0;

        private void ReadCores()
        {
            uint len = 0;
            NativeMethods.GetLogicalProcessorInformationEx(0, IntPtr.Zero, ref len);
            if (len == 0)
                return;
            IntPtr p = Marshal.AllocHGlobal((int)len);
            try
            {
                if (!NativeMethods.GetLogicalProcessorInformationEx(0, p, ref len))
                    return;
                for (int o = 0; o < len;)
                {
                    int size = Marshal.ReadInt32(p, o + 4);
                    if (size <= 0)
                        break;
                    if (Marshal.ReadInt16(p, o + 32 + 8) == 0)
                    {
                        ulong m = (ulong)Marshal.ReadInt64(p, o + 32), um = m & (~m + 1);
                        Cores.Add(m);
                        FirstThreads |= um;
                        SecondThreads |= m & ~um;
                    }

                    o += size;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(p);
            }

            Cores.Sort();
        }

        // Mode: all, physical (one thread per core) or logical (the other thread of each core).
        public ulong FilterCores(int socket, string mode)
        {
            ulong m = SocketMasks[socket], f = mode == "physical" ? m & FirstThreads : mode == "logical" ? m & SecondThreads : m;
            return f == 0 || !HasSmt ? m : f;
        }

        public static string ModeSuffix(string m) => m == "physical" ? T(" (physical only)") : m == "logical" ? T(" (logical only)") : "";

        public uint[] SetIdsOf(ulong mask)
        {
            var l = new List<uint>();
            foreach (var x in LogicalBySetId)
            {
                if ((mask & (1UL << x.Value)) != 0)
                    l.Add(x.Key);
            }

            l.Sort();
            return l.ToArray();
        }

        private uint[] ReadCpuSets(ulong mask)
        {
            var ids = new List<uint>();
            uint len = 0;
            NativeMethods.GetSystemCpuSetInformation(IntPtr.Zero, 0, out len, IntPtr.Zero, 0);
            if (len == 0)
                return new uint[0];
            IntPtr p = Marshal.AllocHGlobal((int)len);
            try
            {
                if (NativeMethods.GetSystemCpuSetInformation(p, len, out len, IntPtr.Zero, 0))
                {
                    for (int o = 0; o < len;)
                    {
                        int size = Marshal.ReadInt32(p, o);
                        if (size <= 0)
                            break;
                        if (Marshal.ReadInt32(p, o + 4) == 0 && Marshal.ReadInt16(p, o + 12) == 0)
                        {
                            int lp = Marshal.ReadByte(p, o + 14);
                            if (lp < 64 && (mask & (1UL << lp)) != 0)
                            {
                                uint id = (uint)Marshal.ReadInt32(p, o + 8);
                                ids.Add(id);
                                LogicalBySetId[id] = lp;
                            }
                        }

                        o += size;
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(p);
            }

            return ids.ToArray();
        }

        // 0 or 1 = only that socket; 2 = both; -1 = unknown.
        public int PlacementOf(ulong mask)
        {
            if (mask == 0 || SocketMasks.Count < 2)
                return -1;
            bool a = (mask & SocketMasks[0]) != 0, b = (mask & SocketMasks[1]) != 0;
            return a && b ? 2 : a ? 0 : b ? 1 : -1;
        }

        /// <summary>Everything about the board and its BIOS in one line, for the report.</summary>
        public static string Motherboard()
            => string.Join(" | ", ReadBoard("BaseBoardManufacturer") ?? "?", ReadBoard("BaseBoardProduct") ?? "?",
                ReadBoard("BaseBoardVersion") ?? "?", ReadBoard("BIOSVendor") ?? "?", ReadBoard("BIOSVersion") ?? "?",
                ReadBoard("BIOSReleaseDate") ?? "?");

        /// <summary>Joins the values of the board that Windows knows, such as "BaseBoardProduct".</summary>
        public static string DescribeBoard(params string[] names)
            => string.Join(" ", Array.FindAll(Array.ConvertAll(names, ReadBoard), x => x != null));

        private static string ReadBoard(string name)
        {
            try
            {
                var value = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", name, null) as string;
                return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            }
            catch (Exception e) when (e is System.Security.SecurityException || e is System.IO.IOException)
            {
                Suppressed.Note(e);
                return null;
            }
        }

        public static string FormatRange(ulong m)
        {
            // 28, 30, 32 ... 54 becomes "28-54 even".
            int start = -1, end = -1;
            for (int b = 0; b < 64; b++)
            {
                if ((m & (1UL << b)) != 0)
                {
                    if (start < 0)
                        start = b;
                    end = b;
                }
            }

            if (start >= 0 && end - start >= 4)
            {
                ulong height = 0;
                for (int b = start; b <= end; b += 2)
                    height |= 1UL << b;
                if (height == m)
                    return start + "-" + end + (start % 2 == 0 ? T(" even") : T(" odd"));
            }

            var sb = new StringBuilder();
            for (int i = 0; i < 64; i++)
            {
                if ((m & (1UL << i)) == 0)
                    continue;
                int j = i;
                while (j < 63 && (m & (1UL << (j + 1))) != 0)
                    j++;
                if (sb.Length > 0)
                    sb.Append(',');
                sb.Append(i == j ? i.ToString() : i + "-" + j);
                i = j;
            }

            return sb.ToString();
        }
    }
}
