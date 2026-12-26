using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Side menu with an icon and a name for each page.
    /// </summary>
    internal class SideNav : Control
    {
        public readonly string[] Names;
        private const int ItemsTop = 78, ItemStep = 70, VersionHeight = 34;

        /// <summary>Value of "hover" when the mouse is over the version.</summary>
        private const int OverVersion = -2;

        private int current, hover = -1;
        private string version = "";
        private bool hasUpdate;
        public event Action<int> PageSelected = delegate
        {
        };

        /// <summary>The version at the bottom was clicked.</summary>
        public event Action VersionClicked = delegate
        {
        };

        public Image Logo;

        public int Current
        {
            get
            {
                return current;
            }

            set
            {
                current = value;
                Invalidate();
            }
        }

        public SideNav(string[] n)
        {
            Names = n;
            TabStop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable | ControlStyles.ResizeRedraw,
                true);
        }

        /// <summary>Text at the bottom of the menu, highlighted when there is something new.</summary>
        public void SetVersion(string text, bool highlight)
        {
            version = text;
            hasUpdate = highlight;
            Invalidate();
        }

        /// <summary>In a low window the items come closer together, so all of them fit.</summary>
        private Rectangle ItemBounds(int i)
        {
            int top = Theme.Px(ItemsTop), step = Math.Min(Theme.Px(ItemStep), (Height - top - Theme.Px(VersionHeight)) / Names.Length);
            return new Rectangle(Theme.Px(8), top + i * step, Width - Theme.Px(16), Math.Min(Theme.Px(62), step));
        }

        private Rectangle VersionBounds => new Rectangle(0, Height - Theme.Px(VersionHeight), Width, Theme.Px(VersionHeight));

        protected override bool IsInputKey(Keys k) => k == Keys.Up || k == Keys.Down || base.IsInputKey(k);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down && current < Names.Length - 1)
                PageSelected(current + 1);
            if (e.KeyCode == Keys.Up && current > 0)
                PageSelected(current - 1);
            base.OnKeyDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int q = VersionBounds.Contains(e.Location) ? OverVersion : -1;
            for (int i = 0; i < Names.Length; i++)
            {
                if (ItemBounds(i).Contains(e.Location))
                    q = i;
            }

            if (q != hover)
            {
                hover = q;
                Cursor = q == -1 ? Cursors.Default : Cursors.Hand;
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

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (hover >= 0)
                PageSelected(hover);
            else if (hover == OverVersion)
                VersionClicked();
            base.OnMouseDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Panel);
            if (Logo != null)
            {
                int m = Theme.Px(34);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(Logo, new Rectangle((Width - m) / 2, Theme.Px(20), m, m));
            }

            for (int i = 0; i < Names.Length; i++)
            {
                var r = ItemBounds(i);
                bool a = i == current;
                if (a || i == hover)
                    Theme.FillRounded(g, r, Theme.Px(9), a ? Theme.Hover : Theme.Raised);
                Color c = a ? Theme.Text : Theme.Muted;
                if (a && Focused)
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var p = Theme.RoundedPath(new Rectangle(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), Theme.Px(17)))
                    using (var n = new Pen(Theme.Muted))
                        g.DrawPath(n, p);
                }

                DrawGlyph(g, (Page)i, r.X + r.Width / 2f, r.Y + Theme.Px(23), a ? Theme.GameColor : c);
                Theme.DrawText(g, Names[i], Theme.SmallFont, new Rectangle(r.X, r.Y + Theme.Px(38), r.Width, Theme.Px(18)), c,
                    Theme.CenterAlign | TextFormatFlags.NoPadding);
            }

            Theme.DrawText(g, version, Theme.SmallFont, VersionBounds, hasUpdate ? Theme.GameColor : hover == OverVersion ? Theme.Text : Theme.Muted,
                Theme.CenterAlign | TextFormatFlags.NoPadding);
        }

        private static void DrawGlyph(Graphics g, Page page, float x, float y, Color c)
        {
            float u = Theme.Scale;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = new Pen(c, 1.7f * u)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            }

            )
            using (var b = new SolidBrush(c))
            {
                if (page == Page.Map)
                {
                    g.DrawRectangle(p, x - 10 * u, y - 5 * u, 9 * u, 10 * u);
                    g.DrawBezier(p, x - 1 * u, y - 2 * u, x + 4 * u, y - 2 * u, x + 3 * u, y - 7 * u, x + 9 * u, y - 7 * u);
                    g.DrawLine(p, x - 1 * u, y, x + 9 * u, y);
                    g.DrawBezier(p, x - 1 * u, y + 2 * u, x + 4 * u, y + 2 * u, x + 3 * u, y + 7 * u, x + 9 * u, y + 7 * u);
                }
                else if (page == Page.Processes)
                {
                    for (int i = -1; i < 2; i++)
                    {
                        g.FillEllipse(b, x - 10 * u, y + i * 6 * u - 1.6f * u, 3.2f * u, 3.2f * u);
                        g.DrawLine(p, x - 4 * u, y + i * 6 * u, x + 9 * u, y + i * 6 * u);
                    }
                }
                else if (page == Page.Memory)
                {
                    // A memory module.
                    g.DrawRectangle(p, x - 10 * u, y - 5 * u, 20 * u, 9 * u);
                    for (int i = -1; i < 2; i++)
                    {
                        g.FillRectangle(b, x + (i * 6 - 1.7f) * u, y - 2.5f * u, 3.4f * u, 4 * u);
                        g.DrawLine(p, x + i * 6 * u, y + 4 * u, x + i * 6 * u, y + 7 * u);
                    }
                }
                else if (page == Page.Storage)
                {
                    // A stack of disks.
                    g.DrawEllipse(p, x - 9 * u, y - 9 * u, 18 * u, 6 * u);
                    g.DrawLine(p, x - 9 * u, y - 6 * u, x - 9 * u, y + 6 * u);
                    g.DrawLine(p, x + 9 * u, y - 6 * u, x + 9 * u, y + 6 * u);
                    g.DrawArc(p, x - 9 * u, y - 3 * u, 18 * u, 6 * u, 0, 180);
                    g.DrawArc(p, x - 9 * u, y + 3 * u, 18 * u, 6 * u, 0, 180);
                }
                else if (page == Page.Rules)
                {
                    for (int i = -1; i < 2; i++)
                    {
                        g.DrawLine(p, x - 9 * u, y + i * 6 * u, x + 9 * u, y + i * 6 * u);
                        float k = x + (i == 0 ? 4 : -4) * u;
                        g.FillEllipse(b, k - 3 * u, y + i * 6 * u - 3 * u, 6 * u, 6 * u);
                    }
                }
                else if (page == Page.Log)
                {
                    g.DrawEllipse(p, x - 9 * u, y - 9 * u, 18 * u, 18 * u);
                    g.DrawLines(p, new[] { new PointF(x, y - 5 * u), new PointF(x, y), new PointF(x + 4 * u, y + 3 * u) });
                }
                else if (page == Page.About)
                {
                    g.DrawEllipse(p, x - 9 * u, y - 9 * u, 18 * u, 18 * u);
                    g.FillEllipse(b, x - 1.5f * u, y - 5.5f * u, 3 * u, 3 * u);
                    g.DrawLine(p, x, y - 0.5f * u, x, y + 5 * u);
                }
                else
                {
                    g.DrawEllipse(p, x - 3.4f * u, y - 3.4f * u, 6.8f * u, 6.8f * u);
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4;
                        g.DrawLine(p, x + (float)Math.Cos(a) * 6.6f * u, y + (float)Math.Sin(a) * 6.6f * u,
                            x + (float)Math.Cos(a) * 9.6f * u, y + (float)Math.Sin(a) * 9.6f * u);
                    }
                }
            }
        }
    }
}
