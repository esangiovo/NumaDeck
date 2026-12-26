using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Speed at which the game ran: average of the games CPU's cores, weighted by the load of each one.
    /// </summary>
    internal class GameClockMeter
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
        private readonly List<IntPtr[]> coreCounters = new List<IntPtr[]>();
        private int cpu = -1, readings;
        private DateTime readAt = DateTime.MinValue;
        private double baseGhz;
        private bool failed;
        private double total, lowest, highest;
        private int count;
        public double CurrentGhz; // GHz; 0 = no reading.

        public void Step(bool game, CpuTopology t, int socket, ActivityLog log, string plan)
        {
            if (!game || failed && cpu == socket)
            {
                if (!game)
                    Close(log);
                return;
            }

            if ((DateTime.Now - readAt).TotalSeconds < 5)
                return;
            readAt = DateTime.Now;
            if (query == IntPtr.Zero || cpu != socket)
            {
                Close(log);
                failed = !Open(t, socket);
                if (failed)
                    Release();
                cpu = socket;
                return;
            }

            if (PdhCollectQueryData(query) != 0)
                return;
            double v = 0, p = 0;
            foreach (var c in coreCounters)
            {
                double a = Read(c[0]), b = Read(c[1]);
                if (a <= 0 || b <= 0)
                    continue;
                v += a * b;
                p += b;
            }

            if (p <= 0 || ++readings < 2)
                return;
            CurrentGhz = v / p / 100 * baseGhz;
            if (count == 0)
                lowest = highest = CurrentGhz;
            total += CurrentGhz;
            count++;
            lowest = Math.Min(lowest, CurrentGhz);
            highest = Math.Max(highest, CurrentGhz);
            if (count == 24)
                LogSummary(log, plan);
        }

        private bool Open(CpuTopology t, int s)
        {
            object mhz = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz", null);
            baseGhz = mhz is int ? (int)mhz / 1000.0 : 0;
            if (baseGhz <= 0 || PdhOpenQuery(null, IntPtr.Zero, out query) != 0)
            {
                query = IntPtr.Zero;
                return false;
            }

            int k = 0;
            for (int i = 0; i < 64; i++)
            {
                if ((t.SocketMasks[s] & (1UL << i)) == 0)
                    continue;
                string name = "\\Processor Information(" + (t.IsNumaEnabled ? s + "," + k++ : "0," + i) + ")\\";
                IntPtr a, b;
                if (PdhAddEnglishCounter(query, name + "% Processor Performance", IntPtr.Zero, out a) == 0
                    && PdhAddEnglishCounter(query, name + "% Processor Time", IntPtr.Zero, out b) == 0)
                    coreCounters.Add(new[] { a, b });
            }

            return coreCounters.Count > 0 && PdhCollectQueryData(query) == 0;
        }

        private static double Read(IntPtr h)
        {
            IntPtr v = Marshal.AllocHGlobal(16);
            try
            {
                return PdhGetFormattedCounterValue(h, 0x8200, IntPtr.Zero, v) == 0 && (uint)Marshal.ReadInt32(v) <= 1
                    ? BitConverter.Int64BitsToDouble(Marshal.ReadInt64(v, 8))
                    : 0;
            }
            finally
            {
                Marshal.FreeHGlobal(v);
            }
        }

        private void LogSummary(ActivityLog log, string plan)
        {
            if (count > 0)
                log.Add(LogKind.General,
                    T("CPU{0} speed in the game: average {1} GHz, from {2} to {3}{4}", cpu, (total / count).ToString("0.00"),
                        lowest.ToString("0.00"), highest.ToString("0.00"), plan == null ? "" : T(". Plan \"{0}\"", plan)));
            total = 0;
            count = 0;
        }

        private void Release()
        {
            if (query != IntPtr.Zero)
                PdhCloseQuery(query);
            query = IntPtr.Zero;
            coreCounters.Clear();
            readings = 0;
            CurrentGhz = 0;
        }

        public void Close(ActivityLog log)
        {
            if (query != IntPtr.Zero && log != null)
                LogSummary(log, null);
            Release();
            readAt = DateTime.MinValue;
            failed = false;
        }
    }
}
