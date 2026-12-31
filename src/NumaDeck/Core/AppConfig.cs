using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace NumaDeck
{
    /// <summary>
    /// The user's settings, stored in settings.ini.
    /// </summary>
    internal class AppConfig
    {
        public string FilePath;
        public List<string> Games = new List<string>();
        public List<string> Folders = new List<string>();
        public List<string> Ignored = new List<string>();
        public ProgramOrder MapOrder;
        public readonly GameList Installed = new GameList();
        public int GameSocketSetting = -1; // -1 = follow the graphics card.
        public string GamesGpuId = "", AppsGpuId = "auto"; // GamesGpuId: card id or empty. AppsGpuId: auto, off or card id.
        public string GamePowerPlan = "auto"; // auto, off or the plan id.
        public string GameCores = "all", AppCores = "all"; // all, physical or logical.
        public List<ProcessRule> Rules = new List<ProcessRule>();
        public bool AutoBalance, KeepAwake;
        public int IdleMinutes; // 0 = off.
        public bool OnlyWhileGaming = false;
        public bool DetectFullscreen = true;
        public bool KeepDwmNearGpu = true;
        public bool AutoMeasure = true, AutoReadTimings = true, WatchGameDisk = true, NotifyGameStart = true, ReadSensors = true;

        /// <summary>The user already answered whether to install the driver of the temperatures.</summary>
        public bool SensorsOffered;

        /// <summary>Also the readings that few PCs tried. Off until the user wants them.</summary>
        public bool ReadUntestedSensors;

        /// <summary>The PC stopped with the program open, and the user was not told yet that the readings were turned off.</summary>
        public bool SensorsStopped;
        public bool DetectLibraries = true;
        public string Language = Localizer.Automatic;
        public bool CheckUpdates = true;
        public string SkippedVersion = "";

        public static AppConfig Load(string filePath)
        {
            var c = new AppConfig
            {
                FilePath = filePath
            };
            if (!File.Exists(filePath))
            {
                c.Save();
                return c;
            }

            string section = "";
            foreach (var raw in File.ReadAllLines(filePath, Encoding.UTF8))
            {
                var l = raw.Trim();
                if (l.Length == 0 || l[0] == ';' || l[0] == '#')
                    continue;
                if (l[0] == '[')
                {
                    section = l.Trim('[', ']').ToLowerInvariant();
                    continue;
                }

                if (section == "games")
                    JoinLines(c.Games, l);
                else if (section == "folders")
                    JoinLines(c.Folders, l);
                else if (section == "ignore")
                    JoinLines(c.Ignored, l);
                else if (section == "found")
                {
                    var game = InstalledGame.Read(l);
                    if (game != null)
                        c.Installed.Items.Add(game);
                }
                else if (section == "rules")
                {
                    var g = ProcessRule.Read(l);
                    if (g != null && !c.Rules.Exists(x => x.Name.Equals(g.Name, StringComparison.OrdinalIgnoreCase)))
                        c.Rules.Add(g);
                }
                else if (section == "options")
                {
                    int i = l.IndexOf('=');
                    if (i < 0)
                        continue;
                    string k = l.Substring(0, i).Trim().ToLowerInvariant(), v = l.Substring(i + 1).Trim().ToLowerInvariant();
                    bool yes = v == "yes" || v == "1";
                    int n;
                    if (k == "game_cpu")
                        c.GameSocketSetting = int.TryParse(v, out n) && (n == 0 || n == 1) ? n : -1;
                    if (k == "game_gpu")
                        c.GamesGpuId = l.Substring(i + 1).Trim();
                    if (k == "app_gpu")
                        c.AppsGpuId = l.Substring(i + 1).Trim();
                    if (k == "only_while_gaming")
                        c.OnlyWhileGaming = yes;
                    if (k == "dwm_near_gpu")
                        c.KeepDwmNearGpu = yes;
                    if (k == "game_power_plan")
                        c.GamePowerPlan = v == "" ? "auto" : v;
                    if (k == "game_cores")
                        c.GameCores = v == "physical" || v == "logical" ? v : "all";
                    if (k == "app_cores")
                        c.AppCores = v == "physical" || v == "logical" ? v : "all";
                    if (k == "auto_balance")
                        c.AutoBalance = yes;
                    if (k == "keep_awake")
                        c.KeepAwake = yes;
                    if (k == "idle_saver_minutes")
                        c.IdleMinutes = int.TryParse(v, out n) && n > 0 && n < 1441 ? n : 0;
                    ProgramOrder order;
                    if (k == "map_order" && Enum.TryParse(v, true, out order))
                        c.MapOrder = order;
                    if (k == "auto_measure")
                        c.AutoMeasure = yes;
                    if (k == "auto_read_timings")
                        c.AutoReadTimings = yes;
                    if (k == "watch_game_disk")
                        c.WatchGameDisk = yes;
                    if (k == "read_sensors")
                        c.ReadSensors = yes;
                    if (k == "read_untested_sensors")
                        c.ReadUntestedSensors = yes;
                    if (k == "sensors_stopped")
                        c.SensorsStopped = yes;
                    if (k == "sensors_offered")
                        c.SensorsOffered = yes;
                    if (k == "notify_game_start")
                        c.NotifyGameStart = yes;
                    if (k == "detect_fullscreen")
                        c.DetectFullscreen = yes;
                    if (k == "language")
                        c.Language = l.Substring(i + 1).Trim();
                    if (k == "check_updates")
                        c.CheckUpdates = yes;
                    if (k == "skipped_version")
                        c.SkippedVersion = v;
                    if (k == "detect_libraries")
                        c.DetectLibraries = yes;
                }
            }

            return c;
        }

        public static void JoinLines(List<string> l, string v)
        {
            if (!l.Exists(x => x.Equals(v, StringComparison.OrdinalIgnoreCase)))
                l.Add(v);
        }

        public static void Remove(List<string> l, string v)
        {
            l.RemoveAll(x => x.Equals(v, StringComparison.OrdinalIgnoreCase));
        }

        public void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("; NumaDeck settings. Edit only while the app is closed.").AppendLine();
            sb.AppendLine("[options]");
            sb.AppendLine("language=" + Language);
            sb.AppendLine("check_updates=" + (CheckUpdates ? "yes" : "no"));
            sb.AppendLine("skipped_version=" + SkippedVersion);
            sb.AppendLine("game_gpu=" + GamesGpuId);
            sb.AppendLine("app_gpu=" + AppsGpuId);
            sb.AppendLine("game_cpu=" + (GameSocketSetting < 0 ? "auto" : GameSocketSetting.ToString()));
            sb.AppendLine("only_while_gaming=" + (OnlyWhileGaming ? "yes" : "no"));
            sb.AppendLine("dwm_near_gpu=" + (KeepDwmNearGpu ? "yes" : "no"));
            sb.AppendLine("game_power_plan=" + GamePowerPlan);
            sb.AppendLine("game_cores=" + GameCores);
            sb.AppendLine("app_cores=" + AppCores);
            sb.AppendLine("auto_balance=" + (AutoBalance ? "yes" : "no"));
            sb.AppendLine("keep_awake=" + (KeepAwake ? "yes" : "no"));
            sb.AppendLine("idle_saver_minutes=" + IdleMinutes);
            sb.AppendLine("map_order=" + MapOrder.ToString().ToLowerInvariant());
            sb.AppendLine("auto_measure=" + (AutoMeasure ? "yes" : "no"));
            sb.AppendLine("auto_read_timings=" + (AutoReadTimings ? "yes" : "no"));
            sb.AppendLine("read_sensors=" + (ReadSensors ? "yes" : "no"));
            sb.AppendLine("read_untested_sensors=" + (ReadUntestedSensors ? "yes" : "no"));
            sb.AppendLine("sensors_stopped=" + (SensorsStopped ? "yes" : "no"));
            sb.AppendLine("sensors_offered=" + (SensorsOffered ? "yes" : "no"));
            sb.AppendLine("watch_game_disk=" + (WatchGameDisk ? "yes" : "no"));
            sb.AppendLine("notify_game_start=" + (NotifyGameStart ? "yes" : "no"));
            sb.AppendLine("detect_fullscreen=" + (DetectFullscreen ? "yes" : "no"));
            sb.AppendLine("detect_libraries=" + (DetectLibraries ? "yes" : "no")).AppendLine();
            sb.AppendLine("[rules]");
            Rules.ForEach(x => sb.AppendLine(x.ToString()));
            sb.AppendLine();
            sb.AppendLine("[games]");
            Games.ForEach(x => sb.AppendLine(x));
            sb.AppendLine();
            sb.AppendLine("[folders]");
            Folders.ForEach(x => sb.AppendLine(x));
            sb.AppendLine();
            sb.AppendLine("[ignore]");
            Ignored.ForEach(x => sb.AppendLine(x));
            sb.AppendLine();
            sb.AppendLine("[found]");
            Installed.Items.ForEach(x => sb.AppendLine(x.ToLine()));
            try
            {
                File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }
        }
    }
}
