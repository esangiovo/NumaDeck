using System;
using System.Drawing;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Groups side by side, or one below the other in a narrow window.
    /// </summary>
    internal class SettingsColumns : Panel
    {
        private const int Gap = 16;

        public SettingsColumns(params SettingsGroup[] groups)
        {
            BackColor = Theme.Background;
            AutoScroll = true;
            Controls.AddRange(groups);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            int gap = Theme.Px(Gap), column = Theme.Px(SettingsGroup.FullWidth), tallest = 0;
            bool fits = Width >= (column + gap) * Controls.Count - gap;
            foreach (Control group in Controls)
                tallest = Math.Max(tallest, group.PreferredSize.Height);
            int x = AutoScrollPosition.X, y = AutoScrollPosition.Y;
            foreach (Control group in Controls)
            {
                int height = fits ? tallest : group.PreferredSize.Height;
                group.Bounds = new Rectangle(x, y, column, height);
                if (fits)
                    x += column + gap;
                else
                    y += height + gap;
            }

            base.OnLayout(e);
        }
    }
}
