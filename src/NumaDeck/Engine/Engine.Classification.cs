using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class Engine
    {
        public static bool IsProtected(string n) => ProtectedNames.Contains(n);

        private ProcessRule RuleFor(string n) => Config.Rules.Find(r => r.Name.Equals(n, StringComparison.OrdinalIgnoreCase));

        public int TargetSocket(TrackedProcess p)
        {
            return p.IsCompiling ? 2 : p.Rule != null && p.Rule.Cpu >= 0 && p.Role != ProcessRole.System ? p.Rule.Cpu
                : p.Role == ProcessRole.Game || p.IsNearGpu ? GameSocket : AppSocket;
        } // 2: both.

        // Cores this process may use, with the physical or logical choice already applied.
        private ulong TargetCores(TrackedProcess p)
        {
            if (p.IsCompiling)
                return Cpu.AllCores;
            int a = TargetSocket(p);
            ulong m = a == 2 ? Cpu.AllCores : p.IsNearGpu ? Cpu.SocketMasks[a]
                : Cpu.FilterCores(a, a == GameSocket ? Config.GameCores : Config.AppCores);
            if (p.Rule == null || p.Rule.CpuLimit <= 0)
                return m;
            // Usage limit: fewer threads, taken from the end of the CPU.
            int k = Math.Max(1, (int)Math.Round(CountBits(a == 2 ? Cpu.AllCores : Cpu.SocketMasks[a]) * p.Rule.CpuLimit / 100.0));
            ulong r = 0;
            for (int i = 63; i >= 0 && k > 0; i--)
            {
                if ((m & (1UL << i)) != 0)
                {
                    r |= 1UL << i;
                    k--;
                }
            }

            return r;
        }

        private bool BelongsNearGpu(string name) => Config.KeepDwmNearGpu && name.Equals("dwm.exe", StringComparison.OrdinalIgnoreCase);

        public static bool IsInside(string path, string folder)
            => path != null && path.StartsWith(folder.TrimEnd(new[] { '\\' }) + "\\", StringComparison.OrdinalIgnoreCase);

        private static bool Contains(List<string> l, string v) => l.Exists(x => x.Equals(v, StringComparison.OrdinalIgnoreCase));

        public string WhyGame(string name, string path)
        {
            if (Contains(Config.Ignored, name))
                return null;
            if (Contains(Config.Games, name))
                return T("It is in your list");
            if (EngineNames.Contains(name))
                return T("It is the game engine");
            if (IsNeverGame(name))
                return null;
            var known = Config.Installed.Find(path);
            if (known != null && known.Answer == GameAnswer.No)
                return null;
            if (known != null && known.CountsAsGame)
                return T("It is {0}", known);
            foreach (var p in Config.Folders)
            {
                if (IsInside(path, p))
                    return T("It is in one of your folders");
            }

            if (Config.DetectLibraries)
            {
                foreach (var p in LibraryFolders)
                {
                    if (IsInside(path, p))
                        return T("It is in a store's folder");
                }
            }

            return null;
        }

        private static bool IsInstaller(string n)
        {
            n = n.ToLowerInvariant();
            return n.Contains("setup") || n.StartsWith("unins") || n.StartsWith("vc_redist") || n.StartsWith("vcredist");
        }

        private void CheckShaderCompile()
        {
            var engines = new List<TrackedProcess>();
            var games = new HashSet<uint>();
            foreach (var p in tracked.Values)
            {
                if (p.Role == ProcessRole.Game)
                {
                    games.Add(p.Pid);
                    if (EngineNames.Contains(p.Name))
                        engines.Add(p);
                }
            }

            bool wanted = false;
            if (engines.Count >= 3)
            {
                bool window = false;
                NativeMethods.EnumWindows((w, x) =>
                {
                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(w, out pid);
                    if (!games.Contains(pid) || !NativeMethods.IsWindowVisible(w))
                        return true;
                    var c = new StringBuilder(64);
                    NativeMethods.GetClassName(w, c, 64);
                    if (c.ToString() == "ConsoleWindowClass")
                        return true;
                    NativeMethods.RECT r;
                    if (NativeMethods.IsIconic(w) || NativeMethods.GetWindowRect(w, out r) && r.R - r.L > 300 && r.B - r.T > 200)
                    {
                        window = true;
                        return false;
                    }

                    return true;
                }, IntPtr.Zero);
                wanted = !window;
            }

            if (!wanted)
                compileWait = 0;
            else if (!isCompiling && ++compileWait < 10)
                wanted = false;
            foreach (var p in engines)
            {
                if (p.IsCompiling != wanted)
                {
                    p.IsCompiling = wanted;
                    p.Attempts = 0;
                    p.Cpu0Share = -1;
                    p.Reason = wanted ? T("Compiling shaders, uses both CPUs") : WhyGame(p.Name, p.Path);
                    Apply(p);
                    ReadPlacement(p);
                }
            }

            if (wanted == isCompiling)
                return;
            isCompiling = wanted;
            Log.Add(LogKind.Game,
                wanted ? T("Compiling shaders: {0} engine processes using both CPUs", engines.Count) : engines.Count > 0
                    ? T("Game on screen: the engine is back on CPU{0} only", GameSocket) : T("Shader compilation finished"));
        }

        private bool HasSibling(TrackedProcess p)
        {
            foreach (var q in tracked.Values)
            {
                if (q != p && q.Role == ProcessRole.Game && q.Name == p.Name)
                    return true;
            }

            return false;
        }

        private static string SystemName(string n)
        {
            switch (n.ToLowerInvariant())
            {
                case "system":
                    return T("Windows core and drivers");
                case "csrss.exe":
                    return T("Windows desktop and console");
                case "services.exe":
                    return T("Service control");
                case "lsass.exe":
                    return T("Accounts and security");
                case "memory compression":
                    return T("Memory compression");
                case "winlogon.exe":
                    return T("Windows sign-in");
                case "wininit.exe":
                    return T("Windows startup");
                case "smss.exe":
                    return T("Windows sessions");
                case "registry":
                    return T("Windows registry");
            }

            return null;
        }

        private string ReadTitle(string path)
        {
            if (path == null)
                return null;
            string t;
            if (titles.TryGetValue(path, out t))
                return t;
            try
            {
                t = FileVersionInfo.GetVersionInfo(path).FileDescription;
                if (t != null)
                    t = t.Trim();
                if (t == "")
                    t = null;
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
                t = null;
            }

            titles[path] = t;
            return t;
        }

        private void CheckFullscreen()
        {
            IntPtr w = NativeMethods.GetForegroundWindow();
            uint pid = 0;
            NativeMethods.RECT r;
            if (w != IntPtr.Zero)
                NativeMethods.GetWindowThreadProcessId(w, out pid);
            TrackedProcess p;
            if (pid == 0 || pid == ownPid || !tracked.TryGetValue(pid, out p) || p.Role != ProcessRole.App || NeverGames.Contains(p.Name)
                || Contains(Config.Ignored, p.Name) || IsDeclined(p.Path) || IsInside(p.Path, Environment.GetFolderPath(Environment.SpecialFolder.Windows))
                || !NativeMethods.GetWindowRect(w, out r))
            {
                fullscreenPid = 0;
                return;
            }

            var t = Screen.FromHandle(w).Bounds;
            bool fullscreen = r.L <= t.Left && r.T <= t.Top && r.R >= t.Right && r.B >= t.Bottom;
            var c = new StringBuilder(64);
            NativeMethods.GetClassName(w, c, 64);
            if (!fullscreen || c.ToString() == "WorkerW" || c.ToString() == "Progman")
            {
                fullscreenPid = 0;
                return;
            }

            if (fullscreenPid != pid)
            {
                fullscreenPid = pid;
                fullscreenHits = 0;
            }

            if (++fullscreenHits != 10 || !UsesGraphics((int)pid))
                return;
            RememberFullscreenGame(p);
            Log.Add(LogKind.Game, T("New full-screen game recognized: {0}. Confirm it when you finish playing.", p.Name));
            p.Role = ProcessRole.Game;
            p.Reason = T("Recognized in full screen");
            p.Attempts = 0;
            Apply(p);
            CountPlacement(p);
            ApplyGpuPreference(p);
        }

        private static bool UsesGraphics(int pid)
        {
            try
            {
                using (var p = Process.GetProcessById(pid))
                    foreach (ProcessModule m in p.Modules)
                    {
                        string n = m.ModuleName.ToLowerInvariant();
                        if (n == "d3d12.dll" || n == "d3d11.dll" || n == "d3d9.dll" || n == "vulkan-1.dll" || n == "opengl32.dll")
                            return true;
                    }
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }

            return false;
        }
    }
}
