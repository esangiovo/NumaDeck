using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;

namespace NumaDeck
{
    /// <summary>
    /// Errors the program can live with, such as a process that closed while it was being read. They are written to the log
    /// file, not to the window, and only once for each place and type of error.
    /// </summary>
    internal static class Suppressed
    {
        private static readonly HashSet<string> Seen = new HashSet<string>();

        /// <summary>Where the notes go. Without it, as in the tests, they are dropped.</summary>
        public static ActivityLog Log;

        public static void Note(Exception e, [CallerMemberName] string method = "", [CallerFilePath] string file = "")
        {
            var log = Log;
            if (log == null)
                return;
            string place = Path.GetFileNameWithoutExtension(file) + "." + method;
            lock (Seen)
            {
                if (!Seen.Add(place + e.GetType().Name))
                    return;
            }

            log.AddToFile("DETAIL", place + ": " + e.GetType().Name + ": " + e.Message);
        }
    }
}
