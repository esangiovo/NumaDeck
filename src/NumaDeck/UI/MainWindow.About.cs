using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    // Language, updates and problem reports.
    internal partial class MainWindow
    {
        private const int UpdateTimeoutMs = 15000;
        private static readonly string[] Languages = { Localizer.Automatic, Localizer.Portuguese, Localizer.English };

        private DropDown languageCombo;
        private ToggleSwitch updatesToggle;
        private Label aboutLabel;
        private ReleaseInfo foundUpdate;

        /// <summary>Crash of the previous session, offered once when the window opens.</summary>
        public CrashReport PendingCrash;

        private void AddAboutSection(Control page, Func<string, Label> title, Func<string, Label> subtitle, int width)
        {
            languageCombo = AddCombo(width);
            languageCombo.Items.Add(T("Same as Windows"));
            languageCombo.Items.Add("Português (Brasil)");
            languageCombo.Items.Add("English");
            updatesToggle = AddToggle(T("Look for a new version when opening"), engine.Config.CheckUpdates);
            aboutLabel = subtitle("");
            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                Margin = new Padding(0, Px(4), 0, Px(10)),
                BackColor = Theme.Panel
            };
            Action<string, Action> add = (text, action) => buttons.Controls.Add(new FlatButton(text, (s, e) => action())
            {
                Margin = new Padding(0, 0, Px(8), 0)
            });
            add(T("Check now"), CheckUpdateNow);
            add(T("Help"), () => OpenPage("#readme"));
            add(T("Report a problem"), () => OpenPage("/issues/new/choose"));
            page.Controls.AddRange(new Control[] { title(AppInfo.Name + " " + AppInfo.VersionText), subtitle(T("Language")), languageCombo,
                updatesToggle, aboutLabel, buttons });
            if (!AppInfo.HasRepository)
            {
                updatesToggle.Enabled = buttons.Enabled = false;
                aboutLabel.Text = T("Build without a repository: updates and reports are off.");
            }

            languageCombo.SelectedIndexChanged += (s, e) =>
            {
                if (isBuilding || languageCombo.SelectedIndex < 0)
                    return;
                engine.WithLock(() => engine.Config.Language = Languages[languageCombo.SelectedIndex]);
                engine.Config.Save();
                aboutLabel.Text = T("The language changes the next time the program opens.");
            };
            updatesToggle.CheckedChanged += (s, e) =>
            {
                if (isBuilding)
                    return;
                engine.WithLock(() => engine.Config.CheckUpdates = updatesToggle.Checked);
                engine.Config.Save();
            };
        }

        private void OpenPage(string path)
        {
            try
            {
                Process.Start(AppInfo.ProjectUrl + path);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                aboutLabel.Text = AppInfo.ProjectUrl;
            }
        }

        /// <summary>Started in the tray: checks quietly and only shows a notice.</summary>
        private void FindUpdate()
        {
            if (!engine.Config.CheckUpdates)
                return;
            // Right after sign-in the network is often not ready yet.
            Thread.Sleep(TimeSpan.FromMinutes(1));
            ReleaseInfo release;
            try
            {
                release = Updater.Check(UpdateTimeoutMs);
            }
            catch (Exception e) when (Updater.IsExpected(e))
            {
                engine.Log.Add(LogKind.General, T("Could not check for a new version: {0}", e.Message));
                return;
            }

            if (release == null || release.Version.ToString() == engine.Config.SkippedVersion)
                return;
            BeginInvoke((Action)(() =>
            {
                foundUpdate = release;
                ShowBanner();
                icon.ShowBalloonTip(5000, AppInfo.Name, T("NumaDeck {0} is available", release.Version), ToolTipIcon.Info);
            }));
        }

        private void CheckUpdateNow()
        {
            aboutLabel.Text = T("Checking");
            RunInBackground(() =>
            {
                string result = null;
                ReleaseInfo release = null;
                try
                {
                    release = Updater.Check(UpdateTimeoutMs);
                    if (release == null)
                        result = T("You have the latest one");
                }
                catch (Exception e) when (Updater.IsExpected(e))
                {
                    result = T("Could not check for a new version: {0}", e.Message);
                }

                BeginInvoke((Action)(() =>
                {
                    aboutLabel.Text = result ?? "";
                    foundUpdate = release;
                    if (release != null)
                        AskUpdate();
                }));
            });
        }

        private void AskUpdate()
        {
            if (!UpdateDialog.Ask(this, foundUpdate, engine.Config))
                return;
            isExiting = true;
            Close();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (PendingCrash == null)
                return;
            var crash = PendingCrash;
            PendingCrash = null;
            CrashDialog.Ask(crash);
        }

        public void BringUpFromAnyThread()
        {
            try
            {
                BeginInvoke((Action)BringUp);
            }
            catch (InvalidOperationException)
            {
                // The window is closing.
            }
        }
    }
}
