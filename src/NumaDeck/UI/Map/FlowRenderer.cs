using System;
using System.Collections.Generic;
using System.Drawing;

namespace NumaDeck
{
    /// <summary>
    /// Keeps the light moving on the ribbons: the map as it was drawn stays apart, and each frame adds the light over a copy.
    /// </summary>
    internal sealed class FlowRenderer : IDisposable
    {
        private readonly object sync = new object();
        private readonly DisplayClock clock;
        private Dictionary<string, FlowStream.Motion> motions = new Dictionary<string, FlowStream.Motion>();
        private readonly Random random = new Random(7);
        private List<FlowStream> streams = new List<FlowStream>();
        private PixelSurface still, composed;
        private Point position;
        private IntPtr window;
        public static string Debug = "";

        public FlowRenderer()
        {
            clock = new DisplayClock(DrawFrame);
        }

        public double FrameMs => clock.FrameMs;

        /// <summary>Where to draw; zero while the window does not exist.</summary>
        public void SetWindow(IntPtr handle)
        {
            lock (sync)
                window = handle;
        }

        public void SetRunning(bool value) => clock.SetRunning(value && streams.Count > 0);

        /// <summary>Movement of a ribbon, the same one it had before if it was already on the map.</summary>
        /// <param name="speed">In pixels per second, at 100% scale.</param>
        private FlowStream.Motion MotionOf(string key, double speed)
        {
            FlowStream.Motion motion;
            speed *= FlowPattern.SamplesPerPixel;
            if (!motions.TryGetValue(key, out motion))
                motion = new FlowStream.Motion { Distance = random.NextDouble() * FlowPattern.Length, Speed = speed };
            motion.TargetSpeed = speed;
            return motion;
        }

        /// <summary>Replaces the drawing and the streams, without breaking the movement.</summary>
        /// <param name="create">Makes the stream of each ribbon; receives a way to find its movement by key and speed.</param>
        public void Update(DrawingSurface drawing, Rectangle area, Func<Func<string, double, FlowStream.Motion>, List<FlowStream>> create)
        {
            var w = System.Diagnostics.Stopwatch.StartNew();
            var used = new Dictionary<string, FlowStream.Motion>();
            // Only this thread changes the list of movements; the other one only moves them.
            var made = area.Width <= 0 || area.Height <= 0 ? new List<FlowStream>() : create((key, speed) => used[key] = MotionOf(key, speed));
            double t1 = w.Elapsed.TotalMilliseconds;
            lock (sync)
            {
                motions = used;
                streams = made;
                position = area.Location;
                if (streams.Count == 0)
                    return;
                if (still == null || still.Width != area.Width || still.Height != area.Height)
                {
                    Release();
                    still = new PixelSurface(area.Width, area.Height);
                    composed = new PixelSurface(area.Width, area.Height);
                }

                double t2 = w.Elapsed.TotalMilliseconds;
                still.CopyFrom(drawing, position);
                double t3 = w.Elapsed.TotalMilliseconds;
                Compose();
                double t4 = w.Elapsed.TotalMilliseconds; int px = 0; foreach (var q in streams) px += q.PixelCount;
                Debug = string.Format("trace {0:0.0} alloc {1:0.0} copy {2:0.0} compose {3:0.0} area {4} pixels {5} streams {6}", t1, t2 - t1, t3 - t2, t4 - t3, area, px, streams.Count);
            }
        }

        private void Compose()
        {
            Array.Copy(still.Pixels, composed.Pixels, still.Pixels.Length);
            foreach (var stream in streams)
                stream.AddLight(composed.Pixels);
        }

        private void DrawFrame(double seconds)
        {
            lock (sync)
            {
                if (streams.Count == 0 || composed == null)
                    return;
                foreach (var stream in streams)
                    stream.Advance(seconds);
                Compose();
                composed.Present(window, position);
            }
        }

        /// <summary>The current frame, for when Windows asks to draw the window again.</summary>
        public void Paint(Graphics g)
        {
            lock (sync)
            {
                if (streams.Count > 0 && composed != null)
                    g.DrawImage(composed.Image, new Rectangle(position.X, position.Y, composed.Width, composed.Height), 0, 0, composed.Width,
                        composed.Height, GraphicsUnit.Pixel);
            }
        }

        private void Release()
        {
            if (still != null)
                still.Dispose();
            if (composed != null)
                composed.Dispose();
            still = composed = null;
        }

        public void Dispose()
        {
            clock.Dispose();
            lock (sync)
            {
                streams = new List<FlowStream>();
                Release();
            }
        }
    }
}
