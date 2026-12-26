using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Asks whether to install a new version and installs it.
    /// </summary>
    internal class UpdateDialog : DarkDialog
    {
        private readonly ReleaseInfo release;
        private readonly Label status;
        private readonly FlatButton install, later, skip;
        private bool isInstalling;

        private UpdateDialog(ReleaseInfo newRelease, AppConfig config)
        {
            release = newRelease;
            Text = AppInfo.Name;
            ClientSize = new Size(Px(600), Px(440));
            int x = Px(24), w = ClientSize.Width - x * 2;
            var title = CreateText(T("NumaDeck {0} is available", release.Version), Theme.LargeFont, Theme.Text);
            title.SetBounds(x, Px(18), w, Px(34));
            var intro = CreateText(T("You have {0}. Do you want to update now? Your settings are kept and the program opens again by itself.",
                AppInfo.VersionText), Theme.NormalFont, Theme.Muted);
            intro.SetBounds(x, Px(56), w, Px(42));
            var notes = CreateReader(release.Notes.Trim() == "" ? T("This version has no notes.") : release.Notes);
            notes.SetBounds(x, Px(106), w, Px(244));
            status = CreateText("", Theme.SmallFont, Theme.Amber);
            status.SetBounds(x, Px(354), w, Px(20));
            Controls.AddRange(new Control[] { title, intro, notes, status });
            install = new FlatButton(T("Update now"), (s, e) => Install()) { IsPrimary = true };
            later = new FlatButton(T("Not now"), (s, e) => Close());
            skip = new FlatButton(T("Skip this version"), (s, e) =>
            {
                config.SkippedVersion = release.Version.ToString();
                config.Save();
                Close();
            });
            PlaceButtons(ClientSize.Width - x, Px(386), later, install);
            skip.Location = new Point(x, Px(386));
            Controls.Add(skip);
        }

        /// <summary>Returns true if the new version is in place and the program must close.</summary>
        public static bool Ask(IWin32Window owner, ReleaseInfo release, AppConfig config)
        {
            using (var d = new UpdateDialog(release, config))
            {
                d.ShowDialog(owner);
                return Updater.RestartRequested;
            }
        }

        // async void: event handler.
        private async void Install()
        {
            isInstalling = true;
            install.Enabled = later.Enabled = skip.Enabled = false;
            status.ForeColor = Theme.Muted;
            status.Text = T("Downloading");
            var progress = new Progress<int>(p =>
            {
                if (isInstalling)
                    status.Text = T("Downloading: {0}%", p);
            });
            string error = null;
            try
            {
                string program = Application.ExecutablePath;
                await Task.Run(() => Updater.Install(release, program, ((IProgress<int>)progress).Report));
            }
            catch (Exception e) when (Updater.IsExpected(e))
            {
                error = e.Message;
            }
            finally
            {
                isInstalling = false;
            }

            if (error == null)
            {
                Close();
                return;
            }

            install.Enabled = later.Enabled = skip.Enabled = true;
            status.ForeColor = Theme.Amber;
            status.Text = T("Could not update: {0}", error);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Closing in the middle of the file swap would leave it half done.
            e.Cancel = isInstalling;
            base.OnFormClosing(e);
        }
    }
}
