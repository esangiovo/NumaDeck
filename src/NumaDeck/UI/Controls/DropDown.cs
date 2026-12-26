using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Drop-down list with the dark theme, in place of ComboBox.
    /// </summary>
    internal class DropDown : Control
    {
        /// <summary>
        /// Items of the drop-down; refreshes it when they change.
        /// </summary>
        public class ItemCollection : List<object>
        {
            private readonly DropDown pinned;

            public ItemCollection(DropDown e)
            {
                pinned = e;
            }

            public new void Clear()
            {
                base.Clear();
                pinned.index = -1;
                pinned.Invalidate();
            }
        }

        private int index = -1;
        private bool hover;
        private DateTime closedAt;
        public readonly ItemCollection Items;
        public event EventHandler SelectedIndexChanged = delegate
        {
        };

        public int SelectedIndex
        {
            get
            {
                return index;
            }

            set
            {
                if (index == value)
                    return;
                index = value;
                Invalidate();
                SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public object SelectedItem => index < 0 || index >= Items.Count ? null : Items[index];

        public DropDown(int w)
        {
            Items = new ItemCollection(this);
            Font = Theme.NormalFont;
            Size = new Size(w, Theme.Px(32));
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable | ControlStyles.ResizeRedraw,
                true);
        }

        protected override bool IsInputKey(Keys k) => k == Keys.Up || k == Keys.Down || base.IsInputKey(k);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down && !e.Alt && index < Items.Count - 1)
                SelectedIndex = index + 1;
            else if (e.KeyCode == Keys.Up && index > 0)
                SelectedIndex = index - 1;
            else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || e.KeyCode == Keys.F4)
                OpenMenu();
            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if ((DateTime.Now - closedAt).TotalMilliseconds > 200)
                OpenMenu();
            base.OnMouseDown(e);
        }

        private void OpenMenu()
        {
            if (!Enabled || Items.Count == 0)
                return;
            var m = DarkMenu.Create();
            m.Closed += (s, e) =>
            {
                closedAt = DateTime.Now;
                BeginInvoke((Action)m.Dispose);
            };
            for (int k = 0; k < Items.Count; k++)
            {
                int q = k;
                var it = DarkMenu.AddItem(m, Items[k].ToString(), () => SelectedIndex = q);
                it.AutoSize = false;
                it.Size = new Size(Math.Max(Width - 2, Theme.MeasureWidth(it.Text, Theme.NormalFont) + Theme.Px(40)), Theme.Px(30));
                if (k == index)
                {
                    it.ForeColor = Theme.GameColor;
                    it.Font = Theme.StrongFont;
                }
            }

            m.Show(this, new Point(0, Height + Theme.Px(3)));
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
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
            var r = new Rectangle(0, 0, Width, Height);
            Theme.FillRounded(g, r, Theme.Px(6), hover && Enabled ? Theme.Hover : Theme.Raised);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (Focused)
            {
                using (var p = Theme.RoundedPath(new Rectangle(1, 1, Width - 2, Height - 2), Theme.Px(11)))
                using (var n = new Pen(Theme.Muted))
                    g.DrawPath(n, p);
            }

            Theme.DrawText(g, (SelectedItem ?? "").ToString(), Font, new Rectangle(Theme.Px(11), 0, Width - Theme.Px(40), Height),
                Enabled ? Theme.Text : Theme.Muted, Theme.LeftAlign | TextFormatFlags.NoPadding);
            float x = Width - Theme.Px(20), y = Height / 2f;
            using (var n = new Pen(Theme.Muted, Theme.Scale * 1.6f))
                g.DrawLines(n, new[] { new PointF(x - Theme.Px(4), y - Theme.Px(2)), new PointF(x, y + Theme.Px(2)),
                    new PointF(x + Theme.Px(4), y - Theme.Px(2)) });
        }
    }
}
