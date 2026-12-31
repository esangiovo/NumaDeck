using System;
using System.IO;

namespace NumaDeck
{
    /// <summary>
    /// A small file that exists only while the program runs. Finding it at start means the last session did not close.
    /// </summary>
    internal static class RunningMarker
    {
        private static string file;

        /// <summary>When the session that did not close was last known to be running.</summary>
        public static DateTime? LastSeen { get; private set; }

        /// <summary>Returns the start time of the session that did not close, or null.</summary>
        public static string Start(string folder)
        {
            file = Path.Combine(folder, "logs", "running.txt");
            try
            {
                LastSeen = File.Exists(file) ? File.GetLastWriteTime(file) : (DateTime?)null;
                string previous = File.Exists(file) ? File.ReadAllText(file) : null;
                File.WriteAllText(file, DateTime.Now.ToString("dd/MM HH:mm:ss"));
                return previous;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        public static void Stop()
        {
            try
            {
                if (file != null)
                    File.Delete(file);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
