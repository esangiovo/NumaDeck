using System;
using System.Diagnostics.Eventing.Reader;

namespace NumaDeck
{
    /// <summary>
    /// Finds out whether the PC stopped without being shut down: it froze, lost power or was turned off by the button.
    /// </summary>
    internal static class PowerLoss
    {
        /// <summary>Windows itself writes this event when it starts after such a stop.</summary>
        private const string Query = "*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41]]";

        public static bool HappenedAfter(DateTime moment)
        {
            try
            {
                using (var reader = new EventLogReader(new EventLogQuery("System", PathType.LogName, Query) { ReverseDirection = true }))
                using (var newest = reader.ReadEvent())
                    return newest != null && newest.TimeCreated > moment;
            }
            catch (Exception e) when (e is EventLogException || e is UnauthorizedAccessException || e is NotImplementedException)
            {
                Suppressed.Note(e);
                return false;
            }
        }
    }
}
