using System;
using System.Collections.Generic;
using System.IO;

namespace NumaDeck
{
    /// <summary>
    /// The games found so far and what the user said about each one.
    /// </summary>
    internal class GameList
    {
        public readonly List<InstalledGame> Items = new List<InstalledGame>();

        public InstalledGame Find(string path) => path == null ? null : Items.Find(x => x.Contains(path));

        public List<InstalledGame> With(params GameAnswer[] answers) => Items.FindAll(x => Array.IndexOf(answers, x.Answer) >= 0);

        /// <summary>Adds the ones not known yet and forgets those that were uninstalled. Returns the new ones.</summary>
        /// <param name="isKnown">True for what the user already placed in one of the other lists.</param>
        /// <param name="exists">Whether the folder or file is still there.</param>
        public List<InstalledGame> Merge(List<InstalledGame> found, Predicate<InstalledGame> isKnown, Predicate<string> exists)
        {
            // A disk that is not plugged in now does not erase the answers.
            Items.RemoveAll(x => !exists(x.Location) && exists(x.Location.Substring(0, 3)));
            var added = new List<InstalledGame>();
            foreach (var game in found)
            {
                if (Items.Exists(x => GameFinder.IsSameOrInside(game.Location, x.Location)) || isKnown(game))
                    continue;
                // Now the store says which folder the game takes, so the .exe alone is no longer needed.
                var partial = Items.FindAll(x => Engine.IsInside(x.Location, game.Location));
                foreach (var x in partial)
                {
                    if (x.Answer == GameAnswer.Yes)
                        game.Answer = GameAnswer.Yes;
                    Items.Remove(x);
                }

                Items.Add(game);
                if (game.Answer == GameAnswer.New)
                    added.Add(game);
            }

            return added;
        }

        public static bool Exists(string path) => Directory.Exists(path) || File.Exists(path);
    }
}
