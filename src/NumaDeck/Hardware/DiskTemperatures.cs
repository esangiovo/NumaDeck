using System;
using System.Collections.Generic;
using System.Text;

namespace NumaDeck
{
    /// <summary>
    /// Reads the temperature of the disks now and then. A hard disk that is resting is left alone, because asking could wake it up.
    /// </summary>
    internal class DiskTemperatures
    {
        private const int IntervalSeconds = 10, MinutesToForget = 5;

        private readonly Dictionary<int, Temperature> values = new Dictionary<int, Temperature>();
        private readonly Dictionary<int, DateTime> readAt = new Dictionary<int, DateTime>();
        private readonly HashSet<int> used = new HashSet<int>();
        private DateTime steppedAt = DateTime.MinValue;

        /// <param name="bytesPerSecond">Activity by number of the disk.</param>
        /// <param name="canAskDisk">False to only use what Windows already knows.</param>
        public void Step(List<StorageGroup> groups, Dictionary<int, double> bytesPerSecond, bool canAskDisk)
        {
            foreach (var x in bytesPerSecond)
            {
                if (x.Value > 0)
                    used.Add(x.Key);
            }

            var now = DateTime.Now;
            if ((now - steppedAt).TotalSeconds < IntervalSeconds)
                return;
            steppedAt = now;
            foreach (var group in groups)
            {
                foreach (var disk in group.Disks)
                {
                    if (disk.IsHardDisk && !used.Contains(disk.Number))
                        continue;
                    var value = disk.ReadTemperature(canAskDisk);
                    if (value == null)
                        continue;
                    values[disk.Number] = value;
                    readAt[disk.Number] = now;
                }
            }

            used.Clear();
            foreach (int number in new List<int>(readAt.Keys))
            {
                if ((now - readAt[number]).TotalMinutes < MinutesToForget)
                    continue;
                readAt.Remove(number);
                values.Remove(number);
            }
        }

        public Dictionary<int, Temperature> Copy() => new Dictionary<int, Temperature>(values);
    }
}
