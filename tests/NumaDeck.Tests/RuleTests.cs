using Xunit;

namespace NumaDeck.Tests
{
    public class RuleTests
    {
        private const string Line = @"a b.exe|priority=1|cpu=0|limit=25|launch=2|watch_cpu=80|watch_seconds=10|watch_action=3"
            + @"|unbalanced=1|disk=9|path=C:\x=y\a b.exe";

        [Fact]
        public void SurvivesWritingAndReading()
        {
            var first = ProcessRule.Read(Line);
            var second = ProcessRule.Read(first.ToString());
            Assert.Equal(first.ToString(), second.ToString());
            Assert.Equal(1, second.Priority);
            Assert.Equal(25, second.CpuLimit);
            Assert.Equal(3, second.WatchAction);
            Assert.True(second.ExcludeFromBalance);
            Assert.Equal(@"C:\x=y\a b.exe", second.Path);
        }

        [Fact]
        public void IgnoresValuesOutOfRange()
        {
            Assert.Equal(-1, ProcessRule.Read(Line).DiskPriority);
        }

        [Theory]
        [InlineData("lsass.exe|launch=-1")]
        [InlineData("CSRSS.exe|launch=-1")]
        public void RefusesWindowsComponents(string line)
        {
            Assert.Null(ProcessRule.Read(line));
        }
    }
}
