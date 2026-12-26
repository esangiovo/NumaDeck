using System;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// A process followed by the engine.
    /// </summary>
    internal class TrackedProcess
    {
        public uint Pid;
        public string Name, Path, Title, Reason;
        public ProcessRole Role;

        // Handle: kept open and reused while the process lives. IsNearGpu: not a game, but stays on the card's CPU.
        public IntPtr Handle;
        public bool IsApplied, IsDenied, IsNearGpu, IsCompiling, UsesBothCpus;
        public int Placement = -1;
        public ulong AllowedMask;
        public int Attempts;
        public long CpuTime = -1;
        public double CpuPercent;
        public int MeasuredCpu0 = -1, MeasuredCpu1 = -1;
        public double Cpu0Share = -1; // Cpu0Share: share of the work done on CPU0 in the last measurement in which it worked.
        public ProcessRule Rule;
        public bool IsPinned, HasExited, ShouldRestore;
        public long GuardCpuTime = -1;
        public double GuardLoad;
        public int HeavyCount, CalmCount;
        public DateTime WatchSince = DateTime.MinValue, WatchUntil = DateTime.MinValue, StartedAt,
            DoNotTouch = DateTime.MinValue; // Used by RuleGuard.

        public TrackedProcess Copy() => (TrackedProcess)MemberwiseClone();

        public string Situation(int target, bool limiting)
        {
            if (Role == ProcessRole.System)
                return T("Windows core");
            if (Role == ProcessRole.App && !limiting)
                return T("Free");
            if (Placement == target && !UsesBothCpus)
                return IsCompiling ? T("Compiling") : T("Confirmed");
            if (IsDenied)
                return Role == ProcessRole.Game ? T("Blocked") : T("Protected");
            if (Placement < 0)
                return T("Checking");
            return Attempts > 3 ? T("Contested") : T("Misplaced");
        }
    }
}
