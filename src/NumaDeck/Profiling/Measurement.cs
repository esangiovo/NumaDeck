using System;
using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// Result of one measurement: who ran on each logical core.
    /// </summary>
    internal class Measurement
    {
        public DateTime When = DateTime.Now;
        public Dictionary<int, List<Sample>> Cores = new Dictionary<int, List<Sample>>();
        public Dictionary<int, Dictionary<string, int>> Drivers = new Dictionary<int, Dictionary<string, int>>();
        public int[] Total = new int[64];
        public uint FocusPid, HelperPid;

        /// <summary>How long it lasted.</summary>
        public double Seconds;

        public List<DiskUse> Disks = new List<DiskUse>();

        /// <summary>Average time each disk took to answer.</summary>
        public Dictionary<int, double> DiskResponseMs = new Dictionary<int, double>();
        public Dictionary<string, int> Modules = new Dictionary<string, int>();

        public double Base
        {
            get
            {
                int m = 1;
                foreach (var x in Total)
                    m = Math.Max(m, x);
                return m;
            }
        } // Samples of one whole core.

        public Dictionary<string, double> ByDriver()
        {
            var t = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            double b = Base;
            foreach (var x in Drivers)
            {
                foreach (var y in x.Value)
                {
                    double v;
                    t.TryGetValue(y.Key, out v);
                    t[y.Key] = v + y.Value * 100 / b;
                }
            }

            return t;
        }
    }
}
