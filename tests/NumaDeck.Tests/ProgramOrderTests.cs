using System.Collections.Generic;
using System.IO;
using Xunit;

namespace NumaDeck.Tests
{
    public class ProgramOrderTests
    {
        private static ProgramCard Create(string name, double cpu, double ram, double gpu, double cardMemory)
            => new ProgramCard { Name = name, Cpu = new[] { cpu, 0 }, Ram = ram, GpuPercent = new[] { gpu }, Memory = new[] { cardMemory } };

        [Theory]
        [InlineData("Automatic", "game browser editor idle")]
        [InlineData("Cpu", "browser game editor idle")]
        [InlineData("Ram", "editor browser game idle")]
        [InlineData("Gpu", "game idle editor browser")] // Without load, the memory of the card decides.
        public void PutsTheHeaviestFirst(string order, string expected)
        {
            var programs = new List<ProgramCard>
            {
                Create("idle", 0, 10, 0, 300), Create("editor", 1, 9000, 0, 200), Create("game", 5, 2000, 90, 8000), Create("browser", 8, 4000, 0, 100)
            };
            var chosen = (ProgramOrder)System.Enum.Parse(typeof(ProgramOrder), order);
            programs.Sort((a, b) => ProgramCard.Compare(a, b, chosen));
            Assert.Equal(expected, string.Join(" ", programs.ConvertAll(x => x.Name)));
        }

        [Fact]
        public void TheOrderIsRemembered()
        {
            using (var folder = new TestData.Folder())
            {
                string file = Path.Combine(folder.Path, "settings.ini");
                Assert.True(AppConfig.Load(file).MapOrder == ProgramOrder.Automatic);
                new AppConfig { FilePath = file, MapOrder = ProgramOrder.Ram }.Save();
                Assert.True(AppConfig.Load(file).MapOrder == ProgramOrder.Ram);
            }
        }
    }
}
