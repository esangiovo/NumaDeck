using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace NumaDeck
{
    /// <summary>
    /// Real speed of one CPU, measured only while its panel is open.
    /// </summary>
    internal class ClockMeter
    {
        [DllImport("pdh", CharSet = CharSet.Unicode, EntryPoint = "PdhOpenQueryW")]
        private static extern uint PdhOpenQuery(string f, IntPtr u, out IntPtr q);
        [DllImport("pdh", CharSet = CharSet.Unicode, EntryPoint = "PdhAddEnglishCounterW")]
        private static extern uint PdhAddEnglishCounter(IntPtr q, string c, IntPtr u, out IntPtr h);
        [DllImport("pdh")]
        private static extern uint PdhCollectQueryData(IntPtr q);
        [DllImport("pdh")]
        private static extern uint PdhGetFormattedCounterValue(IntPtr h, uint f, IntPtr kind, IntPtr value);
        [DllImport("pdh")]
        private static extern uint PdhCloseQuery(IntPtr q);
        private IntPtr query;
        private int cpu = -1, readings;
        private readonly List<IntPtr> counters = new List<IntPtr>();
        public double Average, Fastest, PeakSeen;
        public int Cpu => cpu;

        private double mhz;

        public void Step(CpuTopology t, int wanted)
        {
            if (wanted != cpu)
            {
                if (query != IntPtr.Zero)
                    PdhCloseQuery(query);
                query = IntPtr.Zero;
                counters.Clear();
                readings = 0;
                Average = Fastest = PeakSeen = 0;
                cpu = wanted;
                if (wanted < 0)
                    return;
                object z = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz", null);
                mhz = z is int ? (int)z : 0;
                if (mhz <= 0 || PdhOpenQuery(null, IntPtr.Zero, out query) != 0)
                {
                    query = IntPtr.Zero;
                    return;
                }

                int k = 0;
                for (int i = 0; i < 64; i++)
                {
                    if ((t.SocketMasks[wanted] & (1UL << i)) != 0)
                    {
                        IntPtr h;
                        if (PdhAddEnglishCounter(query,
                            "\\Processor Information(" + (t.IsNumaEnabled ? wanted + "," + k++ : "0," + i) + ")\\% Processor Performance",
                            IntPtr.Zero, out h) == 0)
                            counters.Add(h);
                    }
                }

                PdhCollectQueryData(query);
                return;
            }

            if (query == IntPtr.Zero || counters.Count == 0 || PdhCollectQueryData(query) != 0)
                return;
            double s = 0, m = 0;
            int n = 0;
            IntPtr b = Marshal.AllocHGlobal(16);
            try
            {
                foreach (var h in counters)
                {
                    if (PdhGetFormattedCounterValue(h, 0x8200, IntPtr.Zero, b) == 0 && (uint)Marshal.ReadInt32(b) <= 1)
                    {
                        double v = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(b, 8));
                        if (v <= 0 || v > 1000)
                            continue;
                        s += v;
                        m = Math.Max(m, v);
                        n++;
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(b);
            }

            if (n == 0 || ++readings < 1)
                return;
            Average = s / n / 100 * mhz / 1000;
            Fastest = m / 100 * mhz / 1000;
            PeakSeen = Math.Max(PeakSeen, Fastest);
        }
    }
}
