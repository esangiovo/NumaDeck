using Xunit;

namespace NumaDeck.Tests
{
    public class EngineTests
    {
        private static Engine Create(TestData.Folder folder, out AppConfig config)
        {
            config = new AppConfig { FilePath = folder.File("settings.ini") };
            config.Games.Add("cs2.exe");
            config.Folders.Add(@"D:\Games\Ports");
            config.Ignored.Add("helper.exe");
            var engine = new Engine(TestData.DualXeon(), config, new ActivityLog(folder.File("logs")));
            engine.LibraryFolders.Add(@"E:\Steam\steamapps\common");
            return engine;
        }

        [Theory]
        [InlineData("CS2.exe", @"C:\x\cs2.exe")]
        [InlineData("doom.exe", @"d:\games\ports\doom\doom.exe")]
        [InlineData("new.exe", @"E:\Steam\steamapps\common\New\new.exe")]
        public void RecognizesGames(string name, string path)
        {
            using (var folder = new TestData.Folder())
            {
                AppConfig config;
                Assert.NotNull(Create(folder, out config).WhyGame(name, path));
            }
        }

        [Theory]
        [InlineData("a.exe", @"D:\Games\Ports2\a.exe")] // Similar folder name.
        [InlineData("helper.exe", @"D:\Games\Ports\helper.exe")] // The ignore list beats the folder.
        [InlineData("wallpaper64.exe", @"E:\Steam\steamapps\common\wallpaper_engine\wallpaper64.exe")]
        [InlineData("node.exe", @"C:\Program Files\nodejs\node.exe")]
        public void LeavesOrdinaryProgramsAlone(string name, string path)
        {
            using (var folder = new TestData.Folder())
            {
                AppConfig config;
                Assert.Null(Create(folder, out config).WhyGame(name, path));
            }
        }

        [Fact]
        public void GamesFollowTheChosenCardUnlessACpuIsSet()
        {
            using (var folder = new TestData.Folder())
            {
                AppConfig config;
                var engine = Create(folder, out config);
                engine.Gpus.Add(TestData.Card(engine.Cpu, @"PCI\A", 131));
                engine.Gpus.Add(TestData.Card(engine.Cpu, @"PCI\B", 3));
                config.GamesGpuId = @"PCI\B";
                Assert.Equal(0, engine.GameSocket);
                Assert.Equal(1, engine.AppSocket);
                config.GamesGpuId = @"PCI\A";
                Assert.Equal(1, engine.GameSocket);
                config.GameSocketSetting = 0;
                Assert.Equal(0, engine.GameSocket);
            }
        }
    }
}
