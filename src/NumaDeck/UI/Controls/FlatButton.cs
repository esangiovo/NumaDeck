using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Flat button. As a tab or filter, IsActive marks the selected one.
    /// </summary>
    internal class FlatButton : Control
    {
        private bool hover;
        public bool IsActive, IsTab, IsPrimary;

        public FlatButton(string t, EventHandler h)
        {
            Text = t;
            Font = Theme.StrongFont;
            Height = Theme.Px(34);
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable,
                true);
            Measure();
            Click += h;
        }

        public void Measure()
        {
            Width = Theme.MeasureWidth(Text, Font) + Theme.Px(30);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            Invalidate();
            base.OnMouseLeave(e);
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

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            Invalidate();
            base.OnTextChanged(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
                OnClick(EventArgs.Empty);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent == null ? Theme.Background : Parent.BackColor);
            var r = new Rectangle(0, 0, Width, Height);
            Color f = IsPrimary ? Theme.GameColor : IsActive ? Theme.Hover : IsTab ? Parent.BackColor : Theme.Raised;
            if (hover && Enabled && !IsPrimary)
                f = Theme.Hover;
            Theme.FillRounded(g, r, Theme.Px(6), f);
            if (Focused && !IsTab)
            {
                using (var p = Theme.RoundedPath(new Rectangle(1, 1, Width - 2, Height - 2), Theme.Px(11)))
                using (var n = new Pen(Theme.Muted))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.DrawPath(n, p);
                }
            }

            Theme.DrawText(g, Text, Font, r,
                !Enabled ? Color.FromArgb(100, 106, 118) : IsPrimary ? Theme.Background : IsActive || !IsTab ? Theme.Text : Theme.Muted,
                Theme.CenterAlign);
        }
    }
}
