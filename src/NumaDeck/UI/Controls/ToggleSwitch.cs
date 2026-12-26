using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// On/off switch, in place of CheckBox.
    /// </summary>
    internal class ToggleSwitch : Control
    {
        private bool isChecked, hover;
        public event EventHandler CheckedChanged = delegate
        {
        };

        public bool Checked
        {
            get
            {
                return isChecked;
            }

            set
            {
                if (isChecked == value)
                    return;
                isChecked = value;
                Invalidate();
                CheckedChanged(this, EventArgs.Empty);
            }
        }

        public ToggleSwitch(string t, bool connected)
        {
            Text = t;
            isChecked = connected;
            Font = Theme.NormalFont;
            ForeColor = Theme.Text;
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable,
                true);
            Size = new Size(Theme.MeasureWidth(t, Font) + Theme.Px(58), Theme.Px(28));
        }

        protected override void OnClick(EventArgs e)
        {
            Focus();
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space)
                Checked = !Checked;
            base.OnKeyDown(e);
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

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent == null ? Theme.Background : Parent.BackColor);
            int h = Theme.Px(18), w = Theme.Px(34), y = (Height - h) / 2, x = Theme.Px(3);
            Theme.FillRounded(g, new Rectangle(x, y, w, h), h / 2, isChecked ? Theme.GameColor : hover ? Theme.Hover : Theme.Line);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int d = h - Theme.Px(6);
            using (var b = new SolidBrush(isChecked ? Theme.Background : Theme.Muted))
                g.FillEllipse(b, isChecked ? x + w - d - Theme.Px(3) : x + Theme.Px(3), y + Theme.Px(3), d, d);
            if (Focused)
            {
                using (var p = Theme.RoundedPath(new Rectangle(x - 2, y - 2, w + 4, h + 4), h + 3))
                using (var n = new Pen(Theme.Muted))
                    g.DrawPath(n, p);
            }

            Theme.DrawText(g, Text, Font, new Rectangle(x + w + Theme.Px(11), 0, Width - w - Theme.Px(14), Height),
                Enabled ? ForeColor : Theme.Muted, Theme.LeftAlign | TextFormatFlags.NoPadding);
        }
    }
}
