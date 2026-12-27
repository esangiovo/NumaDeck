using System;
using System.Collections.Generic;
using System.Threading;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    // Games found before they run, and the notice when one opens.
    internal partial class Engine
    {
        private const int MinutesBetweenSearches = 5;

        /// <summary>A launcher that closes and opens the game in its place is still the same start.</summary>
        private const int SecondsToForgetGame = 30;

        private bool hasSearched;
        private volatile bool isSearching;
        private readonly Dictionary<string, DateTime> openGames = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private readonly List<GameStart> startedGames = new List<GameStart>();

        /// <summary>The first time it waits for the result, because the programs already open depend on it. Later it does not hold the cycle.</summary>
        private void SearchGamesIfDue()
        {
            if (isSearching || (DateTime.Now - librariesReadAt).TotalMinutes <= MinutesBetweenSearches)
                return;
            librariesReadAt = DateTime.Now;
            if (!hasSearched)
            {
                SearchGames();
                return;
            }

            isSearching = true;
            ThreadPool.QueueUserWorkItem(x =>
            {
                try
                {
                    SearchGames();
                }
                catch (Exception e)
                {
                    Log.Add(LogKind.Error, T("Could not look for games: {0}", e.Message));
                }
                finally
                {
                    isSearching = false;
                }
            });
        }

        /// <summary>Returns the new ones. Takes a moment: it reads files of the stores.</summary>
        public List<InstalledGame> SearchGames()
        {
            bool wanted = Config.DetectLibraries;
            var folders = GameLibraries.FindAll();
            var found = wanted ? GameFinder.FindAll() : new List<InstalledGame>();
            lock (gate)
            {
                hasSearched = true;
                LibraryFolders = folders;
                int before = Config.Installed.Items.Count;
                var added = Config.Installed.Merge(found, IsAlreadyListed, GameList.Exists);
                if (added.Count > 0)
                    Log.Add(LogKind.Game, T("Games found: {0}", string.Join(", ", added.ConvertAll(x => x.Name))));
                if (added.Count > 0 || Config.Installed.Items.Count != before)
                    Config.Save();
                return added;
            }
        }

        /// <summary>The user already said something about it, by its .exe or its folder.</summary>
        private bool IsAlreadyListed(InstalledGame game)
        {
            string file = game.Location.Substring(game.Location.LastIndexOf('\\') + 1);
            return Contains(Config.Games, file) || Contains(Config.Ignored, file)
                || Config.Folders.Exists(x => GameFinder.IsSameOrInside(game.Location, x));
        }

        public static bool IsNeverGame(string name) => NeverGames.Contains(name) || IsInstaller(name);

        /// <summary>The ones the user was not told about. Empty while a game is open, which is no time to ask.</summary>
        public List<InstalledGame> TakeNewGames()
        {
            lock (gate)
            {
                var l = HasGame() ? new List<InstalledGame>() : Config.Installed.With(GameAnswer.New);
                l.ForEach(x => x.Answer = GameAnswer.Waiting);
                if (l.Count > 0)
                    Config.Save();
                return l;
            }
        }

        /// <summary>Since the last call.</summary>
        public List<GameStart> TakeStartedGames()
        {
            lock (gate)
            {
                var l = new List<GameStart>(startedGames);
                startedGames.Clear();
                return l;
            }
        }

        private void NoteStartedGames(bool wasOpenBefore)
        {
            var now = DateTime.Now;
            foreach (var p in tracked.Values)
            {
                if (p.Role != ProcessRole.Game)
                    continue;
                var game = Config.Installed.Find(p.Path);
                string key = game == null ? p.Name : game.Location;
                bool isNew = !openGames.ContainsKey(key);
                openGames[key] = now;
                if (isNew && !wasOpenBefore)
                    startedGames.Add(DescribeStart(p, game));
            }

            foreach (var key in new List<string>(openGames.Keys))
            {
                if ((now - openGames[key]).TotalSeconds > SecondsToForgetGame)
                    openGames.Remove(key);
            }
        }

        private GameStart DescribeStart(TrackedProcess p, InstalledGame game)
        {
            int target = p.IsCompiling ? 2 : TargetSocket(p);
            var card = GamesGpu;
            return new GameStart
            {
                Name = game != null ? game.Name : p.Title ?? p.Name,
                Cpu = target,
                IsPlaced = p.Placement == target,
                Card = card != null && card.Cpu == target ? card.Name : null
            };
        }

        /// <summary>Everything looked for before did not know this one, so it goes to the list of games found.</summary>
        private void RememberFullscreenGame(TrackedProcess p)
        {
            if (p.Path == null)
                AppConfig.JoinLines(Config.Games, p.Name);
            else
            {
                Config.Installed.Items.RemoveAll(x => x.Contains(p.Path));
                Config.Installed.Items.Add(new InstalledGame { Name = GameFinder.CleanName(p.Title ?? p.Name),
                    Store = InstalledGame.FromFullscreen, Location = p.Path });
            }

            Config.Save();
        }

        private bool IsDeclined(string path)
        {
            var game = Config.Installed.Find(path);
            return game != null && game.Answer == GameAnswer.No;
        }
    }
}
