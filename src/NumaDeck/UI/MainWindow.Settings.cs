using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class MainWindow
    {
        private ProcessRule SelectedRule()
            => ruleTable.SelectedIndices.Count == 0 || ruleTable.SelectedIndices[0] >= shownRules.Count
                ? null
                : shownRules[ruleTable.SelectedIndices[0]];

        private void BuildSettingsPage(Panel t)
        {
            settingsPage = new SettingsPage { Dock = DockStyle.Fill };
            t.Controls.Add(settingsPage);
            // All of them exist on any PC, so that the rest does not need to ask which ones are on the screen.
            cpuCombo = AddCombo();
            gameCoresCombo = AddCombo();
            appCoresCombo = AddCombo();
            onlyGamingToggle = AddToggle(T("Limit everything else only while a game is open"), engine.Config.OnlyWhileGaming);
            dwmToggle = AddToggle(T("Keep dwm.exe (Windows desktop) on the card's CPU"), engine.Config.KeepDwmNearGpu);

            settingsPage.Add(SettingsTab.General, T("General"), BuildGeneralSettings());
            settingsPage.Add(SettingsTab.Games, T("Games"), BuildGameSettings());
            if (engine.CanSplit)
                settingsPage.Add(SettingsTab.TwoProcessors, T("Two processors"), BuildTwoProcessorSettings());
            ListenToCombos();
            ListenToToggles();
        }

        private Control BuildGeneralSettings()
        {
            var program = new SettingsGroup(T("Program"));
            startupToggle = AddToggle(T("Start with Windows"), startupEnabled);
            program.Controls.Add(startupToggle);
            AddLanguageAndUpdates(program);

            var readings = new SettingsGroup(T("Readings"));
            sensorsToggle = AddToggle(T("Read the temperature of the processor"), SensorsAreOn);
            untestedToggle = AddToggle(T("Readings in test (may freeze some PCs)"), engine.Config.ReadUntestedSensors);
            autoMeasureToggle = AddToggle(T("Measure 1 s in every 10 while this window is in front"), engine.Config.AutoMeasure);
            timingsToggle = AddToggle(T("Read the timings with CPU-Z when the PC starts"), engine.Config.AutoReadTimings);
            readings.Controls.AddRange(new Control[] { sensorsToggle, autoMeasureToggle, timingsToggle, untestedToggle });
            readings.AddNote(T("In test: RAM through the motherboard, and video memory and hottest point of NVIDIA cards. They need the PawnIO driver."));
            return new SettingsColumns(program, readings);
        }

        private Control BuildGameSettings()
        {
            var games = new SettingsGroup(T("During games")) { AutoScroll = true };
            gamesGpuCombo = AddCombo();
            appsGpuCombo = AddCombo();
            powerCombo = AddCombo();
            games.AddChoice(T("Graphics card for games"), gamesGpuCombo);
            if (engine.Gpus.Count > 1)
                games.AddChoice(T("Graphics card for Windows and apps (applies the next time each one opens)"), appsGpuCombo);
            games.AddChoice(T("Power plan during games"), powerCombo);

            games.AddTitle(T("Recognize the games"));
            librariesToggle = AddToggle(T("Look for the games installed on this PC"), engine.Config.DetectLibraries);
            fullscreenToggle = AddToggle(T("Recognize the other games by full screen"), engine.Config.DetectFullscreen);
            games.Controls.AddRange(new Control[] { librariesToggle, fullscreenToggle });

            games.AddTitle(T("Notices"));
            gameStartToggle = AddToggle(T("With the window closed, tell when a game opens"), engine.Config.NotifyGameStart);
            diskWatchToggle = AddToggle(T("Warn when another program slows the game's disk"), engine.Config.WatchGameDisk);
            games.Controls.AddRange(new Control[] { gameStartToggle, diskWatchToggle });

            var lists = new Panel { BackColor = Theme.Panel };
            BuildGameLists(lists);
            var view = new Panel { BackColor = Theme.Background };
            view.Controls.AddRange(new Control[] { games, lists });
            view.Resize += (s, e) =>
            {
                int left = Px(SettingsGroup.FullWidth), gap = Px(16);
                games.SetBounds(0, 0, left, view.Height);
                lists.SetBounds(left + gap, 0, Math.Max(Px(200), view.Width - left - gap), view.Height);
            };
            return view;
        }

        /// <summary>How the work is split between the two processors.</summary>
        private Control BuildTwoProcessorSettings()
        {
            var games = new SettingsGroup(T("Games"));
            games.AddChoice(T("Processor for games"), cpuCombo);
            gpuInfoLabel = games.AddNote();
            if (engine.Cpu.HasSmt)
                games.AddChoice(T("Cores used by games"), gameCoresCombo);
            ramInfoLabel = games.AddNote();

            var apps = new SettingsGroup(T("Windows and apps"));
            if (engine.Cpu.HasSmt)
                apps.AddChoice(T("Cores used by Windows and apps"), appCoresCombo);
            apps.Controls.AddRange(new Control[] { onlyGamingToggle, dwmToggle });
            return new SettingsColumns(games, apps);
        }

        private void OpenSettings(SettingsTab tab)
        {
            settingsPage.Show(tab);
            GoToPage((int)Page.Settings);
        }

        private void BuildGameLists(Panel right)
        {
            Func<string, Label> title = text =>
            {
                var label = AddLabel(Theme.MediumFont, Theme.Text);
                label.Text = text;
                return label;
            };
            gameList = AddList();
            folderList = AddList();
            ignoreList = AddList();
            Label a = title(T("Games in your list")), b = title(T("Game folders")), c = title(T("Never treat as a game"));
            var b1 = new FlatButton(T("Add"), (s, e) => AddGame());
            var b2 = new FlatButton(T("Remove"), (s, e) => RemoveFrom(gameList, engine.Config.Games));
            findGamesButton = new FlatButton(T("Find games"), (s, e) => FindGamesNow());
            var b3 = new FlatButton(T("Add"), (s, e) => AddFolder());
            var b4 = new FlatButton(T("Remove"), (s, e) => RemoveFrom(folderList, engine.Config.Folders));
            var b5 = new FlatButton(T("Remove"), (s, e) => RemoveFrom(ignoreList, engine.Config.Ignored));
            right.Controls.AddRange(new Control[] { a, b, c, gameList, folderList, ignoreList, b1, b2, b3, b4, b5, findGamesButton });
            right.Resize += (s, e) =>
            {
                int p = Px(20), w = right.Width - p * 2, h = right.Height - Px(24), y = Px(14);
                int[] heights =
                {
                    (int)(h * 0.46),
                    (int)(h * 0.27),
                    (int)(h * 0.27)
                };
                Control[][] g =
                {
                    new Control[]
                    {
                        a,
                        gameList,
                        b1,
                        b2
                    },
                    new Control[]
                    {
                        b,
                        folderList,
                        b3,
                        b4
                    },
                    new Control[]
                    {
                        c,
                        ignoreList,
                        null,
                        b5
                    }
                };
                for (int i = 0; i < 3; i++)
                {
                    g[i][3].Location = new Point(p + w - g[i][3].Width, y);
                    int x = g[i][3].Left;
                    if (g[i][2] != null)
                    {
                        g[i][2].Location = new Point(x - Px(8) - g[i][2].Width, y);
                        x = g[i][2].Left;
                    }

                    if (i == 0)
                    {
                        findGamesButton.Location = new Point(x - Px(8) - findGamesButton.Width, y);
                        x = findGamesButton.Left;
                    }

                    g[i][0].SetBounds(p, y, x - p, Px(34));
                    g[i][1].SetBounds(p, y + Px(42), w, Math.Max(Px(30), heights[i] - Px(56)));
                    y += heights[i];
                }
            };
        }

        private void ListenToCombos()
        {
            gamesGpuCombo.SelectedIndexChanged += (s, e) =>
            {
                if (isBuilding || gamesGpuCombo.SelectedIndex >= engine.Gpus.Count)
                    return;
                engine.WithLock(() =>
                {
                    engine.Config.GamesGpuId = engine.Gpus[gamesGpuCombo.SelectedIndex].Id;
                    engine.Config.GameSocketSetting = -1;
                });
                OnCpuChanged();
            };
            appsGpuCombo.SelectedIndexChanged += (s, e) =>
            {
                if (isBuilding)
                    return;
                int i = appsGpuCombo.SelectedIndex;
                engine.WithLock(() => engine.Config.AppsGpuId = i == 0 ? "off" : otherGpus[i - 1].Id);
                if (i == 0)
                {
                    int n = 0;
                    engine.WithLock(() => n = engine.GpuPreferences.Undo());
                    engine.Log.Add(LogKind.General, T("Cards not split: {0} preferences undone", n));
                }

                OnCpuChanged();
            };
            cpuCombo.SelectedIndexChanged += (s, e) =>
            {
                if (isBuilding)
                    return;
                engine.WithLock(() => engine.Config.GameSocketSetting = cpuCombo.SelectedIndex - 1);
                OnCpuChanged();
            };
            gameCoresCombo.SelectedIndexChanged += (s, e) =>
            {
                if (!isBuilding && gameCoresCombo.SelectedIndex >= 0)
                    ChangeCores(true, CoreModes[gameCoresCombo.SelectedIndex]);
            };
            appCoresCombo.SelectedIndexChanged += (s, e) =>
            {
                if (!isBuilding && appCoresCombo.SelectedIndex >= 0)
                    ChangeCores(false, CoreModes[appCoresCombo.SelectedIndex]);
            };
            powerCombo.SelectedIndexChanged += (s, e) =>
            {
                if (isBuilding || powerCombo.SelectedIndex < 0)
                    return;
                int i = powerCombo.SelectedIndex;
                engine.WithLock(() => engine.Config.GamePowerPlan = i == 0 ? "auto" : i == 1 ? "off" : powerPlans[i - 2].Id.ToString());
                engine.Config.Save();
            };
        }

        private void ListenToToggles()
        {
            startupToggle.CheckedChanged += (s, e) =>
            {
                if (!isBuilding)
                    ToggleStartup(startupToggle.Checked);
            };
            onlyGamingToggle.CheckedChanged += (s, e) =>
            {
                if (isBuilding)
                    return;
                engine.WithLock(() => engine.Config.OnlyWhileGaming = onlyGamingToggle.Checked);
                engine.Config.Save();
            };
            fullscreenToggle.CheckedChanged += (s, e) =>
            {
                if (isBuilding)
                    return;
                engine.WithLock(() => engine.Config.DetectFullscreen = fullscreenToggle.Checked);
                engine.Config.Save();
            };
            librariesToggle.CheckedChanged += (s, e) =>
            {
                if (isBuilding)
                    return;
                engine.WithLock(() => engine.Config.DetectLibraries = librariesToggle.Checked);
                RefreshNow();
            };
            autoMeasureToggle.CheckedChanged += (s, e) =>
            {
                if (isBuilding)
                    return;
                engine.WithLock(() => engine.Config.AutoMeasure = autoMeasureToggle.Checked);
                engine.Config.Save();
            };
            timingsToggle.CheckedChanged += (s, e) =>
            {
                if (isBuilding)
                    return;
                engine.WithLock(() => engine.Config.AutoReadTimings = timingsToggle.Checked);
                engine.Config.Save();
            };
            diskWatchToggle.CheckedChanged += (s, e) =>
            {
                if (isBuilding)
                    return;
                engine.WithLock(() => engine.Config.WatchGameDisk = diskWatchToggle.Checked);
                engine.Config.Save();
            };
            untestedToggle.CheckedChanged += (s, e) =>
            {
                if (isBuilding)
                    return;
                engine.WithLock(() => engine.Config.ReadUntestedSensors = untestedToggle.Checked);
                engine.Config.Save();
            };
            sensorsToggle.CheckedChanged += (s, e) =>
            {
                if (!isBuilding)
                    SetSensors(sensorsToggle.Checked);
            };
            gameStartToggle.CheckedChanged += (s, e) =>
            {
                if (isBuilding)
                    return;
                engine.WithLock(() => engine.Config.NotifyGameStart = gameStartToggle.Checked);
                engine.Config.Save();
            };
            dwmToggle.CheckedChanged += (s, e) =>
            {
                if (isBuilding)
                    return;
                engine.WithLock(() => engine.Config.KeepDwmNearGpu = dwmToggle.Checked);
                RefreshNow();
            };
        }

        private static DropDown AddCombo(int width = 0) => new DropDown(width > 0 ? width : Px(SettingsGroup.ContentWidth))
        {
            Margin = new Padding(0, Px(2), 0, Px(2))
        };

        private static ToggleSwitch AddToggle(string t, bool v) => new ToggleSwitch(t, v)
        {
            Margin = new Padding(0, Px(3), 0, Px(3))
        };

        private static ListBox AddList()
        {
            var l = new ListBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Background,
                ForeColor = Theme.Text,
                IntegralHeight = false,
                Font = Theme.NormalFont,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = Px(26)
            };
            l.HandleCreated += (s, e) => Theme.UseDarkFrame(l, "DarkMode_Explorer");
            l.DrawItem += (s, e) =>
            {
                if (e.Index < 0)
                    return;
                bool selected = (e.State & DrawItemState.Selected) != 0;
                using (var b = new SolidBrush(selected ? Theme.Hover : Theme.Background))
                    e.Graphics.FillRectangle(b, e.Bounds);
                Theme.DrawText(e.Graphics, l.Items[e.Index].ToString(), Theme.NormalFont,
                    new Rectangle(e.Bounds.X + Px(8), e.Bounds.Y, e.Bounds.Width - Px(10), e.Bounds.Height), Theme.Text,
                    Theme.LeftAlign | TextFormatFlags.NoPadding);
            };
            return l;
        }

        private void ShowSettings()
        {
            bool before = isBuilding;
            isBuilding = true;
            FillLists();

            FillGpuCombos();

            if (engine.CanSplit && engine.Cpu.HasSmt)
            {
                FillCoreCombo(gameCoresCombo, engine.GameSocket, engine.Config.GameCores);
                FillCoreCombo(appCoresCombo, engine.AppSocket, engine.Config.AppCores);
            }

            FillPowerCombo();
            FillCpuCombo();

            if (engine.CanSplit)
                ramInfoLabel.Text = engine.Cpu.IsNumaEnabled
                    ? T("Memory: NUMA on. Windows tries to give the game the RAM of its own CPU.")
                    : T("Memory: NUMA is off in the BIOS. The game's RAM is spread over both CPUs.");
            startupToggle.Checked = startupEnabled;
            onlyGamingToggle.Checked = engine.Config.OnlyWhileGaming;
            fullscreenToggle.Checked = engine.Config.DetectFullscreen;
            librariesToggle.Checked = engine.Config.DetectLibraries;
            dwmToggle.Checked = engine.Config.KeepDwmNearGpu;
            autoMeasureToggle.Checked = engine.Config.AutoMeasure;
            gameStartToggle.Checked = engine.Config.NotifyGameStart;
            diskWatchToggle.Checked = engine.Config.WatchGameDisk;
            sensorsToggle.Checked = SensorsAreOn;
            untestedToggle.Checked = engine.Config.ReadUntestedSensors;
            timingsToggle.Checked = engine.Config.AutoReadTimings;
            languageCombo.SelectedIndex = Math.Max(0, Array.IndexOf(Languages, engine.Config.Language));
            updatesToggle.Checked = engine.Config.CheckUpdates;
            isBuilding = before;
        }

        private void FillLists()
        {
            foreach (var x in new[]
            {
                new
                {
                    l = gameList,
                    d = engine.Config.Games
                },
                new
                {
                    l = folderList,
                    d = engine.Config.Folders
                },
                new
                {
                    l = ignoreList,
                    d = engine.Config.Ignored
                }
            }

            )
            {
                x.l.BeginUpdate();
                x.l.Items.Clear();
                foreach (var v in x.d)
                    x.l.Items.Add(v);
                if (x.l != folderList)
                    AddFoundGames(x.l, x.l == gameList ? GameAnswer.Yes : GameAnswer.No);
                x.l.EndUpdate();
            }
        }

        private void AddFoundGames(ListBox list, GameAnswer answer)
        {
            var games = new List<InstalledGame>();
            engine.WithLock(() => games = engine.Config.Installed.With(answer));
            games.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            list.Items.AddRange(games.ToArray());
        }

        private void FillGpuCombos()
        {
            gamesGpuCombo.Items.Clear();
            foreach (var g in engine.Gpus)
                gamesGpuCombo.Items.Add(g.Name + (g.Memory > 0 ? "  (" + Math.Round(g.Memory / 1073741824.0) + " GB)" : ""));
            if (engine.Gpus.Count > 0)
                gamesGpuCombo.SelectedIndex = engine.Gpus.IndexOf(engine.GamesGpu);
            else
            {
                gamesGpuCombo.Items.Add(T("No card found"));
                gamesGpuCombo.SelectedIndex = 0;
                gamesGpuCombo.Enabled = false;
            }

            if (engine.Gpus.Count > 1)
            {
                otherGpus = engine.Gpus.FindAll(x => x != engine.GamesGpu);
                appsGpuCombo.Items.Clear();
                appsGpuCombo.Items.Add(T("Do not split"));
                foreach (var x in otherGpus)
                    appsGpuCombo.Items.Add(x.Name);
                appsGpuCombo.SelectedIndex = engine.AppsGpu == null ? 0 : otherGpus.IndexOf(engine.AppsGpu) + 1;
            }
        }

        private void FillPowerCombo()
        {
            powerPlans = PowerPlanManager.GetPlans();
            powerCombo.Items.Clear();
            powerCombo.Items.Add(T("Automatic: high performance"));
            powerCombo.Items.Add(T("Leave as is"));
            foreach (var x in powerPlans)
                powerCombo.Items.Add(T("Always {0}", x.Name));
            powerCombo.SelectedIndex = engine.Config.GamePowerPlan == "auto"
                ? 0
                : Math.Max(1, powerPlans.FindIndex(x => x.Id.ToString() == engine.Config.GamePowerPlan) + 2);
        }

        private void FillCpuCombo()
        {
            cpuCombo.Items.Clear();
            if (engine.CanSplit)
            {
                cpuCombo.Items.Add(T("Follow the graphics card (now: CPU{0})", engine.AutoGameSocket));
                for (int i = 0; i < 2; i++)
                    cpuCombo.Items.Add(T("Always CPU{0}, cores {1}", i, CpuTopology.FormatRange(engine.Cpu.SocketMasks[i])));
                cpuCombo.SelectedIndex = engine.Config.GameSocketSetting + 1;
                var g = engine.GamesGpu;
                bool difference = g != null && g.Cpu >= 0 && g.Cpu != engine.GameSocket;
                gpuInfoLabel.ForeColor = difference || g == null || g.Cpu < 0 || engine.HasIdenticalGpus ? Theme.Amber : Theme.Muted;
                gpuInfoLabel.Text = g == null || g.Cpu < 0
                    ? T("The card's CPU is unknown. Choose the processor above.")
                    : T("Card attached to CPU{0}, {1}.{2}{3}", g.Cpu, g.CpuSource,
                        difference ? T(" Games are pinned to the other CPU.") : "",
                        engine.HasIdenticalGpus ? T(" Identical cards cannot be split per program.") : "");
            }
        }

        private void FillCoreCombo(DropDown c, int cpu, string mode)
        {
            c.Items.Clear();
            string[] n =
            {
                T("All"),
                T("Physical only"),
                T("Logical only")
            };
            for (int i = 0; i < 3; i++)
            {
                ulong k = engine.Cpu.FilterCores(cpu, CoreModes[i]);
                c.Items.Add(n[i] + ": " + Engine.CountBits(k) + " (" + CpuTopology.FormatRange(k) + ")");
            }

            c.SelectedIndex = Math.Max(0, Array.IndexOf(CoreModes, mode));
        }

        private void ChangeCores(bool games, string mode)
        {
            engine.WithLock(() =>
            {
                if (games)
                    engine.Config.GameCores = mode;
                else
                    engine.Config.AppCores = mode;
            });
            int c = games ? engine.GameSocket : engine.AppSocket;
            engine.Log.Add(LogKind.General,
                T("{0} now use cores {1} of CPU{2}{3}", games ? T("Games") : T("Windows and apps"),
                    CpuTopology.FormatRange(engine.Cpu.FilterCores(c, mode)), c, CpuTopology.ModeSuffix(mode)));
            RefreshNow();
        }

        private void OnCpuChanged()
        {
            engine.Log.Add(LogKind.General, T("Games now go to CPU{0}, everything else to CPU{1}", engine.GameSocket, engine.AppSocket));
            RefreshNow();
        }

        private void ToggleStartup(bool enabled)
        {
            bool ok = StartupTask.SetEnabled(enabled);
            if (ok)
                startupEnabled = enabled;
            engine.Log.Add(ok ? LogKind.General : LogKind.Error,
                ok ? (enabled ? T("Will start with Windows") : T("No longer starts with Windows"))
                    : T("Could not change the start with Windows"));
            if (!ok)
                MessageBox.Show(this, T("Windows did not accept the change. See the Log tab."), Text);
            ShowSettings();
            ShowBanner();
        }

        private void AddGame()
        {
            using (var d = new OpenFileDialog
            {
                Filter = T("Programs (*.exe)|*.exe"),
                Title = T("Choose the game's .exe")
            }

            )
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    string n = Path.GetFileName(d.FileName);
                    engine.WithLock(() =>
                    {
                        AppConfig.Remove(engine.Config.Ignored, n);
                        AppConfig.JoinLines(engine.Config.Games, n);
                    });
                    RefreshNow();
                }
        }

        private void AddFolder()
        {
            using (var d = new FolderBrowserDialog
            {
                Description = T("Everything opened from this folder will be treated as a game")
            }

            )
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    string p = d.SelectedPath.TrimEnd('\\'), windowsPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                    if (p.Length < 3 || Engine.IsInside(p + "\\", windowsPath) || Engine.IsInside(windowsPath, p))
                    {
                        MessageBox.Show(this, T("Choose the games folder, not a whole disk or the Windows folder."), Text);
                        return;
                    }

                    engine.WithLock(() => AppConfig.JoinLines(engine.Config.Folders, p));
                    RefreshNow();
                }
        }

        private void RemoveFrom(ListBox l, List<string> d)
        {
            var s = l.SelectedItem as string;
            var game = l.SelectedItem as InstalledGame;
            if (s == null && game == null)
                return;
            engine.WithLock(() =>
            {
                if (game != null) // Forgetting it would make it be found again, so it goes to the other list.
                    game.Answer = l == gameList ? GameAnswer.No : GameAnswer.Yes;
                else
                    AppConfig.Remove(d, s);
            });
            RefreshNow();
        }
    }
}
