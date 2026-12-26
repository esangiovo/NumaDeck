using System;
using System.Collections.Generic;
using System.IO;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// While a game is open, notices when its disk stays busy and finds out who else is using it. A cheap counter is read all the time;
    /// the measurement of one second only happens after the disk stayed busy for a while.
    /// </summary>
    internal class DiskWatch
    {
        private const int IntervalSeconds = 5, ReadingsBeforeMeasuring = 3, MeasureMs = 1000, MinutesBetweenWarnings = 10;

        private const int WarningSeconds = 60;

        private volatile DiskRival rival;
        private readonly ActivityLog log;
        private readonly Dictionary<string, DateTime> warnedAt = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private PdhQuery query;
        private IntPtr idleCounter;
        private DateTime readAt = DateTime.MinValue;
        private int busyReadings;
        private string gamePath;
        private int gameDisk = -1;

        public DiskWatch(ActivityLog activityLog)
        {
            log = activityLog;
        }

        /// <summary>Who was disturbing the game in the last minute, or null.</summary>
        public DiskRival Rival
        {
            get
            {
                var found = rival;
                return found != null && (DateTime.Now - found.When).TotalSeconds < WarningSeconds ? found : null;
            }
        }

        /// <summary>True when it is time to call <see cref="Step"/>.</summary>
        public bool IsDue => (DateTime.Now - readAt).TotalSeconds >= IntervalSeconds;

        /// <summary>Takes about a second when it measures, so it does not belong in the main cycle.</summary>
        public void Step(List<TrackedProcess> processes)
        {
            readAt = DateTime.Now;
            var game = processes.Find(p => p.Role == ProcessRole.Game && p.Path != null);
            if (game == null)
            {
                Release();
                return;
            }

            if (game.Path != gamePath)
            {
                gamePath = game.Path;
                gameDisk = PhysicalDisk.NumberOf(Path.GetPathRoot(game.Path));
                busyReadings = 0;
            }

            double busy = gameDisk < 0 ? 0 : ReadBusy(gameDisk);
            busyReadings = busy >= DiskRival.BusyDisk ? busyReadings + 1 : 0;
            if (busyReadings < ReadingsBeforeMeasuring || CoreProfiler.IsRunning)
                return;
            busyReadings = 0;
            string error;
            var measurement = CoreProfiler.MeasureDisks(MeasureMs, out error);
            if (measurement == null)
                return; // The main measurement already tells the user when Windows refuses.
            rival = DiskRival.Find(measurement, gameDisk, busy, pid => NameOfOther(processes, pid));
            if (rival != null)
                Warn(rival, game, busy);
        }

        /// <summary>Null for games and for Windows itself.</summary>
        public static string NameOfOther(List<TrackedProcess> processes, uint pid)
        {
            var process = processes.Find(p => p.Pid == pid);
            return process == null || process.Role == ProcessRole.Game || process.Role == ProcessRole.System ? null : process.Name;
        }

        private void Warn(DiskRival found, TrackedProcess game, double busy)
        {
            DateTime last;
            if (warnedAt.TryGetValue(found.Name, out last) && (DateTime.Now - last).TotalMinutes < MinutesBetweenWarnings)
                return;
            warnedAt[found.Name] = DateTime.Now;
            log.Add(LogKind.Notice, T("{0} is using the disk of {1} ({2}) at {3}/s, and the disk is {4} busy. This may cause stutter.", found.Name,
                game.Name, Path.GetPathRoot(game.Path).TrimEnd('\\'), SizeFormat.Format((long)found.BytesPerSecond),
                busy.ToString("0") + "%"));
        }

        private double ReadBusy(int disk)
        {
            if (query == null)
            {
                query = PdhQuery.Open();
                if (query == null)
                    return 0;
                idleCounter = query.Add(@"\PhysicalDisk(*)\% Idle Time");
            }

            query.Collect();
            foreach (var x in PdhQuery.Read(idleCounter))
            {
                if (HardwareMonitor.DiskNumberOf(x.Key) == disk)
                    return Math.Max(0, 100 - x.Value);
            }

            return 0;
        }

        private void Release()
        {
            if (query != null)
                query.Dispose();
            query = null;
            idleCounter = IntPtr.Zero;
            gamePath = null;
            busyReadings = 0;
            rival = null;
        }
    }
}
