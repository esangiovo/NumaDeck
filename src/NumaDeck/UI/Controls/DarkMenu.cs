using System;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Dark context menus.
    /// </summary>
    internal static class DarkMenu
    {
        public static ContextMenuStrip Create() => new ContextMenuStrip
        {
            Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors())
            {
                RoundedEdges = false
            },
            BackColor = Theme.Raised,
            ForeColor = Theme.Text,
            Font = Theme.NormalFont,
            ShowImageMargin = false
        };

        public static ToolStripItem AddItem(ContextMenuStrip m, string t, Action a)
        {
            var i = new ToolStripMenuItem(t, null, (s, e) => a())
            {
                ForeColor = Theme.Text,
                Padding = new Padding(0, Theme.Px(3), 0, Theme.Px(3))
            };
            m.Items.Add(i);
            return i;
        }
    }
}
