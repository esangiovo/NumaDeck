using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace NumaDeck
{
    /// <summary>
    /// Calls an action at the pace of the screen, on its own thread, so a busy window does not hold the animation back.
    /// </summary>
    internal sealed class DisplayClock : IDisposable
    {
        [DllImport("dwmapi")]
        private static extern int DwmFlush();

        private const double MostFramesPerSecond = 76, LeastFramesPerSecond = 30;

        /// <summary>Part of one core that the animation may take. If drawing is slow, it skips frames of the screen, down to 30 each second.</summary>
        private const double Budget = 0.25;

        private const int FallbackMs = 15;

        private readonly Action<double> draw;
        private readonly ManualResetEvent running = new ManualResetEvent(false);
        private volatile bool isDisposed;
        private double cost;

        /// <summary>Average time to draw a frame.</summary>
        public double FrameMs => cost * 1000;

        /// <param name="drawFrame">Receives the seconds since the last frame.</param>
        public DisplayClock(Action<double> drawFrame)
        {
            draw = drawFrame;
            new Thread(Run) { IsBackground = true, Name = "Map animation", Priority = ThreadPriority.AboveNormal }.Start();
        }

        public void SetRunning(bool value)
        {
            if (isDisposed)
                return;
            if (value)
                running.Set();
            else
                running.Reset();
        }

        private void Run()
        {
            var clock = Stopwatch.StartNew();
            double last = 0, period = 1 / 60.0;
            while (true)
            {
                if (!running.WaitOne(0))
                {
                    running.WaitOne();
                    last = clock.Elapsed.TotalSeconds;
                }

                if (isDisposed)
                    return;
                int skipped = FramesToWait(period, cost);
                double before = clock.Elapsed.TotalSeconds;
                for (int i = 0; i < skipped; i++)
                    WaitForScreen(clock);
                double now = clock.Elapsed.TotalSeconds;
                period += ((now - before) / skipped - period) * 0.05;
                draw(Math.Min(0.1, now - last));
                last = now;
                cost += (clock.Elapsed.TotalSeconds - now - cost) * 0.05;
            }
        }

        /// <summary>A whole number of frames of the screen, so that all of them last the same.</summary>
        internal static int FramesToWait(double period, double cost)
        {
            period = Math.Max(0.002, period);
            double least = Math.Min(1 / LeastFramesPerSecond, Math.Max(1 / MostFramesPerSecond, cost / Budget));
            return Math.Max(1, (int)Math.Ceiling(least / period - 0.05));
        }

        /// <summary>Returns when Windows shows the next frame.</summary>
        private static void WaitForScreen(Stopwatch clock)
        {
            const double ShortestFrame = 0.0015;
            double before = clock.Elapsed.TotalSeconds;
            // With the screen off or in some remote sessions it returns at once.
            if (DwmFlush() != 0 || clock.Elapsed.TotalSeconds - before < ShortestFrame)
                Thread.Sleep(FallbackMs);
        }

        public void Dispose()
        {
            isDisposed = true;
            running.Set(); // The thread wakes up and ends.
        }
    }
}
