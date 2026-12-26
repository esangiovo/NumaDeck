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
            catch
            {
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
                try
                {
                    File.AppendAllText(Path.Combine(folder, l.When.ToString("yyyy-MM-dd") + ".log"),
                        l.When.ToString("HH:mm:ss") + "  " + t.ToString().ToUpperInvariant().PadRight(9) + s + "\r\n", Encoding.UTF8);
                }
                catch
                {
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
