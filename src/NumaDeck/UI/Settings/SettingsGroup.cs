using System.Drawing;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// A block of related settings, from top to bottom, with a title.
    /// </summary>
    internal class SettingsGroup : FlowLayoutPanel
    {
        public const int ContentWidth = 400, FullWidth = 464;

        public SettingsGroup(string title)
        {
            FlowDirection = FlowDirection.TopDown;
            WrapContents = false;
            BackColor = Theme.Panel;
            Padding = new Padding(Theme.Px(20), Theme.Px(14), Theme.Px(12), Theme.Px(14));
            AddTitle(title);
        }

        public void AddTitle(string text) => Controls.Add(NewLabel(text, Theme.MediumFont, Theme.Text, 34, 6, false));

        /// <summary>A choice, with its name above.</summary>
        public void AddChoice(string name, DropDown choice)
        {
            Controls.Add(NewLabel(name, Theme.SmallFont, Theme.Muted, 22, 4, false));
            Controls.Add(choice);
        }

        /// <summary>Two lines of explanation; the text can change later.</summary>
        public Label AddNote(string text = "")
        {
            var label = NewLabel(text, Theme.SmallFont, Theme.Muted, 38, 6, true);
            Controls.Add(label);
            return label;
        }

        private static Label NewLabel(string text, Font font, Color color, int height, int space, bool wraps) => new Label
        {
            Text = text,
            Font = font,
            ForeColor = color,
            AutoSize = false,
            AutoEllipsis = !wraps,
            TextAlign = wraps ? ContentAlignment.TopLeft : ContentAlignment.MiddleLeft,
            UseMnemonic = false,
            Size = new Size(Theme.Px(ContentWidth), Theme.Px(height)),
            Margin = new Padding(0, Theme.Px(space), 0, 0)
        };
    }
}
