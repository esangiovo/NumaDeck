using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// About page: version, updates, help and license on the left; the PC on the right.
    /// </summary>
    internal class AboutPage : Panel
    {
        private const int CardWidth = 464, TextWidth = 420, NameWidth = 130;

        private readonly string appFolder;
        private readonly FlowLayoutPanel left = CreateCard(), right = CreateCard();
        private readonly FlowLayoutPanel details = CreateColumn();
        private readonly Label updateStatus = CreateText("", Theme.NormalFont, Theme.Muted, 22);
        private readonly FlatButton updateButton;
        private List<KeyValuePair<string, string>> pc = new List<KeyValuePair<string, string>>();

        /// <summary>The user wants to look for a new version, or to see the one already found.</summary>
        public event Action UpdateRequested = delegate
        {
        };

        /// <param name="folder">Folder of the program.</param>
        /// <param name="logo">Icon of the program.</param>
        public AboutPage(string folder, Image logo)
        {
            appFolder = folder;
            BackColor = Theme.Background;
            updateButton = new FlatButton(T("Check now"), (s, e) => UpdateRequested());
            bool isInstalled = Installation.IsInstalled(Application.ExecutablePath);
            left.Controls.Add(CreateTitle(logo, isInstalled));
            left.Controls.Add(CreateText(T("Games on one processor, everything else on the other. It also shows where the memory and the disk space go."),
                Theme.NormalFont, Theme.Muted, 44));
            AddUpdates();
            AddHelp();
            AddLicense();
            AddPc();
            Controls.Add(left);
            Controls.Add(right);
        }

        /// <summary>Result of the last check, and the version found, if any.</summary>
        public void ShowUpdate(string status, ReleaseInfo release)
        {
            updateStatus.Text = release == null ? status : T("NumaDeck {0} is available", release.Version);
            updateStatus.ForeColor = release == null ? Theme.Muted : Theme.GameColor;
            updateButton.Text = release == null ? T("Check now") : T("See and update");
            updateButton.IsPrimary = release != null;
            updateButton.Measure();
        }

        /// <summary>Names and values that describe the PC.</summary>
        public void ShowPc(List<KeyValuePair<string, string>> values)
        {
            pc = values;
            details.SuspendLayout();
            while (details.Controls.Count > 0)
                details.Controls[0].Dispose();
            foreach (var x in values)
                details.Controls.Add(CreateRow(x.Key, x.Value));
            details.ResumeLayout();
        }

        private static FlowLayoutPanel CreateColumn() => new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Margin = Padding.Empty,
            BackColor = Theme.Panel
        };

        private static FlowLayoutPanel CreateCard()
        {
            var card = CreateColumn();
            card.AutoSize = false;
            card.AutoScroll = true;
            card.Padding = new Padding(Theme.Px(20), Theme.Px(18), Theme.Px(12), Theme.Px(10));
            return card;
        }

        private static Label CreateText(string text, Font font, Color color, int height, int width = TextWidth) => new Label
        {
            Text = text,
            Font = font,
            ForeColor = color,
            AutoSize = false,
            AutoEllipsis = true,
            Size = new Size(Theme.Px(width), Theme.Px(height)),
            Margin = new Padding(0, 0, 0, Theme.Px(6)),
            UseMnemonic = false
        };

        private static Label CreateHeading(string text)
        {
            var heading = CreateText(text, Theme.MediumFont, Theme.Text, 26);
            heading.Margin = new Padding(0, Theme.Px(16), 0, Theme.Px(4));
            return heading;
        }

        private static FlowLayoutPanel CreateButtons(params FlatButton[] buttons)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty, BackColor = Theme.Panel };
            foreach (var b in buttons)
            {
                b.Margin = new Padding(0, 0, Theme.Px(8), 0);
                row.Controls.Add(b);
            }

            return row;
        }

        private static Panel CreateTitle(Image logo, bool isInstalled)
        {
            var panel = new Panel { Size = new Size(Theme.Px(TextWidth), Theme.Px(80)), Margin = Padding.Empty, BackColor = Theme.Panel };
            panel.Controls.Add(new PictureBox { Image = logo, SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(Theme.Px(64), Theme.Px(64)) });
            var name = CreateText(AppInfo.Name, Theme.LargeFont, Theme.Text, 32, 330);
            name.Location = new Point(Theme.Px(80), Theme.Px(2));
            var version = CreateText(isInstalled ? T("Version {0}, installed", AppInfo.VersionText) : T("Version {0}, portable", AppInfo.VersionText),
                Theme.NormalFont, Theme.Muted, 24, 330);
            version.Location = new Point(Theme.Px(80), Theme.Px(36));
            panel.Controls.Add(name);
            panel.Controls.Add(version);
            return panel;
        }

        private FlatButton CreateLink(string text, string path)
            => new FlatButton(text, (s, e) => Report(WindowsShell.Run(AppInfo.ProjectUrl + path), AppInfo.ProjectUrl));

        private void Report(bool worked, string address)
        {
            if (!worked)
                updateStatus.Text = address;
        }

        private void AddUpdates()
        {
            left.Controls.Add(CreateHeading(T("Updates")));
            left.Controls.Add(updateStatus);
            left.Controls.Add(CreateButtons(updateButton, CreateLink(T("What changed"), "/releases")));
            updateButton.Enabled = AppInfo.HasRepository;
        }

        private void AddHelp()
        {
            string guide = Localizer.Language == Localizer.Portuguese ? "/blob/main/docs/guia.pt-BR.md" : "/blob/main/docs/guide.md";
            var buttons = CreateButtons(CreateLink(T("Guide"), guide), CreateLink(T("Report a problem"), "/issues/new/choose"),
                CreateLink(T("Project page"), ""));
            buttons.Enabled = AppInfo.HasRepository;
            left.Controls.Add(CreateHeading(T("Help")));
            left.Controls.Add(buttons);
        }

        private void AddLicense()
        {
            left.Controls.Add(CreateHeading(T("License")));
            left.Controls.Add(CreateText(T("Free and open source, under the GPL-3.0. It comes with no warranty. The photos of the cards are from Wikimedia Commons, with author and license on each one."),
                Theme.NormalFont, Theme.Muted, 62));
            left.Controls.Add(CreateButtons(new FlatButton(T("Read the license"),
                (s, e) => Report(WindowsShell.Run("https://www.gnu.org/licenses/gpl-3.0.html"), "https://www.gnu.org/licenses/gpl-3.0.html"))));
        }

        private void AddPc()
        {
            FlatButton copy = null;
            copy = new FlatButton(T("Copy"), (s, e) => copy.Text = Copy() ? T("Copied") : T("Copy"));
            var buttons = CreateButtons(copy, new FlatButton(T("Open the program folder"), (s, e) => WindowsShell.Show(appFolder)));
            buttons.Margin = new Padding(0, Theme.Px(12), 0, 0);
            var heading = CreateHeading(T("This PC"));
            heading.Margin = new Padding(0, 0, 0, Theme.Px(8));
            right.Controls.Add(heading);
            right.Controls.Add(details);
            right.Controls.Add(buttons);
        }

        private Panel CreateRow(string name, string value)
        {
            int lines = value.Split('\n').Length, height = 20 * lines + 8;
            int width = Math.Max(200, (int)(right.Width / Theme.Scale) - NameWidth - 50);
            var row = new Panel { Size = new Size(Theme.Px(NameWidth + width), Theme.Px(height)), Margin = Padding.Empty, BackColor = Theme.Panel };
            row.Controls.Add(CreateText(name, Theme.NormalFont, Theme.Muted, height, NameWidth - 10));
            var text = CreateText(value, Theme.NormalFont, Theme.Text, height, width);
            text.Location = new Point(Theme.Px(NameWidth), 0);
            row.Controls.Add(text);
            return row;
        }

        private bool Copy()
        {
            var text = new StringBuilder(AppInfo.Name + " " + AppInfo.VersionText + "\r\n");
            foreach (var x in pc)
                text.AppendLine(x.Key + ": " + x.Value.Replace("\n", ", "));
            try
            {
                // Meant to be pasted in public: a portable program may be inside the user's folder.
                Clipboard.SetText(CrashReport.Sanitize(text.ToString(), null));
                return true;
            }
            catch (ExternalException)
            {
                return false; // Another program is holding the clipboard.
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (left == null || Width == 0)
                return;
            int width = Theme.Px(CardWidth), gap = Theme.Px(16), top = Theme.Px(4);
            left.SetBounds(0, top, width, Height - top);
            right.SetBounds(width + gap, top, Math.Max(Theme.Px(200), Width - width - gap), Height - top);
        }
    }
}
