using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace NumaDeck
{
    /// <summary>
    /// Texts of the program. The code is written in English; other languages live in Localization/*.json,
    /// where the English text is the key.
    /// </summary>
    internal static class Localizer
    {
        public const string Automatic = "auto", English = "en", Portuguese = "pt-BR";

        private static readonly Regex Note = new Regex(@"\|[a-z]+$");
        private static Dictionary<string, object> texts = new Dictionary<string, object>();

        /// <summary>Language in use: "en" or "pt-BR".</summary>
        public static string Language { get; private set; } = English;

        /// <summary>
        /// Chooses the language. Must run before any window or list of names is created.
        /// </summary>
        public static void Use(string setting)
        {
            Language = Resolve(setting, CultureInfo.CurrentUICulture.Name);
            texts = Language == English ? new Dictionary<string, object>() : Load(Language);
        }

        internal static string Resolve(string setting, string windowsLanguage)
        {
            if (string.Equals(setting, English, StringComparison.OrdinalIgnoreCase))
                return English;
            if (string.Equals(setting, Portuguese, StringComparison.OrdinalIgnoreCase))
                return Portuguese;
            return windowsLanguage.StartsWith("pt", StringComparison.OrdinalIgnoreCase) ? Portuguese : English;
        }

        internal static Dictionary<string, object> Load(string language)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("NumaDeck.Localization." + language + ".json"))
            {
                if (stream == null)
                    return new Dictionary<string, object>();
                int position = 0;
                string json = new StreamReader(stream, Encoding.UTF8).ReadToEnd();
                return MiniJson.Parse(json, ref position) as Dictionary<string, object> ?? new Dictionary<string, object>();
            }
        }

        /// <summary>
        /// Text in the current language. A key may end with "|note" to tell apart equal English texts
        /// that are different in another language; the note is never shown.
        /// </summary>
        public static string T(string english)
        {
            object translated;
            if (texts.TryGetValue(english, out translated))
                return (string)translated;
            return Note.Replace(english, "");
        }

        /// <summary>Text in the current language, with {0}, {1}... replaced by the arguments.</summary>
        public static string T(string english, params object[] arguments) => string.Format(T(english), arguments);
    }
}
