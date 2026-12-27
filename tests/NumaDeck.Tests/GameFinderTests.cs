using System.Collections.Generic;
using System.IO;
using System.Text;
using Xunit;

namespace NumaDeck.Tests
{
    public class GameFinderTests
    {
        private static string Manifest(string id, string name, string flags)
            => "\"AppState\"\n{\n\t\"appid\"\t\t\"" + id + "\"\n\t\"name\"\t\t\"" + name + "\"\n\t\"StateFlags\"\t\t\"" + flags
                + "\"\n\t\"installdir\"\t\t\"Some Folder\"\n}";

        [Fact]
        public void ReadsSteamManifests()
        {
            var game = GameFinder.ReadSteam(Manifest("730", "Counter-Strike 2", "4"));
            Assert.Equal("Counter-Strike 2", game.Name);
            Assert.Equal("Some Folder", game.Location);
            Assert.NotNull(GameFinder.ReadSteam(Manifest("730", "Counter-Strike 2", "6"))); // Installed, with an update waiting.
            Assert.Null(GameFinder.ReadSteam(Manifest("730", "Counter-Strike 2", "1026"))); // Still downloading.
            Assert.Null(GameFinder.ReadSteam(Manifest("228980", "Steamworks Common Redistributables", "4")));
            Assert.Null(GameFinder.ReadSteam(Manifest("1493710", "Proton Experimental", "4")));
            Assert.Null(GameFinder.ReadSteam("not a manifest"));
        }

        [Fact]
        public void ReadsEpicManifests()
        {
            const string Text = "{ \"DisplayName\": \"Alan \\\"Wake\\\" 2\", \"InstallLocation\": \"D:\\\\Epic\\\\AlanWake2\", \"AppCategories\": [ \"public\", \"games\" ],"
                + " \"bIsIncompleteInstall\": false }";
            var game = GameFinder.ReadEpic(Text);
            Assert.Equal("Alan \"Wake\" 2", game.Name);
            Assert.Equal(@"D:\Epic\AlanWake2", game.Location);
            Assert.Null(GameFinder.ReadEpic(Text.Replace("\"games\"", "\"engines\"")));
            Assert.Null(GameFinder.ReadEpic(Text.Replace("false", "true")));
        }

        [Fact]
        public void ReadsRiotSettings()
        {
            Assert.Equal(@"C:\Riot Games\VALORANT", GameFinder.ReadRiot("a: 1\r\nproduct_install_full_path: \"C:/Riot Games/VALORANT/live\"\r\nb: 2"));
            Assert.Equal(@"C:\Riot Games\League of Legends", GameFinder.ReadRiot("product_install_full_path: C:/Riot Games/League of Legends"));
            Assert.Null(GameFinder.ReadRiot("a: 1"));
        }

        [Fact]
        public void ReadsTheXboxFolder()
        {
            var content = new List<byte>(Encoding.ASCII.GetBytes("RGBX")) { 1, 0, 0, 0 };
            content.AddRange(Encoding.Unicode.GetBytes("Jogos\0"));
            Assert.Equal("Jogos", GameFinder.ReadGamingRoot(content.ToArray()));
            Assert.Null(GameFinder.ReadGamingRoot(new byte[] { 1, 2, 3 }));
        }

        [Theory]
        [InlineData("{1}", "Battlefield 2042", "Electronic Arts", "EA")]
        [InlineData("Overwatch", "Overwatch", "Blizzard Entertainment", "Battle.net")]
        [InlineData("AmazonGames/Fallout 76", "Fallout 76", null, "Amazon Games")]
        [InlineData("{2}", "EA app", "Electronic Arts", null)]
        [InlineData("Battle.net", "Battle.net", "Blizzard Entertainment", null)]
        [InlineData("{3}", "7-Zip", "Igor Pavlov", null)]
        public void RecognizesTheStoreOfAnInstalledProgram(string id, string name, string publisher, string store)
        {
            Assert.Equal(store, GameFinder.StoreOf(id, name, publisher));
        }

        [Fact]
        public void NeverAcceptsAWholeDisk()
        {
            Assert.False(GameFinder.IsUsable("D:"));
            Assert.False(GameFinder.IsUsable(GameFinder.CleanPath("D:\\")));
            Assert.True(GameFinder.IsUsable(@"D:\Games\A"));
            Assert.Equal("Tom Clancy's The Division 2", GameFinder.CleanName("Tom Clancy's  The Division® 2\r\n"));
        }

        private static InstalledGame Create(string location, string store = "Steam", GameAnswer answer = GameAnswer.New)
            => new InstalledGame { Name = "Game", Store = store, Location = location, Answer = answer };

