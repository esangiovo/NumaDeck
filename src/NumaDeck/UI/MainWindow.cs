using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Main window: navigation, pages and refresh cycle.
    /// </summary>
    internal partial class MainWindow : Form
    {
        private readonly Engine engine;
        private readonly string folder;
        private readonly NotifyIcon icon = new NotifyIcon();
        private readonly Label titleLabel = AddLabel(Theme.LargeFont, Theme.Text), subtitleLabel = AddLabel(Theme.NormalFont, Theme.Muted),
            bannerText = AddLabel(Theme.NormalFont, Theme.Text), measureTip = AddLabel(Theme.SmallFont, Theme.Muted);
        private FlatButton pauseButton, measureButton, bannerAction, bannerDismiss;
        private Panel header, banner, pageHost;
        private readonly List<Panel> pages = new List<Panel>();
        private readonly HardwareMap map = new HardwareMap();
        private readonly StatusBand statusBand = new StatusBand();

        /// <summary>Read once: it only changes with a restart.</summary>
        private volatile WindowsState windowsState;

        /// <summary>Number of the disk and drive on it. Replaced as a whole by the background reading.</summary>
        private volatile List<KeyValuePair<int, StorageDrive>> driveSpace = new List<KeyValuePair<int, StorageDrive>>();
        private DateTime driveSpaceReadAt = DateTime.MinValue;

        private readonly HardwareMonitor hardware;
        private readonly string cpuName = HardwareMonitor.CpuName();
        private readonly MachineInfo machine;
        private SideNav sideNav;
        private DarkTable table, logTable;
        private TextBox searchBox;
        private readonly List<FlatButton> filterButtons = new List<FlatButton>();
        private int roleFilter;
        private ToggleSwitch showMovedBox;
        private List<TrackedProcess> lines = new List<TrackedProcess>();
        private List<LogEntry> eventList = new List<LogEntry>();
        private int logVersion = -1;
        private int sortColumn;
        private bool sortDescending;
        private SettingsPage settingsPage;
        private DropDown gamesGpuCombo, appsGpuCombo, cpuCombo, powerCombo, gameCoresCombo, appCoresCombo;
        private List<PowerPlan> powerPlans = new List<PowerPlan>();
        private Label gpuInfoLabel, ramInfoLabel;
        private ToggleSwitch startupToggle, onlyGamingToggle, fullscreenToggle, librariesToggle, dwmToggle, autoMeasureToggle,
            timingsToggle, diskWatchToggle, gameStartToggle, sensorsToggle, untestedToggle;
        private ListBox gameList, folderList, ignoreList;
        private FlatButton findGamesButton;
        private List<GpuDevice> otherGpus = new List<GpuDevice>();
        private System.Threading.Timer timer;
        private int isBusy, tickCount;
        private bool isExiting, isBuilding = true, bannerDismissed, startupEnabled;
        private volatile bool isMeasuring, measuring;
        private bool startHidden;
        private EngineSummary last = new EngineSummary();
        private DateTime reportSavedAt = DateTime.MinValue;
        private volatile bool isShown;

        private static Label AddLabel(Font f, Color c) => new Label
        {
            Font = f,
            ForeColor = c,
            AutoSize = false,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };

        private static int Px(int v) => Theme.Px(v);

        public MainWindow(Engine engine, string appFolder, bool trayOnly)
        {
            this.engine = engine;
            hardware = new HardwareMonitor(this.engine.Cpu);
            folder = appFolder;
            machine = new MachineInfo(folder, this.engine.Cpu.SocketMasks.Count);
            hardware.CpuZ = cpuZSensors = new CpuZSensors(folder);
            machine.ReportRead += cpuZSensors.Take;
            diskWatch = new DiskWatch(engine.Log);
            startHidden = trayOnly;
            Text = "NumaDeck";
            Font = Theme.NormalFont;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            AutoScaleMode = AutoScaleMode.None;
            var a = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(Px(1360), a.Width - Px(40)), Math.Min(Px(860), a.Height - Px(60)));
            MinimumSize = new Size(Px(980), Px(680));
            StartPosition = FormStartPosition.CenterScreen;
            Icon = DrawAppIcon();
            startupEnabled = StartupTask.IsEnabled();
            if (startupEnabled)
                StartupTask.SetEnabled(true);
            var names = BuildPages();
            BuildBanner();
            BuildHeader();
            BuildNavigation(names);
            SetUpdate(null);
            Controls.Add(pageHost);
            Controls.Add(banner);
            Controls.Add(header);
            Controls.Add(sideNav);
            LayoutHeader();
            BuildTrayIcon();
            if (!this.engine.CanSplit)
            {
                pauseButton.Visible = false;
                this.engine.Log.Add(LogKind.Notice,
                    T("Physical processors: {0}. Splitting by CPU needs two. Here the program only observes and changes no process.",
                        this.engine.Cpu.SocketMasks.Count));
            }
            else
                this.engine.IsActive = true;
            ShowSettings();
            isBuilding = false;
            ShowBanner();
        }

        /// <summary>Returns the names of the pages.</summary>
        private string[] BuildPages()
        {
            pageHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Background,
                Padding = new Padding(Px(20), Px(6), Px(20), Px(20))
            };
            // In the order of the Page enumeration.
            string[] names = { T("Map"), T("Processes"), T("Memory"), T("Disk"), T("Rules"), T("Log"), T("Settings"), T("About") };
            Action<Panel>[] build = { BuildMapPage, BuildProcessesPage, BuildMemoryPage, BuildStoragePage, BuildRulesPage, BuildLogPage,
                BuildSettingsPage, BuildAboutPage };
            for (int i = 0; i < build.Length; i++)
            {
                var t = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = Theme.Background,
                    Visible = i == 0
                };
                build[i](t);
                pages.Add(t);
                pageHost.Controls.Add(t);
            }

            pageHost.Controls.Add(drawer);
            drawer.BringToFront();
            pageHost.Resize += (s, e) => LayoutDrawer();
            drawer.CloseRequested += () =>
            {
                viewStack.Clear();
                UpdateDrawer(true);
            };
            drawer.BackRequested += () =>
            {
                if (viewStack.Count > 1)
                    viewStack.RemoveAt(viewStack.Count - 1);
                UpdateDrawer(true);
            };

            return names;
        }

        private void BuildBanner()
        {
            banner = new Panel
            {
                Dock = DockStyle.Top,
                Height = Px(58),
                BackColor = Theme.Background,
                Visible = false
            };
            bannerAction = new FlatButton("", (s, e) => RunBannerAction())
            {
                IsPrimary = true
            };
            bannerDismiss = new FlatButton(T("Not now"), (s, e) =>
            {
                if (bannerKind == BannerKind.Temperatures)
                    RememberSensorsOffer();
                if (bannerKind == BannerKind.SensorsStopped)
                    ForgetSensorsStop();
                bannerDismissed = true;
                banner.Visible = false;
            });
            bannerText.BackColor = bannerAction.BackColor = Theme.Panel;
            banner.Controls.AddRange(new Control[] { bannerText, bannerAction, bannerDismiss });
            banner.Paint += (s, e) =>
            {
                e.Graphics.Clear(Theme.Background);
                Theme.FillRounded(e.Graphics, new Rectangle(Px(20), Px(2), banner.Width - Px(40), Px(48)), Px(8), Theme.Panel);
            };
            banner.Resize += (s, e) =>
            {
                LayoutBanner();
                banner.Invalidate();
            };
        }

        private void BuildHeader()
        {
            header = new Panel
            {
                Dock = DockStyle.Top,
                Height = Px(86),
                BackColor = Theme.Background
            };
            pauseButton = new FlatButton(T("Pause"), (s, e) => TogglePause());
            measureButton = new FlatButton(T("Measure where each one runs"), (s, e) => MeasureNow());
            header.Controls.AddRange(new Control[] { titleLabel, subtitleLabel, pauseButton, measureButton, measureTip });
        }

        private void BuildNavigation(string[] names)
        {
            sideNav = new SideNav(names)
            {
                Dock = DockStyle.Left,
                Width = Px(96),
                Logo = Icon.ToBitmap()
            };
            sideNav.PageSelected += GoToPage;
            sideNav.VersionClicked += () => GoToPage((int)Page.About);
            header.Resize += (s, e) => LayoutHeader();
        }

        private void BuildTrayIcon()
        {
            var menu = DarkMenu.Create();
            menu.Items.Add(T("Open"), null, (s, e) => BringUp());
            menu.Items.Add(T("Pause or resume"), null, (s, e) => TogglePause());
            menu.Items.Add(T("Exit and undo everything"), null, (s, e) =>
            {
                isExiting = true;
                Close();
            });
            icon.ContextMenuStrip = menu;
            icon.Text = "NumaDeck";
            icon.Icon = Icon;
            icon.Visible = true;
            icon.DoubleClick += (s, e) => BringUp();
            icon.BalloonTipClicked += (s, e) =>
            {
                if (noticeAction != null)
                    noticeAction();
            };
        }

        private void LayoutHeader()
        {
            int w = header.Width, x = Px(20);
            pauseButton.Location = new Point(w - Px(20) - pauseButton.Width, Px(12));
            measureButton.Location = new Point((engine.CanSplit ? pauseButton.Left - Px(10) : w - Px(20)) - measureButton.Width, Px(12));
            titleLabel.SetBounds(x, Px(12), measureButton.Left - x - Px(16), Px(34));
            subtitleLabel.SetBounds(x, Px(50), w - x * 2, Px(24));
            measureTip.SetBounds(w / 2, Px(50), w / 2 - Px(20), Px(24));
            measureTip.TextAlign = ContentAlignment.MiddleRight;
            subtitleLabel.Width = measureTip.Text == "" ? w - x * 2 : w / 2 - x;
        }

        private void GoToPage(int index)
        {
            for (int i = 0; i < pages.Count; i++)
                pages[i].Visible = i == index;
            sideNav.Current = index;
            var page = (Page)index;
            isMemoryOpen = page == Page.Memory;
            if (page != Page.Map && page != Page.Processes)
            {
                viewStack.Clear();
                UpdateDrawer(true);
            }

            if (page == Page.Memory)
                OnBackground(() =>
                {
                });
            else if (page == Page.Storage)
                storagePage.Open();
            else if (page == Page.Settings)
                ShowSettings();
            else if (page == Page.About)
                ReadPc();
            else if (page == Page.Log)
                logVersion = -1;
            RefreshView();
        }

        private Page CurrentPage => (Page)Math.Max(0, pages.FindIndex(t => t.Visible));

        private BannerKind bannerKind;

        /// <summary>One subject at a time, the most important first.</summary>
        private void ShowBanner()
        {
            int games = GamesToConfirm().Count;
            bannerKind = bannerDismissed ? BannerKind.None
                : engine.Config.SensorsStopped ? BannerKind.SensorsStopped
                : foundUpdate != null ? BannerKind.Update
                : games > 0 ? BannerKind.Games
                : OffersSensors ? BannerKind.Temperatures
                : engine.CanSplit && !startupEnabled ? BannerKind.StartWithWindows : BannerKind.None;
            banner.Visible = bannerKind != BannerKind.None;
            if (bannerKind == BannerKind.None)
                return;
            bannerText.Text = bannerKind == BannerKind.Update ? T("NumaDeck {0} is available", foundUpdate.Version)
                : bannerKind == BannerKind.SensorsStopped ? T("The PC stopped while NumaDeck was open. The temperatures by driver were turned off, to be safe.")
                : bannerKind == BannerKind.Temperatures ? T("The map can show the temperature of the processor. It needs PawnIO, a free driver.")
                : bannerKind == BannerKind.StartWithWindows ? T("After the PC restarts, none of this comes back by itself.")
                : games == 1 ? T("1 game found is waiting for you to confirm.") : T("{0} games found are waiting for you to confirm.", games);
            bannerAction.Text = bannerKind == BannerKind.Update ? T("See and update")
                : bannerKind == BannerKind.Games ? T("See the games")
                : bannerKind == BannerKind.SensorsStopped ? T("See the settings")
                : bannerKind == BannerKind.Temperatures ? T("Install and turn on") : T("Start with Windows");
            bannerAction.Measure();
            LayoutBanner();
        }

        private void LayoutBanner()
        {
            int w = banner.Width;
            bannerDismiss.Location = new Point(w - Px(28) - bannerDismiss.Width, Px(9));
            bannerAction.Location = new Point(bannerDismiss.Left - Px(8) - bannerAction.Width, Px(9));
            bannerText.SetBounds(Px(36), Px(4), Math.Max(10, bannerAction.Left - Px(48)), Px(44));
        }

        private void RunBannerAction()
        {
            if (bannerKind == BannerKind.Update)
                AskUpdate();
            else if (bannerKind == BannerKind.Games)
                AskGames();
            else if (bannerKind == BannerKind.SensorsStopped)
            {
                ForgetSensorsStop();
                OpenSettings(SettingsTab.General);
                ShowBanner();
            }
            else if (bannerKind == BannerKind.Temperatures)
            {
                RememberSensorsOffer();
                InstallDriver();
                ShowBanner();
            }
            else
                ToggleStartup(true);
        }

        private void RefreshNow()
        {
            engine.Config.Save();
            ShowSettings();
            OnBackground(() =>
            {
                if (engine.IsActive)
                    engine.Reapply();
            });
        }

        private void OnBackground(Action a)
        {
            ThreadPool.QueueUserWorkItem(x =>
            {
                try
                {
                    a();
                }
                catch (Exception e)
                {
                    engine.Log.Add(LogKind.Error, e.Message);
                }

                Tick(true);
            });
        }

        private readonly Drawer drawer = new Drawer();
        private readonly List<DrawerView> viewStack = new List<DrawerView>();
        private DrawerView CurrentView => viewStack.Count == 0 ? null : viewStack[viewStack.Count - 1];

        private DrawerView drawnView;
        private volatile uint focusPid;
        private ProcessDetails processDetails;
        private bool loadingDetails;
        private DetailsList drawerItems = new DetailsList();
        private readonly List<double>[] coreHistory = new List<double>[64];

        private static string FormatPercent(double v) => v > 0 && v < 10 ? v.ToString("0.0") + "%" : v.ToString("0") + "%";

        private static string FormatMegabytes(double v)
            => v >= 1024 ? (v / 1024).ToString("0.0") + " GB" : v >= 10 ? v.ToString("0") + " MB" : v.ToString("0.0") + " MB";

        private static string JoinNames(int[] l)
            => l.Length == 1 ? l[0].ToString()
                : T("{0} and {1}", string.Join(", ", Array.ConvertAll(l, x => x.ToString()), 0, l.Length - 1), l[l.Length - 1]);

        private readonly ClockMeter cpuClock = new ClockMeter();
        /// <summary>How long the last update of the screen held the window.</summary>
        private double refreshMs;

        private volatile int openCpu = -1;
        private readonly Dictionary<int, ProcessorInfo> processorInfos = new Dictionary<int, ProcessorInfo>();
        private DriverDetails driverDetails;
        private bool loadingDriver;
        private DarkTable ruleTable;
        private ToggleSwitch balanceToggle, awakeToggle;
        private DropDown idleCombo;
        private Label emptyLabel;
        private List<ProcessRule> shownRules = new List<ProcessRule>();
        private Dictionary<string, int> openPrograms = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static readonly int[] IdleChoices =
        {
            0,
            5,
            10,
            15,
            30,
            60
        };
        private static readonly string[] CoreModes =
        {
            "all",
            "physical",
            "logical"
        };

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int v = 1;
                NativeMethods.DwmSetWindowAttribute(Handle, 20, ref v, 4);
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }

            if (timer != null)
                return;
            timer = new System.Threading.Timer(x => Tick(false), null, 100, 1000);
            if (startHidden)
                RunInBackground(FindUpdate);
        }

        private void Tick(bool force)
        {
            if (Interlocked.Exchange(ref isBusy, 1) == 1)
                return;
            try
            {
                bool detailed = force || isShown && tickCount++ % 3 == 0;
                engine.RunCycle(detailed);
                CheckGames();
                if (detailed && !IsDisposed && IsHandleCreated)
                {
                    hardware.ReadsSensors = engine.Config.ReadSensors;
                    hardware.ReadsUntestedSensors = engine.Config.ReadUntestedSensors;
                    hardware.Step(engine.Gpus, machine.Storage, machine.MemoryKind);
                    machine.Step(engine.Gpus);
                    try
                    {
                        cpuClock.Step(engine.Cpu, openCpu);
                    }
                    catch (Exception ignored)
                    {
                        Suppressed.Note(ignored);
                    }

                    ReadModuleTemperatures();
                    ReadDriveSpace();
                    if (windowsState == null)
                        windowsState = WindowsState.Read();
                    var r = engine.Summarize();
                    if (engine.Config.AutoReadTimings && !r.Processes.Exists(q => q.Role == ProcessRole.Game) && machine.ShouldRead())
                        RunInBackground(ReadTimings);
                    ReadMemory(r);
                    WatchGameDisk(r);
                    BeginInvoke((Action)(() =>
                    {
                        last = r;
                        RememberHistory(r);
                        var clock = System.Diagnostics.Stopwatch.StartNew();
                        RefreshView();
                        if (drawer.Visible)
                            UpdateDrawer(false);
                        refreshMs = clock.Elapsed.TotalMilliseconds;
                        AutoMeasure();
                    }));
                }

                if ((DateTime.Now - reportSavedAt).TotalSeconds > 60 && (engine.IsActive || !engine.CanSplit))
                    SaveReport();
            }
            catch (Exception ex)
            {
                engine.Log.Add(LogKind.Error, ex.Message);
            }
            finally
            {
                isBusy = 0;
            }
        }

        private void RefreshView()
        {
            var r = last;
            TrackedProcess game = null;
            bool compiles = r.Processes.Exists(q => q.IsCompiling);
            foreach (var p in r.Processes)
            {
                if (p.Role == ProcessRole.Game && p.Placement == engine.GameSocket && (game == null || p.CpuPercent > game.CpuPercent))
                    game = p;
            }

            if (!engine.CanSplit)
            {
                titleLabel.Text = game != null || r.Games > 0 ? T("Game open") : T("Observing this PC");
                titleLabel.ForeColor = r.Games > 0 ? Theme.GameColor : Theme.Text;
                int nc = engine.Cpu.SocketMasks.Count;
                subtitleLabel.Text = T("{0}. Splitting games and apps needs two. Nothing is changed here.{1}",
                    engine.Cpu.HasMultipleGroups
                        ? T("This PC has more than 64 logical processors")
                        : nc == 1
                        ? T("This PC has one processor")
                        : T("This PC has {0} processors", nc),
                    r.MeasuredAt > DateTime.MinValue ? T("  Measured at {0}.", r.MeasuredAt.ToString("HH:mm:ss")) : "");
            }
            else if (!engine.IsActive)
            {
                titleLabel.Text = T("Paused");
                titleLabel.ForeColor = Theme.Amber;
                subtitleLabel.Text = T("Every program may use both CPUs.");
            }
            else
            {
                titleLabel.Text = r.Misplaced > 0
                    ? (r.Misplaced == 1 ? T("1 misplaced process") : T("{0} misplaced processes", r.Misplaced)) : game != null
                    ? T("{0} only on CPU{1}", game.Title ?? game.Name, engine.GameSocket) : compiles ? T("Compiling shaders on both CPUs")
                    : T("Everything in place, waiting for a game");
                titleLabel.ForeColor = r.Misplaced > 0 ? Theme.Amber : game != null || compiles ? Theme.GameColor : Theme.Text;
                subtitleLabel.Text = !r.IsLimiting
                    ? T("Everything else is limited only when a game opens.")
                    : T("{0} processes confirmed on the right CPU.{1}{2}  Last check at {3}.", r.Confirmed,
                        r.Protected > 0 ? T("  {0} protected by Windows stay free.", r.Protected) : "",
                        r.MeasuredAt > DateTime.MinValue ? T("  Measured at {0}.", r.MeasuredAt.ToString("HH:mm:ss")) : "",
                        r.VerifiedAt.ToString("HH:mm:ss"));
            }

            var page = CurrentPage;
            if (page == Page.Map)
                UpdateMap(r);
            else if (page == Page.Processes)
                UpdateTable();
            else if (page == Page.Rules)
                UpdateRules();
            else if (page == Page.Log)
                UpdateLog();
            string tip = titleLabel.Text;
            icon.Text = tip.Length > 60 ? tip.Substring(0, 60) : tip;
        }

        // Measures 1 second in every 10, only while the window is in front, so it costs nothing during a game.
        private DateTime lastAutoMeasure = DateTime.MinValue;
        private bool autoFailed;

        private void TogglePause()
        {
            if (!engine.CanSplit)
                return;
            bool enabled = !engine.IsActive;
            pauseButton.Text = enabled ? T("Pause") : T("Resume");
            pauseButton.Measure();
            LayoutHeader();
            OnBackground(() =>
            {
                if (enabled)
                {
                    engine.IsActive = true;
                    engine.Log.Add(LogKind.General, T("Resumed"));
                }
                else
                {
                    engine.Pause();
                    engine.Log.Add(LogKind.General, T("Paused: everything may use both CPUs again"));
                }
            });
        }

        public void BringUp()
        {
            startHidden = false;
            Show();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!isExiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                Notify(AppInfo.Name, T("Still running here, next to the clock."), ToolTipIcon.Info, BringUp);
                return;
            }

            icon.Visible = false;
            if (timer != null)
                timer.Dispose();
            if (engine.Power != null)
                engine.WithLock(() => engine.Power.Restore());
            if (isExiting)
            {
                engine.Pause();
                if (engine.GpuPreferences != null)
                    engine.GpuPreferences.Undo();
            }

            processRam.Dispose();
            appMemory.Dispose();
            engine.Log.Add(LogKind.General, T("NumaDeck closed"));
            base.OnFormClosing(e);
        }

        internal static Icon DrawAppIcon()
        {
            using (var b = DrawLogo(32, Theme.Panel))
                return Icon.FromHandle(b.GetHicon());
        }

        /// <summary>The logo in any size: one bar for each processor.</summary>
        internal static Bitmap DrawLogo(int size, Color background)
        {
            var b = new Bitmap(size, size);
            Func<int, int> scale = v => v * size / 32;
            using (var g = Graphics.FromImage(b))
            {
                Theme.FillRounded(g, new Rectangle(0, 0, size, size), scale(6), background);
                Theme.FillRounded(g, new Rectangle(scale(5), scale(7), scale(10), scale(18)), scale(2), Theme.AppColor);
                Theme.FillRounded(g, new Rectangle(scale(18), scale(7), scale(10), scale(18)), scale(2), Theme.GameColor);
            }

            return b;
        }
    }
}
