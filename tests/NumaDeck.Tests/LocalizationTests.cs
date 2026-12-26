using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace NumaDeck.Tests
{
    public class LocalizationTests
    {
        // T("text") and T("text" + "more text"). Only literals can be translated.
        private static readonly Regex Call = new Regex("\\bT\\(\\s*\"((?:[^\"\\\\]|\\\\.)*)\"((?:\\s*\\+\\s*\"(?:[^\"\\\\]|\\\\.)*\")*)");

        private static string SourceFolder([CallerFilePath] string thisFile = "")
            => Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "src", "NumaDeck");

        private static HashSet<string> TextsInTheCode()
        {
            var texts = new HashSet<string>();
            foreach (var file in Directory.GetFiles(SourceFolder(), "*.cs", SearchOption.AllDirectories))
            {
                foreach (Match m in Call.Matches(File.ReadAllText(file)))
                {
                    string more = string.Concat(Regex.Matches(m.Groups[2].Value, "\"((?:[^\"\\\\]|\\\\.)*)\"").Cast<Match>()
                        .Select(x => x.Groups[1].Value));
                    texts.Add(Regex.Unescape(m.Groups[1].Value + more));
                }
            }

            return texts;
        }

        [Fact]
        public void EveryTextHasAPortugueseTranslation()
        {
            var translations = Localizer.Load(Localizer.Portuguese);
            string[] missing = TextsInTheCode().Where(x => !translations.ContainsKey(x)).ToArray();
            Assert.Empty(missing);
        }

        [Fact]
        public void NoTranslationIsLeftOver()
        {
            var texts = TextsInTheCode();
            string[] unused = Localizer.Load(Localizer.Portuguese).Keys.Where(x => !texts.Contains(x)).ToArray();
            Assert.Empty(unused);
        }

        [Fact]
        public void TranslationsUseTheSameArguments()
        {
            foreach (var x in Localizer.Load(Localizer.Portuguese))
                Assert.Equal(Arguments(x.Key), Arguments((string)x.Value));
        }

        private static string[] Arguments(string text)
            => Regex.Matches(text, @"\{\d+").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x).ToArray();

        [Theory]
        [InlineData("auto", "pt-PT", "pt-BR")]
        [InlineData("auto", "de-DE", "en")]
        [InlineData("en", "pt-BR", "en")]
        [InlineData("pt-br", "en-US", "pt-BR")]
        public void ChoosesTheLanguage(string setting, string windows, string expected)
        {
            Assert.Equal(expected, Localizer.Resolve(setting, windows));
        }

        [Fact]
        public void NotesAreNeverShown()
        {
            Assert.Equal("None", Localizer.T("None|feminine"));
            Assert.Equal("Programs (*.exe)|*.exe", Localizer.T("Programs (*.exe)|*.exe"));
        }
    }
}
