using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Row of short status items at the top of the map.
    /// </summary>
    internal class StatusBand : Control
    {
        private const int SmallestUnit = 138;

        private List<StatusItem> items = new List<StatusItem>();
        private int hover = -1;
        public event Action<int> Navigate = delegate
        {
        };
        private readonly DarkToolTip tip;

        public StatusBand()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw,
                true);
            tip = new DarkToolTip(this);
        }

        public void SetItems(List<StatusItem> l)
        {
            items = l;
            Invalidate();
        }

        /// <summary>In a narrow window the last items are left out.</summary>
        private int VisibleCount
        {
            get
            {
                double units = 0;
                int count = 0;
                while (count < items.Count && (units + items[count].Weight) * Theme.Px(SmallestUnit) <= Width)
                    units += items[count++].Weight;
                return Math.Max(1, count);
            }
        }

        private Rectangle ItemBounds(int i)
        {
            double before = 0, total = 0;
            for (int k = 0; k < VisibleCount && k < items.Count; k++)
            {
                total += items[k].Weight;
                if (k < i)
                    before += items[k].Weight;
            }

            int left = (int)(before * Width / total), right = (int)((before + items[i].Weight) * Width / total);
            return new Rectangle(left, 0, right - left, Height);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int q = -1;
            for (int i = 0; i < VisibleCount && i < items.Count; i++)
            {
                if (ItemBounds(i).Contains(e.Location))
                    q = i;
            }

            if (q != hover)
            {
                hover = q;
                Cursor = q >= 0 && items[q].TargetTab > 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }

            tip.Show(q < 0 ? null : items[q].Tip);
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (hover >= 0 && hover < items.Count && items[hover].TargetTab > 0)
                Navigate(items[hover].TargetTab);
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Background);
            Theme.FillRounded(g, new Rectangle(0, 0, Width, Height), Theme.Px(8), Theme.Panel);
            for (int i = 0; i < VisibleCount && i < items.Count; i++)
            {
                var r = ItemBounds(i);
                var x = items[i];
                int m = Theme.Px(16);
                if (i == hover && x.TargetTab > 0)
                    Theme.FillRounded(g,
                        new Rectangle(r.X + Theme.Px(3), r.Y + Theme.Px(3), r.Width - Theme.Px(6), r.Height - Theme.Px(6)), Theme.Px(6),
                        Theme.Raised);
                if (i > 0 && i != hover && i != hover + 1)
                {
                    using (var p = new Pen(Theme.Line))
                        g.DrawLine(p, r.X, Theme.Px(13), r.X, Height - Theme.Px(13));
                }

                Theme.DrawText(g, x.Label, Theme.SmallFont, new Rectangle(r.X + m, Theme.Px(8), r.Width - m * 2, Theme.Px(18)),
                    Theme.Muted, Theme.LeftAlign | TextFormatFlags.NoPadding);
                if (x.Switches != null)
                {
                    DrawSwitches(g, x.Switches, r.X + m);
                    continue;
                }

                int b = 0;
                if (x.Level > 0)
                {
                    DrawDot(g, r.X + m, x.Level == 1 ? Theme.GameColor : Theme.Amber);
                    b = Theme.Px(14);
                }

                Theme.DrawText(g, x.Value, Theme.StrongFont,
                    new Rectangle(r.X + m + b, Theme.Px(27), r.Width - m - b - Theme.Px(6), Theme.Px(22)),
                    x.Level == 2 ? Theme.Amber : Theme.Text, Theme.LeftAlign | TextFormatFlags.NoPadding);
            }
        }

        private static void DrawDot(Graphics g, int x, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var brush = new SolidBrush(color))
                g.FillEllipse(brush, x, Theme.Px(34), Theme.Px(8), Theme.Px(8));
        }

        private static void DrawSwitches(Graphics g, List<KeyValuePair<string, bool>> switches, int x)
        {
            foreach (var s in switches)
            {
                DrawDot(g, x, s.Value ? Theme.GameColor : Theme.Line);
                x += Theme.Px(13);
                int width = Theme.MeasureWidth(s.Key, Theme.StrongFont);
                Theme.DrawText(g, s.Key, Theme.StrongFont, new Rectangle(x, Theme.Px(27), width + Theme.Px(4), Theme.Px(22)),
                    s.Value ? Theme.Text : Theme.Muted, Theme.LeftAlign | TextFormatFlags.NoPadding);
                x += width + Theme.Px(12);
            }
        }
    }
}
