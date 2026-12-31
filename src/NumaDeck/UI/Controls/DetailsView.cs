using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Scrollable list of details, used by the side panel and by the About page.
    /// </summary>
    internal class DetailsView : Control
    {
        private DetailsList items = new DetailsList();
        private int scroll, total, hover = -1;
        private bool dragOffset;
        private const TextFormatFlags WrapFlags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl;

        public DetailsView()
        {
            BackColor = Theme.Panel;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable,
                true);
        }

        private static readonly Color Dimmed = Color.FromArgb(104, 124, 128);

        private static int Px(int v) => Theme.Px(v);

        private int ContentWidth => Width - Px(36);
        private static int PairColumn => Px(150);
        private static int NameWidth => Px(144);

        public void SetItems(DetailsList n, bool header)
        {
            Text = n.ToText(); // For screen readers: the items are drawn, not written in labels.
            items = n;
            if (header)
                scroll = 0;
            Measure();
            Invalidate();
        }

        private void Measure()
        {
            total = Px(8);
            foreach (var p in items)
            {
                p.Height = p.Kind == BlockKind.Heading ? Px(40) : p.Kind == BlockKind.Chips ? ArrangeChips(p, 0, 0, ContentWidth, null) + Px(10) : p.Kind == BlockKind.Row ? Px(44) : p.Kind == BlockKind.CoreGrid
                    ? Px(54) : p.Kind == BlockKind.History ? Px(96) : p.Kind == BlockKind.Text
                    ? TextRenderer.MeasureText(p.A ?? "", Theme.NormalFont, new Size(ContentWidth, 9000), WrapFlags).Height + Px(12)
                    : MeasurePair(p);
                total += p.Height;
            }

            total += Px(14);
            ClampScroll();
        }

        /// <summary>Name on the left, value on the right; either one may need several lines.</summary>
        private int MeasurePair(DrawerItem p)
        {
            int name = TextRenderer.MeasureText(p.A ?? "", Theme.NormalFont, new Size(NameWidth, 9000), WrapFlags).Height;
            int value = TextRenderer.MeasureText(p.B ?? "", Theme.NormalFont, new Size(Math.Max(20, ContentWidth - PairColumn), 9000),
                WrapFlags).Height;
            return Math.Max(Px(25), Math.Max(name, value) + Px(7));
        }

        private void ClampScroll()
        {
            scroll = Math.Max(0, Math.Min(scroll, total - Height));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Measure();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            scroll -= e.Delta / 2;
            ClampScroll();
            Invalidate();
            base.OnMouseWheel(e);
        }

        private int RowAt(int y)
        {
            int t = Px(8) - scroll;
            for (int i = 0; i < items.Count; i++)
            {
                if (y >= t && y < t + items[i].Height)
                    return i;
                t += items[i].Height;
            }

            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragOffset)
            {
                scroll = (int)((double)(e.Y - Px(20)) / Math.Max(1, Height - Px(40)) * (total - Height));
                ClampScroll();
                Invalidate();
                return;
            }

            int i = RowAt(e.Y);
            if (i >= 0 && items[i].OnClick == null)
                i = -1;
            if (i != hover)
            {
                hover = i;
                Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }

            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            if (Form.ActiveForm == FindForm())
                Focus();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (total > Height && e.X > Width - Px(14))
                dragOffset = true;
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            dragOffset = false;
            base.OnMouseUp(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = RowAt(e.Y);
            if (e.X <= Width - Px(14) && i >= 0 && items[i].OnClick != null)
                items[i].OnClick();
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Panel);
            int x = Px(18), y = Px(8) - scroll, w = ContentWidth;
            for (int i = 0; i < items.Count; i++)
            {
                var p = items[i];
                if (y + p.Height > 0 && y < Height)
                    Draw(g, p, x, y, w, i == hover);
                y += p.Height;
            }

            if (total > Height)
            {
                int h = Math.Max(Px(30), Height * Height / total);
                Theme.FillRounded(g, new Rectangle(Width - Px(9), (int)((double)scroll / (total - Height) * (Height - h)), Px(5), h),
                    Px(2), Theme.Hover);
            }
        }

        private static void Draw(Graphics g, DrawerItem p, int x, int y, int w, bool em)
        {
            if (p.Kind == BlockKind.Heading)
            {
                Theme.DrawText(g, p.A, Theme.StrongFont, new Rectangle(x, y + Px(12), w - Px(120), Px(24)), Theme.Text,
                    Theme.LeftAlign | TextFormatFlags.NoPadding);
                if (p.B != null)
                    Theme.DrawText(g, p.B, Theme.SmallFont, new Rectangle(x + w - Px(220), y + Px(12), Px(220), Px(24)), Theme.Muted,
                        Theme.RightAlign | TextFormatFlags.NoPadding);
                return;
            }

            if (p.Kind == BlockKind.Chips)
            {
                ArrangeChips(p, x, y + Px(2), w, (chip, bounds) => DrawChip(g, chip, bounds));
                return;
            }

            if (p.Kind == BlockKind.Text)
            {
                TextRenderer.DrawText(g, p.A, Theme.NormalFont, new Rectangle(x, y + Px(2), w, p.Height),
                    p.Color == Theme.Text ? Theme.Muted : p.Color, WrapFlags);
                return;
            }

            if (p.Kind == BlockKind.Pair)
            {
                TextRenderer.DrawText(g, p.A, Theme.NormalFont, new Rectangle(x, y + Px(2), NameWidth, p.Height), Theme.Muted, WrapFlags);
                TextRenderer.DrawText(g, p.B, Theme.NormalFont, new Rectangle(x + Px(150), y + Px(2), w - Px(150), p.Height), p.Color,
                    WrapFlags);
                return;
            }

            if (p.Kind == BlockKind.Row)
            {
                var r = new Rectangle(x - Px(8), y + Px(2), w + Px(16), p.Height - Px(4));
                if (em)
                    Theme.FillRounded(g, r, Px(6), Theme.Raised);
                int lx = x;
                if (p.Icon != null)
                {
                    Theme.DrawIcon(g, p.Icon == "" ? null : p.Icon, p.A, new Rectangle(x, y + Px(10), Px(24), Px(24)));
                    lx += Px(36);
                }

                int cv = Math.Max(Px(64), Theme.MeasureWidth(p.C ?? "", Theme.SmallNumberFont) + Px(8));
                Theme.DrawText(g, p.A, Theme.StrongFont, new Rectangle(lx, y + Px(4), x + w - cv - lx, Px(19)), Theme.Text,
                    Theme.LeftAlign | TextFormatFlags.NoPadding);
                Theme.DrawText(g, p.B, Theme.SmallFont, new Rectangle(lx, y + Px(22), x + w - cv - lx, Px(17)), Theme.Muted,
                    Theme.LeftAlign | TextFormatFlags.NoPadding);
                Theme.DrawText(g, p.C, Theme.SmallNumberFont, new Rectangle(x + w - cv, y, cv, p.Percent >= 0 ? Px(34) : p.Height),
                    p.Color, Theme.RightAlign | TextFormatFlags.NoPadding);
                if (p.Percent >= 0)
                {
                    var b = new Rectangle(x + w - cv + Px(8), y + Px(33), cv - Px(8), Px(4));
                    Theme.FillRounded(g, b, Px(2), Theme.Hover);
                    int lb = (int)(b.Width * Math.Min(1, p.Percent / 100));
                    if (lb >= Px(4))
                        Theme.FillRounded(g, new Rectangle(b.X, b.Y, lb, b.Height), Px(2), p.Color);
                }

                return;
            }

            if (p.Kind == BlockKind.CoreGrid)
            {
                // One small square per logical core, brighter where the process worked more.
                int n = p.Values.Length;
                if (n == 0)
                    return;
                double max = 0.01;
                foreach (var v in p.Values)
                    max = Math.Max(max, v);
                int row = n > 32 ? 2 : 1, column = (n + row - 1) / row;
                float cw = (float)w / column, ch = Px(20);
                for (int i = 0; i < n; i++)
                {
                    var r = new RectangleF(x + i % column * cw, y + Px(3) + i / column * (ch + Px(3)), cw - Px(2), ch);
                    Color c = p.Highlight != null && p.Highlight[i] > 0.5 ? Theme.GameColor : Theme.AppColor;
                    double f = p.Values[i] <= 0 ? 0 : 0.25 + 0.75 * p.Values[i] / max;
                    using (var b = new SolidBrush(Color.FromArgb((int)(Theme.Raised.R + (c.R - Theme.Raised.R) * f),
                        (int)(Theme.Raised.G + (c.G - Theme.Raised.G) * f), (int)(Theme.Raised.B + (c.B - Theme.Raised.B) * f))))
                        g.FillRectangle(b, r);
                }

                return;
            }

            // History: two lines, one per logical core.
            var q = new Rectangle(x, y + Px(4), w, Px(78));
            Theme.FillRounded(g, q, Px(5), Theme.Background);
            using (var pn = new Pen(Theme.Raised))
                g.DrawLine(pn, q.X, q.Y + q.Height / 2, q.Right, q.Y + q.Height / 2);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawCurve(g, q, p.Highlight, Color.FromArgb(150, Theme.Muted));
            DrawCurve(g, q, p.Values, p.Color);
            g.SmoothingMode = SmoothingMode.Default;
        }

        /// <summary>Places the chips in lines, calls "draw" for each one, if given, and returns the height used.</summary>
        private static int ArrangeChips(DrawerItem item, int x, int y, int width, Action<CpuFeature, Rectangle> draw)
        {
            int left = x, top = y, height = Px(24), gap = Px(6);
            foreach (var chip in item.Chips)
            {
                int chipWidth = Theme.MeasureWidth(chip.Name, Theme.SmallFont) + Px(18);
                if (left > x && left + chipWidth > x + width)
                {
                    left = x;
                    top += height + gap;
                }

                if (draw != null)
                    draw(chip, new Rectangle(left, top, chipWidth, height));
                left += chipWidth + gap;
            }

            return top + height - y;
        }

        private static void DrawChip(Graphics g, CpuFeature chip, Rectangle bounds)
        {
            Theme.FillRounded(g, bounds, Px(6), chip.IsPresent ? Theme.Hover : Theme.Background);
            Theme.DrawText(g, chip.Name, Theme.SmallFont, bounds, chip.IsPresent ? Theme.GameColor : Dimmed,
                Theme.CenterAlign | TextFormatFlags.NoPadding);
        }

        private static void DrawCurve(Graphics g, Rectangle q, double[] d, Color c)
        {
            if (d == null || d.Length < 2)
                return;
            int max = 60;
            float step = (float)q.Width / (max - 1), x0 = q.Right - (d.Length - 1) * step;
            var p = new PointF[d.Length];
            for (int i = 0; i < d.Length; i++)
                p[i] = new PointF(x0 + i * step, q.Bottom - Px(4) - (float)(Math.Min(100, d[i]) / 100 * (q.Height - Px(8))));
            using (var n = new Pen(c, 1.8f * Theme.Scale)
            {
                LineJoin = LineJoin.Round
            }

            )
                g.DrawLines(n, p);
        }
    }
}
