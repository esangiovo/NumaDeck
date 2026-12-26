using System;
using System.Drawing;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Message in the middle of an empty page, with a progress bar while something is being read.
    /// </summary>
    internal class MessageView : Control
    {
        private string title = "", text = "";
        private double percent = -1;

        public MessageView()
        {
            Dock = DockStyle.Fill;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw, true);
        }

        /// <param name="progress">From 0 to 100; negative hides the bar.</param>
        public void SetMessage(string heading, string description, double progress = -1)
        {
            title = heading;
            text = description;
            percent = progress;
            AccessibleName = title + ". " + text; // For screen readers: the texts are drawn, not written in labels.
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Panel);
            int width = Math.Min(Width - Theme.Px(40), Theme.Px(560)), x = (Width - width) / 2, y = Height / 2 - Theme.Px(60);
            Theme.DrawText(g, title, Theme.LargeFont, new Rectangle(x, y, width, Theme.Px(34)), Theme.Text, Theme.CenterAlign);
            Theme.DrawText(g, text, Theme.NormalFont, new Rectangle(x, y + Theme.Px(40), width, Theme.Px(44)), Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.PathEllipsis);
            if (percent < 0)
                return;
            var bar = new Rectangle(x + width / 6, y + Theme.Px(96), width * 2 / 3, Theme.Px(8));
            Theme.FillRounded(g, bar, Theme.Px(4), Theme.Line);
            bar.Width = (int)(bar.Width * Math.Min(100, percent) / 100);
            Theme.FillRounded(g, bar, Theme.Px(4), Theme.GameColor);
        }
    }
}
