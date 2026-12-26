using Xunit;

namespace NumaDeck.Tests
{
    public class TopologyTests
    {
        [Theory]
        [InlineData(1UL, 0)]
        [InlineData(1UL << 30, 1)]
        [InlineData(TestData.Socket0 | TestData.Socket1, 2)]
        [InlineData(0UL, -1)]
        public void TellsWhereAMaskRuns(ulong mask, int placement)
        {
            Assert.Equal(placement, TestData.DualXeon().PlacementOf(mask));
        }

        [Fact]
        public void SplitsPhysicalAndLogicalCores()
        {
            var cpu = TestData.DualXeon();
            ulong physical = cpu.FilterCores(1, "physical"), logical = cpu.FilterCores(1, "logical");
            Assert.Equal(14, Engine.CountBits(physical));
            Assert.Equal(TestData.Socket1, physical | logical);
            Assert.Equal(0UL, physical & logical);
            Assert.Equal(TestData.Socket0, cpu.FilterCores(0, "all"));
        }

        [Fact]
        public void WritesRangesForPeople()
        {
            var cpu = TestData.DualXeon();
            Assert.Equal("28-55", CpuTopology.FormatRange(TestData.Socket1));
            Assert.Equal("28-54 even", CpuTopology.FormatRange(cpu.FilterCores(1, "physical")));
        }

        [Fact]
        public void EstimatesTheCpuOfACardFromItsBus()
        {
            var cpu = TestData.DualXeon();
            Assert.Equal(1, TestData.Card(cpu, "a", 131).Cpu);
            Assert.Equal(0, TestData.Card(cpu, "b", 3).Cpu);
        }

        [Fact]
        public void TrustsWindowsOverTheBusWhenNumaIsOn()
        {
            var card = new GpuDevice { Id = "a", Bus = 3 };
            card.ResolveCpus(TestData.DualXeon(), true, TestData.Socket1);
            Assert.Equal(1, card.Cpu);
        }
    }
}
