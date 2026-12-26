using System;
using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// A program that is keeping the disk of the game busy.
    /// </summary>
    internal class DiskRival
    {
        /// <summary>Below this the disk still has time left, whoever is using it.</summary>
        public const double BusyDisk = 60;

        private const double SmallestRate = 10 * 1024 * 1024, SmallestShare = 0.3;

        public string Name;
        public int Disk;
        public DateTime When = DateTime.Now;
        public double BytesPerSecond;

        /// <param name="nameOf">Name of a process that is not the game; null for the game, Windows and the ones already closed.</param>
        /// <param name="busyPercent">Part of the time in which the disk was working.</param>
        public static DiskRival Find(Measurement measurement, int disk, double busyPercent, Func<uint, string> nameOf)
        {
            if (disk < 0 || busyPercent < BusyDisk || measurement.Seconds <= 0)
                return null;
            var totals = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            long all = 0;
            foreach (var use in measurement.Disks)
            {
                if (use.Disk != disk)
                    continue;
                all += use.Total;
                string name = nameOf(use.Pid);
                if (name == null)
                    continue;
                long sum;
                totals.TryGetValue(name, out sum);
                totals[name] = sum + use.Total;
            }

            DiskRival largest = null;
            foreach (var x in totals)
            {
                double rate = x.Value / measurement.Seconds;
                if (rate >= SmallestRate && x.Value >= all * SmallestShare && (largest == null || rate > largest.BytesPerSecond))
                    largest = new DiskRival { Name = x.Key, Disk = disk, BytesPerSecond = rate };
            }

            return largest;
        }
    }
}