        [Fact]
        public void KeepsTheAnswersWhenItSearchesAgain()
        {
            var list = new GameList();
            var found = new List<InstalledGame> { Create(@"D:\Steam\A"), Create(@"D:\Steam\B") };
            Assert.Equal(2, list.Merge(found, x => false, x => true).Count);
            list.Items[0].Answer = GameAnswer.No;
            Assert.Empty(list.Merge(new List<InstalledGame> { Create(@"d:\steam\a"), Create(@"D:\Steam\B") }, x => false, x => true));
            Assert.Equal(GameAnswer.No, list.Find(@"D:\Steam\A\bin\a.exe").Answer);
            Assert.Null(list.Find(@"D:\Steam\AB\a.exe"));
            // B was uninstalled; then disk D: is unplugged.
            list.Merge(new List<InstalledGame>(), x => false, x => x != @"D:\Steam\B");
            Assert.Equal(1, list.Items.Count);
            list.Merge(new List<InstalledGame>(), x => false, x => false);
            Assert.Equal(1, list.Items.Count);
        }

        [Fact]
        public void TheFolderReplacesTheProgramAlone()
        {
            var list = new GameList();
            list.Items.Add(Create(@"D:\Epic\A\a.exe", InstalledGame.FromFullscreen, GameAnswer.Yes));
            Assert.Empty(list.Merge(new List<InstalledGame> { Create(@"D:\Epic\A", "Epic Games") }, x => false, x => true));
            Assert.Equal(@"D:\Epic\A", Assert.Single(list.Items).Location);
            Assert.Equal(GameAnswer.Yes, list.Items[0].Answer);
        }

        [Fact]
        public void AnswersSurviveInTheSettings()
        {
            using (var folder = new TestData.Folder())
            {
                string file = Path.Combine(folder.Path, "settings.ini");
                var config = new AppConfig { FilePath = file, NotifyGameStart = false };
                config.Installed.Items.Add(Create(@"D:\Steam\A", "Steam", GameAnswer.No));
                config.Save();
                var again = AppConfig.Load(file);
                Assert.False(again.NotifyGameStart);
                var game = Assert.Single(again.Installed.Items);
                Assert.Equal(GameAnswer.No, game.Answer);
                Assert.Equal(@"D:\Steam\A", game.Location);
                Assert.Equal("Steam", game.Store);
            }

            Assert.Null(InstalledGame.Read("yes|Steam|Name"));
            Assert.Null(InstalledGame.Read("maybe|Steam|Name|D:\\Games\\A"));
        }

        [Fact]
        public void TheAnswerDecidesWhatIsAGame()
        {
            using (var folder = new TestData.Folder())
            {
                var config = new AppConfig { FilePath = Path.Combine(folder.Path, "settings.ini") };
                var engine = new Engine(TestData.DualXeon(), config, new ActivityLog(folder.Path));
                engine.LibraryFolders.Add(@"D:\Steam\common");
                var steam = Create(@"D:\Steam\common\Tool");
                var windows = Create(@"D:\Other\app.exe", InstalledGame.FromWindows);
                config.Installed.Items.Add(steam);
                config.Installed.Items.Add(windows);
                Assert.NotNull(engine.WhyGame("tool.exe", @"D:\Steam\common\Tool\tool.exe"));
                steam.Answer = GameAnswer.No;
                Assert.Null(engine.WhyGame("tool.exe", @"D:\Steam\common\Tool\tool.exe"));
                Assert.Null(engine.WhyGame("app.exe", @"D:\Other\app.exe")); // Only Windows says so: waits for the answer.
                windows.Answer = GameAnswer.Yes;
                Assert.NotNull(engine.WhyGame("app.exe", @"D:\Other\app.exe"));
            }
        }

        [Fact]
        public void TellsWhereTheGameWent()
        {
            Localizer.Use("en");
            var start = new GameStart { Name = "Game", Cpu = 1, IsPlaced = true, Card = "Radeon RX 7900 XT" };
            Assert.Equal("Game started", start.Title);
            Assert.Equal("Running only on CPU1, next to the Radeon RX 7900 XT.", start.Text);
            start.IsPlaced = false;
            Assert.Contains("anti-cheat", start.Text);
        }

        [Fact]
        public void SearchDoesNotFailOnThisPc()
        {
            foreach (var game in GameFinder.FindAll())
            {
                Assert.False(string.IsNullOrEmpty(game.Name));
                Assert.True(GameList.Exists(game.Location));
            }
        }
    }
}
