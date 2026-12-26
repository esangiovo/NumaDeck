using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Bar below a list with the details of the selected item and what can be done with it.
    /// </summary>
    internal class DetailsBar : Panel
    {
        private readonly Label title = CreateLabel(Theme.StrongFont, Theme.Text), text = CreateLabel(Theme.SmallFont, Theme.Muted);
        private readonly List<FlatButton> buttons = new List<FlatButton>();

        public DetailsBar()
        {
            BackColor = Theme.Panel;
            Height = Theme.Px(126);
            Dock = DockStyle.Bottom;
            title.AutoEllipsis = true;
            Controls.Add(title);
            Controls.Add(text);
        }

        private static Label CreateLabel(Font font, Color color) => new Label
        {
            Font = font,
            ForeColor = color,
            AutoSize = false,
            UseMnemonic = false
        };

        public void SetText(string heading, string description)
        {
            title.Text = heading;
            text.Text = description;
        }

        /// <summary>Replaces the buttons. The first one is highlighted if it is the main action.</summary>
        public void SetButtons(params FlatButton[] list)
        {
            foreach (var old in buttons)
            {
                Controls.Remove(old);
                old.Dispose();
            }

            buttons.Clear();
            buttons.AddRange(list);
            Controls.AddRange(list);
            Arrange();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Arrange();
        }

        private void Arrange()
        {
            int margin = Theme.Px(14), width = Math.Max(10, Width - margin * 2);
            title.SetBounds(margin, Theme.Px(8), width, Theme.Px(22));
            text.SetBounds(margin, Theme.Px(32), width, Theme.Px(48));
            int x = margin;
            foreach (var b in buttons)
            {
                b.Location = new Point(x, Theme.Px(84));
                x += b.Width + Theme.Px(8);
            }
        }
    }
}
