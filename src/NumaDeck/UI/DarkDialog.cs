using System;
using System.Drawing;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Base of the dialogs: dark colors, dark title bar and Esc to close.
    /// </summary>
    internal class DarkDialog : Form
    {
        protected DarkDialog()
        {
            Font = Theme.NormalFont;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Icon = MainWindow.DrawAppIcon();
            KeyPreview = true;
        }

        protected static int Px(int v) => Theme.Px(v);

        protected static Label CreateText(string text, Font font, Color color) => new Label
        {
            Text = text,
            Font = font,
            ForeColor = color,
            AutoSize = false,
            UseMnemonic = false
        };

        /// <summary>Read-only box for long texts, such as release notes and reports.</summary>
        protected static Panel CreateReader(string text)
        {
            var box = new TextBox
            {
                Text = text.Replace("\r", "").Replace("\n", "\r\n"),
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Panel,
                ForeColor = Theme.Text,
                Font = Theme.NormalFont,
                TabStop = false
            };
            box.HandleCreated += (s, e) => Theme.UseDarkFrame(box, "DarkMode_Explorer");
            var frame = new Panel { BackColor = Theme.Panel, Padding = new Padding(Px(12), Px(10), Px(4), Px(10)) };
            frame.Controls.Add(box);
            return frame;
        }

        /// <summary>Places the buttons from right to left and returns the left edge of the last one.</summary>
        protected int PlaceButtons(int right, int y, params FlatButton[] buttons)
        {
            foreach (var b in buttons)
            {
                right -= b.Width;
                b.Location = new Point(right, y);
                right -= Px(8);
                Controls.Add(b);
            }

            return right;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1;
            try
            {
                NativeMethods.DwmSetWindowAttribute(Handle, 20, ref on, 4);
            }
            catch (Exception x) when (x is DllNotFoundException || x is EntryPointNotFoundException)
            {
                // Older Windows: the title bar stays light.
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
                Close();
        }
    }
}
