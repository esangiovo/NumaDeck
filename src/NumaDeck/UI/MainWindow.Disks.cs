using System;
using System.Collections.Generic;
using System.IO;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    // Which program uses each disk: the map, the details of a process and the warning during games.
    internal partial class MainWindow
    {
        /// <summary>After this, what a measurement saw on the disks no longer says anything about now.</summary>
        private const int DiskMeasurementSeconds = 30;

        private readonly DiskWatch diskWatch;
        private volatile bool watchingDisks;

        /// <summary>The newest measurement of the disks, or null if it is old.</summary>
        private static Measurement RecentDiskUse()
        {
            var measurement = CoreProfiler.LastDisks;
            return measurement.Seconds > 0 && (DateTime.Now - measurement.When).TotalSeconds < DiskMeasurementSeconds ? measurement : null;
        }

        private void WatchGameDisk(EngineSummary r)
        {
            if (!engine.Config.WatchGameDisk || watchingDisks || !diskWatch.IsDue)
                return;
            watchingDisks = true;
            RunInBackground(() =>
            {
                try
                {
                    diskWatch.Step(r.Processes);
                }
                finally
                {
                    watchingDisks = false;
                }
            });
        }

        private static void AddDiskUse(EngineSummary r, Dictionary<string, ProgramCard> programs)
        {
            var measurement = RecentDiskUse();
            if (measurement == null)
                return;
            var nameOf = new Dictionary<uint, string>();
            foreach (var p in r.Processes)
                nameOf[p.Pid] = p.Name;
            foreach (var use in measurement.Disks)
            {
                string name;
                ProgramCard program;
                if (!nameOf.TryGetValue(use.Pid, out name) || !programs.TryGetValue(name, out program))
                    continue;
                double rate;
                program.Disks.TryGetValue(use.Disk, out rate);
                program.Disks[use.Disk] = rate + use.Total / measurement.Seconds;
            }
        }

        /// <summary>Name for the user: the drives of the disk and its model.</summary>
        private string NameOfDisk(int number)
        {
            string drives = string.Join(" ", driveSpace.FindAll(x => x.Key == number).ConvertAll(x => x.Value.Name));
            string model = null;
            foreach (var group in machine.Storage)
            {
                var disk = group.Disks.Find(x => x.Number == number);
                if (disk != null)
                    model = disk.Model;
            }

            if (model == null)
                return drives == "" ? T("Disk {0}", number) : drives;
            return drives == "" ? model : drives + ", " + model;
        }

        private int DiskOf(string path)
        {
            string root = path == null ? null : Path.GetPathRoot(path);
            foreach (var x in driveSpace)
            {
                if (!string.IsNullOrEmpty(root) && x.Value.Path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    return x.Key;
            }

            return -1;
        }

        private void AddProcessDisks(TrackedProcess p, DetailsList l)
        {
            int own = DiskOf(p.Path);
            var measurement = RecentDiskUse();
            var uses = measurement == null ? new List<DiskUse>() : measurement.Disks.FindAll(x => x.Pid == p.Pid && x.Total > 0);
            if (own < 0 && uses.Count == 0)
                return;
            l.Heading(T("Disk"));
            if (own >= 0)
                l.Pair(T("Installed on"), NameOfDisk(own));
            foreach (var use in uses)
                l.Pair(NameOfDisk(use.Disk), T("Reading {0}/s and writing {1}/s", SizeFormat.Format((long)(use.Read / measurement.Seconds)),
                    SizeFormat.Format((long)(use.Written / measurement.Seconds))));
            if (own < 0 || measurement == null)
                return;
            if (!uses.Exists(x => x.Disk == own))
                l.Pair(T("Use of this disk"), T("None in the last measurement"));
            double busy, response;
            if (hardware.Last.DiskBusy.TryGetValue(own, out busy))
                l.Pair(T("Disk busy"), FormatPercent(busy)
                    + (measurement.DiskResponseMs.TryGetValue(own, out response) ? T(", answers in {0} ms", response.ToString("0.0")) : ""));
            AddOtherUsersOfDisk(p, own, measurement, l);
        }

        private void AddOtherUsersOfDisk(TrackedProcess p, int disk, Measurement measurement, DetailsList l)
        {
            const double LeastRate = 1024 * 1024;
            const int MostUsers = 4;
            var others = measurement.Disks.FindAll(x => x.Disk == disk && x.Pid != p.Pid && x.Total / measurement.Seconds >= LeastRate);
            others.Sort((a, b) => b.Total.CompareTo(a.Total));
            foreach (var use in others.GetRange(0, Math.Min(MostUsers, others.Count)))
            {
                var other = FindProcess(use.Pid);
                if (other != null)
                    l.Pair(T("Also using it"), T("{0}, {1}/s", other.Title ?? other.Name,
                        SizeFormat.Format((long)(use.Total / measurement.Seconds))));
            }
        }
    }
}
