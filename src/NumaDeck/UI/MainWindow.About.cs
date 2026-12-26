using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    // About page, language, updates and problem reports.
    internal partial class MainWindow
    {
        private const int UpdateTimeoutMs = 15000, FirstWindows11Build = 22000;
        private static readonly string[] Languages = { Localizer.Automatic, Localizer.Portuguese, Localizer.English };

        private DropDown languageCombo;
        private ToggleSwitch updatesToggle;
        private Label languageNote;
        private AboutPage aboutPage;

        /// <summary>Version found while in the tray, which also gets a notice at the top.</summary>
        private ReleaseInfo foundUpdate;

        /// <summary>Newest version, if this is not it.</summary>
        private ReleaseInfo availableUpdate;

        /// <summary>Crash of the previous session, offered once when the window opens.</summary>
        public CrashReport PendingCrash;

        private void BuildAboutPage(Panel t)
        {
            aboutPage = new AboutPage(folder, DrawLogo(Px(64), Theme.Background)) { Dock = DockStyle.Fill };
            aboutPage.UpdateRequested += () =>
            {
                if (availableUpdate != null)
                    AskUpdate();
                else
                    CheckUpdateNow();
            };
            t.Controls.Add(aboutPage);
        }

        private void AddLanguageSection(Control page, Func<string, Label> title, Func<string, Label> subtitle, int width)
        {
            languageCombo = AddCombo(width);
            languageCombo.Items.Add(T("Same as Windows"));
            languageCombo.Items.Add("Português (Brasil)");
            languageCombo.Items.Add("English");
            updatesToggle = AddToggle(T("Look for a new version when opening"), engine.Config.CheckUpdates);
            updatesToggle.Enabled = AppInfo.HasRepository;
            languageNote = subtitle("");
            page.Controls.AddRange(new Control[] { title(T("Language and updates")), subtitle(T("Language")), languageCombo, languageNote,
                updatesToggle });
            languageCombo.SelectedIndexChanged += (s, e) =>
            {
                if (isBuilding || languageCombo.SelectedIndex < 0)
                    return;
                engine.WithLock(() => engine.Config.Language = Languages[languageCombo.SelectedIndex]);
                engine.Config.Save();
                languageNote.Text = T("The language changes the next time the program opens.");
            };
            updatesToggle.CheckedChanged += (s, e) =>
            {
                if (isBuilding)
                    return;
                engine.WithLock(() => engine.Config.CheckUpdates = updatesToggle.Checked);
                engine.Config.Save();
            };
        }

        /// <summary>Shows the version found, or the result of a check without one, in the menu and on the About page.</summary>
        public void SetUpdate(ReleaseInfo release, string status = null)
        {
            availableUpdate = release;
            aboutPage.ShowUpdate(status ?? (AppInfo.HasRepository ? T("Looks when the program opens, or now.")
                : T("Build without a repository: updates and reports are off.")), release);
            sideNav.SetVersion(release == null ? "v" + AppInfo.VersionText : T("Update to {0}", release.Version), release != null);
        }

        /// <summary>What describes the PC. Read when the page opens; processors and cards do not change while the program runs.</summary>
        private List<KeyValuePair<string, string>> DescribePc()
        {
            var values = new List<KeyValuePair<string, string>>();
            Action<string, string> add = (name, value) => values.Add(new KeyValuePair<string, string>(name, value));
            var cpus = new List<string>();
            for (int i = 0; i < engine.Cpu.SocketMasks.Count; i++)
                cpus.Add((engine.Cpu.SocketMasks.Count > 1 ? "CPU" + i + ": " : "") + ProcessorInfo.Read(engine.Cpu, i).Name);
            var windows = Environment.OSVersion.Version;
            add("Windows", T("Windows {0}, build {1}", windows.Build >= FirstWindows11Build ? 11 : windows.Major, windows.Build));
            add(cpus.Count > 1 ? T("Processors") : T("Processor"), string.Join("\n", cpus));
            add("NUMA", engine.Cpu.IsNumaEnabled ? T("On") : T("Off"));
            add("RAM", SizeFormat.Format(SystemMemory.Read().Total));
            if (engine.Gpus.Count > 0)
                add(engine.Gpus.Count > 1 ? T("Graphics cards") : T("Graphics card"), string.Join("\n", engine.Gpus.ConvertAll(g => g.Name)));
            add(T("Motherboard"), CpuTopology.DescribeBoard("BaseBoardManufacturer", "BaseBoardProduct"));
            add("BIOS", CpuTopology.DescribeBoard("BIOSVendor", "BIOSVersion", "BIOSReleaseDate"));
            add(T("Program folder"), folder);
            values.RemoveAll(x => string.IsNullOrWhiteSpace(x.Value));
            return values;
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
                SetUpdate(release);
                ShowBanner();
                icon.ShowBalloonTip(5000, AppInfo.Name, T("NumaDeck {0} is available", release.Version), ToolTipIcon.Info);
            }));
        }

        private void CheckUpdateNow()
        {
            aboutPage.ShowUpdate(T("Checking"), null);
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
                    SetUpdate(release, result);
                    if (release != null)
                        AskUpdate();
                }));
            });
        }

        private void AskUpdate()
        {
            if (!UpdateDialog.Ask(this, availableUpdate, engine.Config))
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
