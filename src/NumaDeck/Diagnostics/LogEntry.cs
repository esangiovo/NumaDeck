using System;

namespace NumaDeck
{
    /// <summary>
    /// One line of the activity log.
    /// </summary>
    internal class LogEntry
    {
        public DateTime When;
        public LogKind Kind;
        public string Text;
    }
}
