using System;
using Xunit;

namespace NumaDeck.Tests
{
    public class CrashReportTests
    {
        private static CrashReport Create(string message) => CrashReport.From(new InvalidOperationException(message), @"D:\Tools\NumaDeck");

        [Fact]
        public void RemovesPersonalFolders()
        {
            string clean = CrashReport.Sanitize(@"Could not open C:\Users\Jane Doe\AppData\a.txt and d:\tools\numadeck\settings.ini",
                @"D:\Tools\NumaDeck");
            Assert.Equal(@"Could not open C:\Users\<user>\AppData\a.txt and <app>\settings.ini", clean);
        }

        [Fact]
        public void RemovesUserAndComputerNamesLongerThanTwoLetters()
        {
            string user = Environment.UserName.Length > 2 ? "<user>" : Environment.UserName;
            string computer = Environment.MachineName.Length > 2 ? "<pc>" : Environment.MachineName;
            Assert.Equal("user=" + user + " pc=" + computer,
                CrashReport.Sanitize("user=" + Environment.UserName + " pc=" + Environment.MachineName, ""));
        }

        [Fact]
        public void FindsTheMethodThatFailed()
        {
            Assert.Equal("Engine.RunCycle", CrashReport.FirstOwnFrame("   at System.String.Trim()\r\n   at NumaDeck.Engine.RunCycle(Boolean x)"));
            Assert.Null(CrashReport.FirstOwnFrame("   at System.String.Trim()"));
        }

        [Fact]
        public void KeepsTheIssueAddressShortEnoughForWindows()
        {
            string url = Create(new string('é', 5000)).IssueUrl("https://github.com/owner/NumaDeck");
            Assert.True(url.Length <= 1900, url.Length.ToString());
            Assert.Contains("clipboard", url);
        }

        [Fact]
        public void OffersAFatalCrashOnlyOnce()
        {
            using (var folder = new TestData.Folder())
            {
                var crash = Create("boom");
                crash.Save(folder.Path, true);
                var pending = CrashReport.TakePending(folder.Path);
                Assert.Equal(crash.Title, pending.Title);
                Assert.Equal(crash.Text, pending.Text);
                Assert.Null(CrashReport.TakePending(folder.Path));
            }
        }
    }
}
