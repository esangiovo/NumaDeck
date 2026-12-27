using System;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// A game found on the PC, before or after it runs.
    /// </summary>
    internal class InstalledGame
    {
        /// <summary>Not stores: a game that Windows remembers, and one recognized while it filled the screen.</summary>
        public const string FromWindows = "Windows", FromFullscreen = "Fullscreen";

        public string Name, Store;

        /// <summary>Folder of the game, or its .exe when only that is known.</summary>
        public string Location;

        public GameAnswer Answer;

        private bool IsProgram => Location.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

        /// <summary>Windows also remembers programs that are not games, so those only count after the user confirms.</summary>
        public bool CountsAsGame => Answer == GameAnswer.Yes || Answer != GameAnswer.No && Store != FromWindows;

        public string StoreName => Store == FromWindows ? T("Remembered by Windows") : Store == FromFullscreen ? T("Seen in full screen") : Store;

        public bool Contains(string path)
            => path != null && (IsProgram ? path.Equals(Location, StringComparison.OrdinalIgnoreCase) : Engine.IsInside(path, Location));

        /// <summary>Text for the lists of the settings.</summary>
        public override string ToString() => Name + "  (" + StoreName + ")";

        /// <summary>Line of settings.ini: answer|store|name|location.</summary>
        public string ToLine() => string.Join("|", Answer.ToString().ToLowerInvariant(), Store, Name.Replace('|', ' '), Location);

        /// <summary>Returns null if the line is not valid.</summary>
        public static InstalledGame Read(string line)
        {
            var part = line.Split(new[] { '|' }, 4);
            GameAnswer answer;
            if (part.Length < 4 || part[2] == "" || part[3].Length < 4 || !Enum.TryParse(part[0], true, out answer))
                return null;
            return new InstalledGame { Answer = answer, Store = part[1], Name = part[2], Location = part[3] };
        }
    }
}
