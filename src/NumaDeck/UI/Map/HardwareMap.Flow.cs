using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NumaDeck
{
    // The movement inside the ribbons.
    internal partial class HardwareMap
    {
        private const double LeastLoad = 0.3;

        private FlowRenderer flow; // Null if animations are off in Windows.

        /// <summary>The cards cover the ribbons that pass behind them.</summary>
        private readonly List<Rectangle> covers = new List<Rectangle>();

        protected override CreateParams CreateParams
        {
            get
            {
                const int ClipSiblings = 0x04000000, ClipChildren = 0x02000000;
                var p = base.CreateParams;
                p.Style |= ClipSiblings | ClipChildren; // The animation must not draw over the details panel.
                return p;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (flow != null)
                flow.SetWindow(Handle);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (flow != null)
                flow.SetWindow(IntPtr.Zero);
            base.OnHandleDestroyed(e);
        }

        /// <summary>Only moves while the window is in front, so it takes nothing from a game.</summary>
        private void UpdateRunning()
        {
            var form = FindForm();
            flow.SetRunning(Visible && form != null && Form.ActiveForm == form && form.WindowState != FormWindowState.Minimized);
        }

        private void UpdateFlow()
        {
            if (flow == null)
                return;
            var loaded = ribbons.FindAll(x => x.Load >= LeastLoad);
            // The same area while the window has the same size, so what was already traced can be used again.
            int left = frame.Width, right = 0;
            foreach (var x in ribbons)
            {
                left = Math.Min(left, Math.Max(0, (int)x.A.X));
                right = Math.Max(right, Math.Min(frame.Width, (int)x.B.X + 1));
            }

            var box = loaded.Count == 0 || right <= left ? Rectangle.Empty : new Rectangle(left, 0, right - left, frame.Height);
            flow.Update(frame, box, motionOf =>
            {
                var motions = new Dictionary<Ribbon, FlowStream.Motion>();
                foreach (var x in loaded) // Also the ones out of focus, so that they go on from where they were.
                    motions[x] = motionOf(x.Key, 70 + x.Load * 1.6);
                var moving = loaded.FindAll(x => focusedRow == null || x.Program.Name == focusedRow);
                return CreateStreams(moving, motions, box);
            });
        }

        /// <summary>The window waits for this: it only traces the ribbons that changed, several at a time.</summary>
        private List<FlowStream> CreateStreams(List<Ribbon> moving, Dictionary<Ribbon, FlowStream.Motion> motions, Rectangle box)
        {
            var inside = covers.FindAll(c => c.IntersectsWith(box)).ConvertAll(c => new Rectangle(c.X - box.X, c.Y - box.Y, c.Width, c.Height));
            string around = box + string.Join("", inside);
            var streams = new FlowStream[moving.Count];
            var shapes = moving.ConvertAll(x => string.Join("|", x.A, x.BendX, x.B, x.StartThickness, x.EndThickness, x.C.ToArgb(), x.Load, around));
            Parallel.For(0, streams.Length, i =>
            {
                TracedRibbon known;
                streams[i] = traced.TryGetValue(moving[i].Key, out known) && known.Shape == shapes[i] && known.Motion == motions[moving[i]]
                    ? known.Stream : CreateStream(moving[i], box, motions[moving[i]], inside);
            });
            if (focusedRow == null)
                traced.Clear();
            for (int i = 0; i < streams.Length; i++)
                traced[moving[i].Key] = new TracedRibbon { Shape = shapes[i], Motion = motions[moving[i]], Stream = streams[i] };
            return new List<FlowStream>(streams);
        }

        /// <summary>Light already prepared for a ribbon, by the key of the ribbon.</summary>
        private readonly Dictionary<string, TracedRibbon> traced = new Dictionary<string, TracedRibbon>();

        private class TracedRibbon
        {
            public string Shape;
            public FlowStream.Motion Motion;
            public FlowStream Stream;
        }

        private static FlowStream CreateStream(Ribbon x, Rectangle box, FlowStream.Motion motion, List<Rectangle> inside)
        {
            var stream = new FlowStream(Mix(x.C, Color.White, 0.38), x.Load, motion);
            Func<PointF, PointF> local = p => new PointF(p.X - box.X, p.Y - box.Y);
            stream.Trace(local(x.A), local(x.BendX), local(x.B), x.StartThickness, x.EndThickness, box.Size, Theme.Scale, inside);
            return stream;
        }
    }
}
