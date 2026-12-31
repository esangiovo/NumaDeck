using System;
using System.IO;
using Xunit;

namespace NumaDeck.Tests
{
    public class SensorSafetyTests
    {
        [Fact]
        public void KeepsTheLastStepsForTheNextSession()
        {
            string folder = Path.Combine(Path.GetTempPath(), "numadeck-" + Guid.NewGuid().ToString("N"));
            try
            {
                Assert.Equal("", SensorTrace.Start(folder));
                SensorTrace.Note("asking about " + folder);
                SensorTrace.Note("asking about " + folder); // Only once, or the file would grow forever.
                string previous = SensorTrace.Start(folder);
                Assert.Single(previous.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries));
                Assert.EndsWith("asking about " + folder + "\r\n", previous);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void DoesNotAccuseThePcWithoutAReason() => Assert.False(PowerLoss.HappenedAfter(DateTime.Now.AddDays(1)));

        [Fact]
        public void LeavesTheReadingsInTestOff()
        {
            var config = new AppConfig();
            Assert.True(config.ReadSensors);
            Assert.False(config.ReadUntestedSensors);
        }
    }
}
