using System;
using System.Collections.Generic;
using Xunit;

namespace NumaDeck.Tests
{
    public class ImportTests
    {
        private const string Lasso = "[A]\r\nX=1\r\nDefaultAffinitiesEx=rdr2.exe,0,28-55,d:\\games\\doom.exe,0,28-55,"
            + "galaxyclient.exe,0,28-55,claude.exe,0,0-27,half.exe,0,20-40\r\nY=2\r\n";

        [Fact]
        public void ImportsOnlyTheGamesPinnedToTheGamesCpu()
        {
            var rules = ProcessLassoImport.ExtractLine(Lasso);
            Assert.Equal(5, rules.Count);
            Assert.Equal(new[] { "rdr2.exe", "doom.exe" }, ProcessLassoImport.Games(rules, TestData.Socket1).ToArray());
        }

        [Fact]
        public void TurningTheRulesOffKeepsTheRestOfTheFile()
        {
            Assert.Equal("[A]\r\nX=1\r\nDefaultAffinitiesEx=\r\nY=2\r\n", ProcessLassoImport.WithoutRules(Lasso));
        }

        [Fact]
        public void ReadsSteamLibraries()
        {
            var folders = GameLibraries.ParseVdf("\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\"path\" \"E:\\\\Games\"");
            Assert.Equal(2, folders.Count);
            Assert.Equal(@"E:\Games", folders[1]);
        }

        [Fact]
        public void ChangingTheCardKeepsAutoHdr()
        {
            Assert.Equal("AutoHDREnable=1;SpecificAdapter=1002&73EF&1EFE;GpuPreference=1073741824;",
                GpuPreference.Compose("AutoHDREnable=1;GpuPreference=2;", "1002&73EF&1EFE"));
        }
    }

    public class PowerPlanTests
    {
        private static readonly PowerPlan Balanced = new PowerPlan { Id = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"), Name = "Balanced" };
        private static readonly PowerPlan High = new PowerPlan { Id = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"), Name = "High performance" };
        private static readonly PowerPlan Custom = new PowerPlan { Id = Guid.NewGuid(), Name = "Bitsum Highest Performance" };
        private static readonly List<PowerPlan> All = new List<PowerPlan> { Balanced, High, Custom };

        [Fact]
        public void AutomaticPicksHighPerformance() => Assert.Equal(High.Id, PowerPlanManager.ChooseForGames("auto", All, Balanced.Id));

        [Fact]
        public void AutomaticKeepsAPlanThatIsAlreadyStrong() => Assert.Equal(Custom.Id, PowerPlanManager.ChooseForGames("auto", All, Custom.Id));

        [Fact]
        public void OffChangesNothing() => Assert.Equal(Guid.Empty, PowerPlanManager.ChooseForGames("off", All, Balanced.Id));

        [Fact]
        public void WithoutAStrongPlanNothingChanges()
            => Assert.Equal(Guid.Empty, PowerPlanManager.ChooseForGames("auto", new List<PowerPlan> { Balanced }, Balanced.Id));
    }
}
