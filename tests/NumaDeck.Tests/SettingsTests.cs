using System.IO;
using Xunit;

namespace NumaDeck.Tests
{
    public class SettingsTests
    {
        [Fact]
        public void SurviveSavingAndLoading()
        {
            using (var folder = new TestData.Folder())
            {
                var saved = new AppConfig
                {
                    FilePath = folder.File("settings.ini"),
                    OnlyWhileGaming = true,
                    AutoBalance = true,
                    CheckUpdates = false,
                    IdleMinutes = 15,
                    GamesGpuId = @"PCI\A",
                    GameSocketSetting = 0,
                    Language = "pt-BR",
                    SkippedVersion = "5.1.0"
                };
                saved.Games.Add("cs2.exe");
                saved.Ignored.Add("helper.exe");
                saved.Rules.Add(ProcessRule.Read("a.exe|priority=1"));
                saved.Save();

                var loaded = AppConfig.Load(saved.FilePath);
                Assert.True(loaded.OnlyWhileGaming);
                Assert.True(loaded.AutoBalance);
                Assert.False(loaded.CheckUpdates);
                Assert.Equal(15, loaded.IdleMinutes);
                Assert.Equal(@"PCI\A", loaded.GamesGpuId);
                Assert.Equal(0, loaded.GameSocketSetting);
                Assert.Equal("pt-BR", loaded.Language);
                Assert.Equal("5.1.0", loaded.SkippedVersion);
                Assert.Equal(new[] { "cs2.exe" }, loaded.Games.ToArray());
                Assert.Equal(new[] { "helper.exe" }, loaded.Ignored.ToArray());
                Assert.Single(loaded.Rules);
            }
        }

        [Fact]
        public void MissingFileGivesDefaultsAndCreatesIt()
        {
            using (var folder = new TestData.Folder())
            {
                var config = AppConfig.Load(folder.File("settings.ini"));
                Assert.Equal("auto", config.Language);
                Assert.True(config.CheckUpdates);
                Assert.True(File.Exists(config.FilePath));
            }
        }
    }
}
