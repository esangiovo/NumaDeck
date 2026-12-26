using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace NumaDeck
{
    /// <summary>
    /// A set of Windows performance counters read together. Counter names are always the English ones.
    /// </summary>
    internal class PdhQuery : IDisposable
    {
        // PDH_FMT_DOUBLE | PDH_FMT_NOCAP100: percentages may go over 100.
        private const uint DoubleFormat = 0x8200;
        private const int ItemSize = 24;

        [DllImport("pdh", CharSet = CharSet.Unicode, EntryPoint = "PdhOpenQueryW")]
        private static extern uint PdhOpenQuery(string source, IntPtr user, out IntPtr query);
        [DllImport("pdh", CharSet = CharSet.Unicode, EntryPoint = "PdhAddEnglishCounterW")]
        private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh")]
        private static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh")]
        private static extern uint PdhCloseQuery(IntPtr query);
        [DllImport("pdh", EntryPoint = "PdhGetFormattedCounterArrayW")]
        private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, ref uint count, IntPtr buffer);

        private IntPtr query;

        /// <summary>Null if Windows does not offer performance counters.</summary>
        public static PdhQuery Open()
        {
            var q = new PdhQuery();
            return PdhOpenQuery(null, IntPtr.Zero, out q.query) == 0 ? q : null;
        }

        /// <summary>Returns zero if this Windows does not have the counter.</summary>
        public IntPtr Add(string path)
        {
            IntPtr counter;
            return PdhAddEnglishCounter(query, path, IntPtr.Zero, out counter) == 0 ? counter : IntPtr.Zero;
        }

        public bool Collect() => PdhCollectQueryData(query) == 0;

        /// <summary>Value of each instance of a counter; empty for a counter that does not exist.</summary>
        public static List<KeyValuePair<string, double>> Read(IntPtr counter)
        {
            var values = new List<KeyValuePair<string, double>>();
            if (counter == IntPtr.Zero)
                return values;
            uint size = 0, count = 0;
            PdhGetFormattedCounterArray(counter, DoubleFormat, ref size, ref count, IntPtr.Zero);
            if (size == 0)
                return values;
            IntPtr buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                if (PdhGetFormattedCounterArray(counter, DoubleFormat, ref size, ref count, buffer) != 0)
                    return values;
                for (int i = 0; i < count; i++)
                {
                    IntPtr item = buffer + i * ItemSize;
                    bool isValid = (uint)Marshal.ReadInt32(item, 8) <= 1;
                    if (isValid)
                        values.Add(new KeyValuePair<string, double>(Marshal.PtrToStringUni(Marshal.ReadIntPtr(item)),
                            BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, 16))));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }

            return values;
        }

        public void Dispose()
        {
            if (query != IntPtr.Zero)
                PdhCloseQuery(query);
            query = IntPtr.Zero;
        }
    }
}
