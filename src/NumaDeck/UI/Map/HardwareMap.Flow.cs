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
            var moving = ribbons.FindAll(x => x.Load >= LeastLoad && (focusedRow == null || x.Program.Name == focusedRow));
            var box = Rectangle.Empty;
            foreach (var x in moving)
            {
                float half = Math.Max(x.StartThickness, x.EndThickness) / 2 + 2;
                var around = Rectangle.FromLTRB((int)x.A.X, (int)(Math.Min(x.A.Y, x.B.Y) - half), (int)x.B.X + 1,
                    (int)(Math.Max(x.A.Y, x.B.Y) + half) + 1);
                box = box.IsEmpty ? around : Rectangle.Union(box, around);
            }

            box.Intersect(new Rectangle(0, 0, frame.Width, frame.Height));
            flow.Update(frame, box, motionOf =>
            {
                var motions = moving.ConvertAll(x => motionOf(x.Key, 70 + x.Load * 1.6));
                var inside = covers.FindAll(c => c.IntersectsWith(box)).ConvertAll(c => new Rectangle(c.X - box.X, c.Y - box.Y, c.Width, c.Height));
                var streams = new FlowStream[moving.Count];
                // The window waits for this, and one ribbon does not depend on the others.
                Parallel.For(0, streams.Length, i => streams[i] = CreateStream(moving[i], box, motions[i], inside));
                return new List<FlowStream>(streams);
            });
        }

        private FlowStream CreateStream(Ribbon x, Rectangle box, FlowStream.Motion motion, List<Rectangle> inside)
        {
            var stream = new FlowStream(Mix(x.C, Color.White, 0.38), x.Load, motion);
            Func<PointF, PointF> local = p => new PointF(p.X - box.X, p.Y - box.Y);
            stream.Trace(local(x.A), local(x.BendX), local(x.B), x.StartThickness, x.EndThickness, box.Size, Theme.Scale, inside);
            return stream;
        }
    }
}
