using System;
using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// Snapshot of the engine for the window.
    /// </summary>
    internal class EngineSummary
    {
        public List<TrackedProcess> Processes = new List<TrackedProcess>();
        public bool IsLimiting;
        public double[] Cores = new double[0], Interrupts = new double[0];
        public DateTime MeasuredAt;
        public int Confirmed, Protected, Misplaced, Games;
        public DateTime VerifiedAt;
    }
}
