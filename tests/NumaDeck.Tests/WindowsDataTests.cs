using System;
using System.Collections.Generic;
using Xunit;

namespace NumaDeck.Tests
{
    public class WindowsDataTests
    {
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
