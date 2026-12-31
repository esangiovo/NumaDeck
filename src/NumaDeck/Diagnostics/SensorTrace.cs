using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace NumaDeck
{
    /// <summary>
    /// Writes each new step of the sensors to the disk before it happens, so that the last line tells where the PC stopped if it freezes.
    /// </summary>
    internal static class SensorTrace
    {
        private static readonly HashSet<string> Seen = new HashSet<string>();
        private static string file;

        /// <summary>Starts a new file and returns what the last session wrote.</summary>
        public static string Start(string folder)
        {
            string previous = "";
            string path = Path.Combine(folder, "logs", "sensors.txt");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if (File.Exists(path))
                    previous = File.ReadAllText(path);
                File.WriteAllText(path, "");
                file = path;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Suppressed.Note(e);
            }

            return previous;
        }

        /// <summary>Only the first time that each step happens.</summary>
        public static void Note(string step)
        {
            lock (Seen)
            {
                if (file == null || !Seen.Add(step))
                    return;
                var line = Encoding.UTF8.GetBytes(DateTime.Now.ToString("HH:mm:ss.fff") + " " + step + "\r\n");
                try
                {
                    // It has to reach the disk now: a frozen Windows never writes what is waiting.
                    using (var output = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.Read, 4096, FileOptions.WriteThrough))
                    {
                        output.Write(line, 0, line.Length);
                        output.Flush(true);
                    }
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Suppressed.Note(e);
                }
            }
        }
    }
}
