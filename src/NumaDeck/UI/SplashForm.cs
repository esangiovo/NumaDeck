using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Opening screen: a small motherboard whose traces light up as each check finishes.
    /// </summary>
    internal class SplashForm : Form
    {
        private const int RowTop = 128, RowHeight = 44;

        private readonly StartupSequence sequence;
        private readonly Timer animation = new Timer { Interval = 40 };
        private readonly float[] lit = new float[16];

        public SplashForm(StartupSequence startup)
        {
            sequence = startup;
            Text = AppInfo.Name;
            Icon = MainWindow.DrawAppIcon();
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Background;
            DoubleBuffered = true;
            ClientSize = new Size(Theme.Px(760), Theme.Px(430));
            animation.Tick += (s, e) => Animate();
            animation.Start();
        }

        // Each trace takes about a third of a second to light up.
        private void Animate()
        {
            for (int i = 0; i < sequence.Steps.Count && i < lit.Length; i++)
            {
                if (sequence.Steps[i].State >= StepState.Good)
                    lit[i] = Math.Min(1, lit[i] + 0.12f);
            }

            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                animation.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(Theme.Scale, Theme.Scale);
            using (var border = new Pen(Theme.Line))
                g.DrawRectangle(border, 0, 0, 759, 429);
            DrawChip(g, 40, 112, Theme.GameColor, 0);
            DrawChip(g, 40, 268, Theme.AppColor, 1);
            for (int i = 0; i < sequence.Steps.Count; i++)
                DrawTrace(g, i, sequence.Steps[i]);
            g.ResetTransform();
            Write(g, AppInfo.Name, Theme.LargeFont, 40, 28, 400, 34, Theme.Text);
            Write(g, T("Games on one processor, everything else on the other"), Theme.NormalFont, 40, 62, 560, 24, Theme.Muted);
            Write(g, AppInfo.VersionText, Theme.SmallNumberFont, 640, 32, 84, 26, Theme.Muted, true);
            for (int i = 0; i < sequence.Steps.Count; i++)
            {
                var step = sequence.Steps[i];
                bool isDone = step.State >= StepState.Good;
                int y = RowTop + i * RowHeight;
                Write(g, step.Name, Theme.StrongFont, 330, y - 13, 140, 26, step.State == StepState.Waiting ? Theme.Muted : Theme.Text);
                Write(g, isDone ? step.Detail : step.State == StepState.Running ? T("Checking") : "", Theme.NormalFont, 474, y - 13, 256, 26,
                    step.State == StepState.Attention ? Theme.Amber : Theme.Muted);
            }
        }

        private static void Write(Graphics g, string text, Font font, int x, int y, int w, int h, Color color, bool atRight = false)
        {
            var area = new Rectangle(Theme.Px(x), Theme.Px(y), Theme.Px(w), Theme.Px(h));
            Theme.DrawText(g, text, font, area, color, (atRight ? Theme.RightAlign : Theme.LeftAlign) | TextFormatFlags.NoPadding);
        }

        /// <summary>A processor with its cores. The cores light up with the checks.</summary>
        private void DrawChip(Graphics g, int x, int y, Color color, int which)
        {
            Theme.FillRounded(g, new Rectangle(x, y, 122, 122), 8, Theme.Panel);
            float progress = 0;
            for (int i = 0; i < sequence.Steps.Count; i++)
                progress += lit[i] / sequence.Steps.Count;
            int on = (int)Math.Round(progress * 16);
            for (int i = 0; i < 16; i++)
            {
                int cx = x + 15 + i % 4 * 24, cy = y + 15 + i / 4 * 24;
                // The second chip fills from the bottom, so both grow towards each other.
                bool isLit = (which == 0 ? i : 15 - i) < on;
                Theme.FillRounded(g, new Rectangle(cx, cy, 20, 20), 3, isLit ? color : Theme.Raised);
            }
        }

        /// <summary>Copper trace from a processor to one check, with 45 degree bends as on a real board.</summary>
        private void DrawTrace(Graphics g, int index, StartupStep step)
        {
            bool isUpper = index < 3;
            int lane = isUpper ? index : index - 3;
            float y1 = (isUpper ? 142 : 298) + lane * 30, y2 = RowTop + index * RowHeight;
            float x1 = 162, x2 = 306, bend = Math.Abs(y2 - y1), middle = 190 + (isUpper ? 2 - lane : lane) * 14;
            var points = new[] { new PointF(x1, y1), new PointF(middle, y1), new PointF(middle + bend, y2), new PointF(x2, y2) };
            using (var dim = new Pen(Theme.Line, 2.5f) { LineJoin = LineJoin.Round })
                g.DrawLines(dim, points);
            var color = step.State == StepState.Attention ? Theme.Amber : isUpper ? Theme.GameColor : Theme.AppColor;
            if (lit[index] > 0)
            {
                var clip = g.Save();
                g.SetClip(new RectangleF(x1, 0, (x2 - x1) * lit[index], 430));
                using (var bright = new Pen(color, 2.5f) { LineJoin = LineJoin.Round })
                    g.DrawLines(bright, points);
                g.Restore(clip);
            }

            using (var pad = new SolidBrush(lit[index] >= 1 ? color : Theme.Line))
                g.FillEllipse(pad, x2, y2 - 5, 10, 10);
        }
    }
}
