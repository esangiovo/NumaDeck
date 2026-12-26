using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace NumaDeck
{
    /// <summary>
    /// History in memory and in logs\YYYY-MM-DD.log, kept for 14 days.
    /// </summary>
    internal class ActivityLog
    {
        private readonly string folder;
        private readonly object gate = new object ();
        private readonly List<LogEntry> lines = new List<LogEntry>();
        public int Version;
        public string Folder => folder;

        public ActivityLog(string p)
        {
            folder = p;
            try
            {
                Directory.CreateDirectory(p);
                foreach (var f in Directory.GetFiles(p, "????-??-??.log"))
                {
                    if (File.GetLastWriteTime(f) < DateTime.Now.AddDays(-14))
                        File.Delete(f);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // The log is optional: without the folder, the window still shows this session.
            }
        }

        public void Add(LogKind t, string s)
        {
            lock (gate)
            {
                var l = new LogEntry
                {
                    When = DateTime.Now,
                    Kind = t,
                    Text = s
                };
                lines.Add(l);
                if (lines.Count > 4000)
                    lines.RemoveRange(0, 1000);
                Version++;
                AddToFile(t.ToString().ToUpperInvariant(), s);
            }
        }

        /// <summary>Writes to today's file only, without showing the line in the window.</summary>
        public void AddToFile(string kind, string text)
        {
            var now = DateTime.Now;
            lock (gate)
            {
                try
                {
                    File.AppendAllText(Path.Combine(folder, now.ToString("yyyy-MM-dd") + ".log"),
                        now.ToString("HH:mm:ss") + "  " + kind.PadRight(9) + text + "\r\n", Encoding.UTF8);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // Disk full or file locked. There is nowhere else to write it.
                }
            }
        }

        public List<LogEntry> Read(bool includeMoved)
        {
            lock (gate)
            {
                var r = lines.FindAll(x => includeMoved || x.Kind != LogKind.Moved);
                r.Reverse();
                return r;
            }
        }
    }
}
