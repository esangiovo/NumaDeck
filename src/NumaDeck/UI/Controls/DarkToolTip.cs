using System.Drawing;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Tooltip with the dark theme.
    /// </summary>
    internal class DarkToolTip
    {
        private readonly ToolTip t = new ToolTip
        {
            InitialDelay = 350,
            ReshowDelay = 100,
            AutoPopDelay = 15000,
            OwnerDraw = true
        };
        private readonly Control owner;
        private string current;

        public DarkToolTip(Control c)
        {
            owner = c;
            const TextFormatFlags k = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
            t.Popup += (s, e) =>
            {
                var z = TextRenderer.MeasureText(current ?? "", Theme.NormalFont, new Size(Theme.Px(420), 2000), k);
                e.ToolTipSize = new Size(z.Width + Theme.Px(22), z.Height + Theme.Px(18));
            };
            t.Draw += (s, e) =>
            {
                e.Graphics.Clear(Theme.Raised);
                using (var p = new Pen(Theme.Hover))
                    e.Graphics.DrawRectangle(p, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
                TextRenderer.DrawText(e.Graphics, e.ToolTipText, Theme.NormalFont,
                    new Rectangle(Theme.Px(11), Theme.Px(9), e.Bounds.Width - Theme.Px(20), e.Bounds.Height - Theme.Px(16)), Theme.Text, k);
            };
        }

        public void Show(string d)
        {
            if (d == current)
                return;
            current = d;
            t.Hide(owner);
            t.SetToolTip(owner, d);
        }
    }
}
