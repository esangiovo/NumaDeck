using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Finds the games, puts each process on its CPU, checks the result and logs it.
    /// </summary>
    internal partial class Engine
    {
        private static readonly HashSet<string> ProtectedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "[System Process]",
            "System",
            "Registry",
            "Memory Compression",
            "Secure System",
            "smss.exe",
            "csrss.exe",
            "wininit.exe",
            "winlogon.exe",
            "services.exe",
            "lsass.exe",
            "LsaIso.exe",
            "vmmem",
            "vmmemWSL"
        };

        // Game engines that live outside the game folders. With several processes and no window, they are compiling shaders.
        private static readonly HashSet<string> EngineNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "coroq-engine.exe"
        };
        public static readonly HashSet<string> NeverGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer.exe",
            "chrome.exe",
            "msedge.exe",
            "firefox.exe",
            "brave.exe",
            "opera.exe",
            "vivaldi.exe",
            "msedgewebview2.exe",
            "vlc.exe",
            "mpc-hc64.exe",
            "mpc-be64.exe",
            "mpv.exe",
            "wmplayer.exe",
            "Microsoft.Media.Player.exe",
            "PotPlayerMini64.exe",
            "Code.exe",
            "devenv.exe",
            "claude.exe",
            "LM Studio.exe",
            "obs64.exe",
            "AnyDesk.exe",
            "mstsc.exe",
            "TeamViewer.exe",
            "Discord.exe",
            "POWERPNT.EXE",
            "WINWORD.EXE",
            "EXCEL.EXE",
            "soffice.bin",
            "ApplicationFrameHost.exe",
            "WindowsTerminal.exe",
            "ShellExperienceHost.exe",
            "StartMenuExperienceHost.exe",
            "SearchHost.exe",
            "LockApp.exe",
            "RadeonSoftware.exe",
            "ProcessLasso.exe",
            "ProcessGovernor.exe",
            "steam.exe",
            "steamwebhelper.exe",
            "GalaxyClient.exe",
            "EpicGamesLauncher.exe",
            "Spotify.exe",
            "wallpaper32.exe",
            "wallpaper64.exe",
            "wallpaperservice32.exe",
            "webwallpaper32.exe",
            "webwallpaper64.exe",
            "ui32.exe",
            "LosslessScaling.exe",
            "Photoshop.exe",
            "Acrobat.exe",
            "Taskmgr.exe",
            "dwm.exe",
            "NVIDIA Overlay.exe"
        };
        public readonly CpuTopology Cpu;
        public readonly AppConfig Config;
        public readonly ActivityLog Log;
        public List<GpuDevice> Gpus = new List<GpuDevice>();
        public List<string> LibraryFolders = new List<string>();
        public GpuPreference GpuPreferences;
        public RuleGuard Guard;
        public PowerPlanManager Power;
        public readonly GameClockMeter GameClock = new GameClockMeter();
        private bool powerDisabled, guardDisabled;
        public bool IsActive;
        private readonly Dictionary<uint, TrackedProcess> tracked = new Dictionary<uint, TrackedProcess>();
        private readonly object gate = new object ();
        private readonly uint ownPid = (uint)Process.GetCurrentProcess().Id;
        private readonly Dictionary<string, string> titles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private bool isLimiting, isFirstPass = true;
        private uint fullscreenPid;
        private int fullscreenHits;
        private DateTime librariesReadAt = DateTime.MinValue, verifiedAt = DateTime.MinValue;
        private long[] coreCounters;
        private double[] coreLoad = new double[0], coreInterrupts = new double[0];
        private DateTime measuredAt = DateTime.MinValue;

        public Engine(CpuTopology t, AppConfig c, ActivityLog l)
        {
            Cpu = t;
            Config = c;
            Log = l;
        }

        public bool CanSplit => Cpu.SocketMasks.Count == 2 && !Cpu.HasMultipleGroups;
        public GpuDevice GamesGpu
            => Gpus.Find(g => g.Id.Equals(Config.GamesGpuId, StringComparison.OrdinalIgnoreCase)) ?? (Gpus.Count > 0 ? Gpus[0] : null);

        public GpuDevice AppsGpu
        {
            get
            {
                var j = GamesGpu;
                if (j == null || Gpus.Count < 2 || Config.AppsGpuId == "off")
                    return null;
                return Gpus.Find(g => g != j && g.Id.Equals(Config.AppsGpuId, StringComparison.OrdinalIgnoreCase))
                    ?? Gpus.Find(g => g != j);
            }
        }

        public bool HasIdenticalGpus
        {
            get
            {
                var a = AppsGpu;
                return a != null && (a.AdapterKey == null || a.AdapterKey == GamesGpu.AdapterKey);
            }
        }

        public int AutoGameSocket
        {
            get
            {
                var g = GamesGpu;
                return g != null && g.Cpu >= 0 ? g.Cpu : 1;
            }
        }

        public int GameSocket => Cpu.SocketMasks.Count < 2 ? 0 : Config.GameSocketSetting >= 0 ? Config.GameSocketSetting : AutoGameSocket;
        public int AppSocket => Cpu.SocketMasks.Count < 2 ? 0 : 1 - GameSocket;

        private static readonly string DwmReason = T("It composes the screen image, so it stays next to the card");

        // While shaders compile with no game on screen, the engine uses both CPUs. As soon as a game window shows up, all returns to the card's CPU.
        private int compileWait;
        private bool isCompiling;

        // Builds the full list only when some process opened or closed.
        private uint[] pids = new uint[4096], previousPids = new uint[0];

        private bool ProcessesChanged()
        {
            int b;
            if (!NativeMethods.K32EnumProcesses(pids, pids.Length * 4, out b))
                return true;
            int n = b / 4;
            if (n >= pids.Length)
            {
                pids = new uint[pids.Length * 2];
                return true;
            }

            var a = new uint[n];
            Array.Copy(pids, a, n);
            Array.Sort(a);
            bool same = a.Length == previousPids.Length;
            for (int i = 0; same && i < n; i++)
                same = a[i] == previousPids[i];
            previousPids = a;
            return !same;
        }

        private static List<TrackedProcess> ListProcesses()
        {
            var l = new List<TrackedProcess>();
            IntPtr s = NativeMethods.CreateToolhelp32Snapshot(2, 0);
            if (s == new IntPtr(-1))
                return l;
            var e = new NativeMethods.PROCESSENTRY32();
            e.dwSize = (uint)Marshal.SizeOf(e);
            if (NativeMethods.Process32First(s, ref e))
            {
                do
                {
                    l.Add(new TrackedProcess { Pid = e.th32ProcessID, Name = e.szExeFile });
                }
                while (NativeMethods.Process32Next(s, ref e));
            }

            NativeMethods.CloseHandle(s);
            return l;
        }

        private static string ReadPath(uint pid)
        {
            IntPtr h = NativeMethods.OpenProcess(NativeMethods.QUERY, false, pid);
            if (h == IntPtr.Zero)
                return null;
            var sb = new StringBuilder(1024);
            uint n = 1024;
            bool ok = NativeMethods.QueryFullProcessImageName(h, 0, sb, ref n);
            NativeMethods.CloseHandle(h);
            return ok ? sb.ToString() : null;
        }

        // Runs every second.
        public void RunCycle(bool detailed)
        {
            lock (gate)
            {
                if (!CanSplit)
                {
                    Observe(detailed);
                    return;
                }

                if (!IsActive)
                {
                    if (detailed)
                        ReadCoreLoads();
                    return;
                }

                if ((DateTime.Now - librariesReadAt).TotalMinutes > 5)
                {
                    LibraryFolders = GameLibraries.FindAll();
                    librariesReadAt = DateTime.Now;
                }

                var alive = new HashSet<uint>();
                var newer = new List<TrackedProcess>();
                bool changed = ProcessesChanged();
                var now = changed || isFirstPass ? ListProcesses() : null;
                if (now != null && now.Count == 0)
                    return;
                ForgetClosedProcesses(alive, newer, now);

                RegisterProcesses(alive, now);

                PlaceNewProcesses(newer);

                if (Config.DetectFullscreen)
                    CheckFullscreen();
                CheckShaderCompile();
                bool wanted = !Config.OnlyWhileGaming || HasGame();
                ChangeLimit(newer, wanted);

                if (isFirstPass)
                {
                    isFirstPass = false;
                    Verify(false);
                    LogStartup();
                }
                else if ((DateTime.Now - verifiedAt).TotalSeconds > (detailed ? 1.5 : 15))
                    Verify(true);
                if (detailed)
                    ReadCoreLoads();
                bool tj = HasGame();
                StepGuard(tj);

                StepPower(tj);
            }
        }

        private void ForgetClosedProcesses(HashSet<uint> alive, List<TrackedProcess> newer, List<TrackedProcess> now)
        {
            if (now != null)
            {
                foreach (var p in now)
                {
                    alive.Add(p.Pid);
                    TrackedProcess v;
                    if (!tracked.TryGetValue(p.Pid, out v) || v.Name != p.Name)
                        newer.Add(p);
                }
            }
        }

        private void RegisterProcesses(HashSet<uint> alive, List<TrackedProcess> now)
        {
            if (now != null)
            {
                foreach (var k in new List<uint>(tracked.Keys))
                {
                    if (!alive.Contains(k))
                    {
                        Close(tracked[k]);
                        if (Guard != null)
                            Guard.OnClosed(tracked[k], tracked[k].Rule);
                        if (tracked[k].Role == ProcessRole.Game && !(EngineNames.Contains(tracked[k].Name) && HasSibling(tracked[k])))
                            Log.Add(LogKind.Game, T("Closed: {0}", tracked[k].Name));
                        tracked.Remove(k);
                    }
                }
            }
        }

        private void PlaceNewProcesses(List<TrackedProcess> newer)
        {
            foreach (var p in newer)
            {
                if (p.Pid == 0 || p.Pid == 4 || ProtectedNames.Contains(p.Name))
                {
                    p.Role = ProcessRole.System;
                    p.Reason = T("Part of Windows. Never changed, for safety");
                    p.Title = SystemName(p.Name);
                    tracked[p.Pid] = p;
                    continue;
                }

                p.Path = ReadPath(p.Pid);
                p.Title = ReadTitle(p.Path);
                string m = p.Pid == ownPid ? null : WhyGame(p.Name, p.Path);
                p.Role = m != null ? ProcessRole.Game : ProcessRole.App;
                p.IsNearGpu = m == null && BelongsNearGpu(p.Name);
                p.Reason = m ?? (p.IsNearGpu ? DwmReason : T("Not a game"));
                p.Rule = RuleFor(p.Name);
                tracked[p.Pid] = p;
                if (m != null)
                {
                    Apply(p);
                    if (EngineNames.Contains(p.Name) && HasSibling(p))
                        ReadPlacement(p);
                    else
                        CountPlacement(p);
                }

                ApplyGpuPreference(p);
            }
        }

        /// <summary>Starts or stops limiting everything that is not a game.</summary>
        private void ChangeLimit(List<TrackedProcess> newer, bool wanted)
        {
            if (wanted != isLimiting)
            {
                isLimiting = wanted;
                foreach (var p in tracked.Values)
                {
                    if (p.Role == ProcessRole.App)
                    {
                        p.Attempts = 0;
                        Apply(p);
                    }
                }

                if (!isFirstPass || !wanted)
                    Log.Add(LogKind.General,
                        wanted ? T("Everything else moved to CPU{0}", AppSocket) : T("Everything else may use both CPUs again"));
            }
            else
            {
                foreach (var p in newer)
                {
                    if (p.Role == ProcessRole.App)
                    {
                        Apply(p);
                        if (isLimiting)
                            CountPlacement(p);
                    }
                }
            }
        }

        private void StepGuard(bool tj)
        {
            if (Guard != null && !guardDisabled)
            {
                try
                {
                    Guard.Step(tracked, this, tj);
                }
                catch (Exception e)
                {
                    guardDisabled = true;
                    Log.Add(LogKind.Error, T("Rules turned off: {0}", e));
                }
            }
        }

        private void StepPower(bool tj)
        {
            if (!powerDisabled)
            {
                try
                {
                    if (Power != null)
                        Power.Step(tj, Config.GamePowerPlan, Config.IdleMinutes > 0 && RuleGuard.IdleTime() >= Config.IdleMinutes);
                    GameClock.Step(tj, Cpu, GameSocket, Log,
                        tj && Power != null ? PowerPlanManager.GetName(PowerPlanManager.GetActive()) : null);
                }
                catch (Exception e)
                {
                    powerDisabled = true;
                    Log.Add(LogKind.Error, T("Power and speed turned off: {0}", e.Message));
                }
            }
        }

        // PC without two processors: only shows what happens and changes no process. The power plan still applies.
        private void Observe(bool detailed)
        {
            if ((DateTime.Now - librariesReadAt).TotalMinutes > 5)
            {
                LibraryFolders = GameLibraries.FindAll();
                librariesReadAt = DateTime.Now;
            }

            if (ProcessesChanged() || isFirstPass)
            {
                var alive = new HashSet<uint>();
                foreach (var p in ListProcesses())
                {
                    alive.Add(p.Pid);
                    TrackedProcess v;
                    if (tracked.TryGetValue(p.Pid, out v) && v.Name == p.Name)
                        continue;
                    if (p.Pid == 0 || p.Pid == 4 || ProtectedNames.Contains(p.Name))
                    {
                        p.Role = ProcessRole.System;
                        p.Reason = T("Part of Windows");
                        p.Title = SystemName(p.Name);
                        tracked[p.Pid] = p;
                        continue;
                    }

                    p.Path = ReadPath(p.Pid);
                    p.Title = ReadTitle(p.Path);
                    string q = p.Pid == ownPid ? null : WhyGame(p.Name, p.Path);
                    p.Role = q != null ? ProcessRole.Game : ProcessRole.App;
                    p.Reason = q ?? T("Not a game");
                    tracked[p.Pid] = p;
                    if (q != null)
                        Log.Add(LogKind.Game, T("Opened: {0} (PID {1}). {2}.", p.Name, p.Pid, q));
                }

                if (alive.Count > 0)
                {
                    isFirstPass = false;
                    foreach (var k in new List<uint>(tracked.Keys))
                    {
                        if (!alive.Contains(k))
                        {
                            if (tracked[k].Role == ProcessRole.Game)
                                Log.Add(LogKind.Game, T("Closed: {0}", tracked[k].Name));
                            tracked.Remove(k);
                        }
                    }
                }
            }

            if (detailed && (DateTime.Now - verifiedAt).TotalSeconds > 1.5)
                Verify(false);
            if (detailed)
                ReadCoreLoads();
            if (!powerDisabled)
            {
                try
                {
                    bool tj = HasGame();
                    if (Power != null)
                        Power.Step(tj, Config.GamePowerPlan, Config.IdleMinutes > 0 && RuleGuard.IdleTime() >= Config.IdleMinutes);
                    GameClock.Step(tj, Cpu, GameSocket, Log,
                        tj && Power != null ? PowerPlanManager.GetName(PowerPlanManager.GetActive()) : null);
                }
                catch (Exception e)
                {
                    powerDisabled = true;
                    Log.Add(LogKind.Error, T("Power and speed turned off: {0}", e.Message));
                }
            }
        }

        private bool HasGame()
        {
            foreach (var p in tracked.Values)
            {
                if (p.Role == ProcessRole.Game)
                    return true;
            }

            return false;
        }

        // Reads back from Windows where the process may run and how much CPU it used.
        private readonly uint[] coreTimes = new uint[256];

        // Separates what the measurement itself causes from what the PC does on its own. -1: no reading yet.
        public double MeasuringInterrupts = -1, IdleInterrupts = -1;
        private DateTime coresReadAt = DateTime.MinValue;

        public void Pause()
        {
            lock (gate)
            {
                IsActive = false;
                if (Guard != null)
                    Guard.UndoAll();
                if (Power != null)
                    Power.Restore();
                GameClock.Close(Log);
                bool before = isLimiting;
                isLimiting = false;
                foreach (var p in tracked.Values)
                {
                    if (p.Role == ProcessRole.Game && p.IsApplied)
                        Release(p.Pid);
                    else if (p.Role == ProcessRole.App && before)
                        Apply(p);
                }

                foreach (var p in tracked.Values)
                    Close(p);
                tracked.Clear();
                isFirstPass = true;
                isCompiling = false;
                compileWait = 0;
            }
        }

        public void WithLock(Action a)
        {
            lock (gate)
                a();
        }
    }
}
