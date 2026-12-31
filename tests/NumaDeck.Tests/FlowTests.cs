using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using System.Windows.Forms;
using Xunit;

namespace NumaDeck.Tests
{
    public class FlowTests
    {
        private const int Black = unchecked((int)0xff000000);

        private static int[] Draw(FlowStream stream, Size size)
        {
            var pixels = new int[size.Width * size.Height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = Black;
            stream.AddLight(pixels);
            return pixels;
        }

        private static FlowStream CreateStream(Size size, FlowStream.Motion motion, params Rectangle[] covers)
        {
            var stream = new FlowStream(Color.White, 80, motion);
            stream.Trace(new PointF(10, 50), new PointF(100, 50), new PointF(290, 150), 30, 20, size, 1, new List<Rectangle>(covers));
            return stream;
        }

        [Fact]
        public void LightStaysInsideTheRibbon()
        {
            var size = new Size(300, 200);
            var pixels = Draw(CreateStream(size, new FlowStream.Motion(), new Rectangle(60, 0, 20, 200)), size);
            int lit = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i] == Black)
                    continue;
                lit++;
                int x = i % size.Width, y = i / size.Width;
                Assert.InRange(x, 10, 290);
                Assert.False(x >= 60 && x < 80, "It drew over a card");
                if (x <= 100)
                    Assert.InRange(y, 34, 66);
                else
                    Assert.InRange(y, 34, 162);
            }

            Assert.True(lit > 1000, lit + " pixels");
        }

        [Fact]
        public void LightMoves()
        {
            var size = new Size(300, 200);
            var motion = new FlowStream.Motion { Speed = 400, TargetSpeed = 400 };
            var stream = CreateStream(size, motion);
            var before = Draw(stream, size);
            stream.Advance(1 / 60.0);
            Assert.Equal(400 / 60.0, motion.Distance, 6);
            Assert.NotEqual(before, Draw(stream, size));
        }

        [Fact]
        public void PatternRepeatsWithoutASeam()
        {
            foreach (var values in new[] { FlowPattern.Wide, FlowPattern.Thin })
            {
                for (int lane = 0; lane < FlowPattern.Lanes; lane++)
                {
                    int start = lane * FlowPattern.Length;
                    Assert.InRange(Math.Abs(values[start] - values[start + FlowPattern.Length - 1]), 0, 24);
                }
            }
        }

        [Theory]
        [InlineData(60, 0, 1)]
        [InlineData(75, 0, 1)]
        [InlineData(144, 0, 2)]
        [InlineData(240, 0, 4)]
        [InlineData(60, 0.006, 2)] // Slow drawing: fewer frames instead of more processor.
        [InlineData(60, 0.1, 2)] // Never below 30.
        public void FramesFollowTheScreen(double hertz, double cost, int expected)
        {
            Assert.Equal(expected, DisplayClock.FramesToWait(1 / hertz, cost));
        }

        [Fact]
        public void ClockRunsOnlyWhenAsked()
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
                return;
            int frames = 0;
            using (var clock = new DisplayClock(seconds => Interlocked.Increment(ref frames)))
            {
                Thread.Sleep(200);
                Assert.Equal(0, frames);
                clock.SetRunning(true);
                Thread.Sleep(2000);
                clock.SetRunning(false);
                Thread.Sleep(100);
                int stopped = frames;
                Assert.InRange(stopped, 30, 170);
                Thread.Sleep(200);
                Assert.Equal(stopped, frames);
            }
        }

        [Fact]
        public void ClimbsFromStartToEnd()
        {
            Assert.Equal(0, FlowStream.HeightAt(0), 3);
            Assert.Equal(0.5, FlowStream.HeightAt(0.5), 3);
            Assert.Equal(1, FlowStream.HeightAt(1), 3);
        }

        /// <summary>The details panel is next to the page of the map, not inside it.</summary>
        [Fact]
        public void AnimationDoesNotDrawOverThePanelInFront()
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
                return;
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    PresentBehindPanel();
                }
                catch (Exception e)
                {
                    failure = e;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.True(failure == null, failure + "");
        }

        private static void PresentBehindPanel()
        {
            using (var form = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, TopMost = true,
                ClientSize = new Size(200, 100), ShowInTaskbar = false })
            using (var surface = new PixelSurface(200, 100))
            {
                var page = new Panel { Bounds = new Rectangle(0, 0, 200, 100) };
                var map = new HardwareMap { Bounds = new Rectangle(0, 0, 200, 100) };
                var panel = new Panel { Bounds = new Rectangle(100, 0, 100, 100), BackColor = Color.Blue };
                page.Controls.Add(map);
                form.Controls.Add(panel);
                form.Controls.Add(page);
                panel.BringToFront();
                form.Show();
                Application.DoEvents();
                using (var g = Graphics.FromImage(surface.Image))
                    g.Clear(Color.Red);
                surface.Present(map.Handle, Point.Empty);
                using (var screen = new Bitmap(200, 100, PixelFormat.Format32bppRgb))
                {
                    using (var g = Graphics.FromImage(screen))
                        g.CopyFromScreen(form.Location, Point.Empty, screen.Size);
                    Assert.Equal(Color.Red.ToArgb(), screen.GetPixel(50, 50).ToArgb());
                    Assert.Equal(Color.Blue.ToArgb(), screen.GetPixel(150, 50).ToArgb());
                }
            }
        }
    }
}
