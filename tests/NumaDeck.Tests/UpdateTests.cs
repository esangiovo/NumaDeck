using System;
using System.IO;
using System.Text;
using Xunit;

namespace NumaDeck.Tests
{
    public class UpdateTests
    {
        private static readonly string Hash = new string('a', 64);

        private static string Release(string tag, string digest, string extraAsset = "")
            => "{\"tag_name\":\"" + tag + "\",\"html_url\":\"https://github.com/o/r/releases\",\"body\":\"Notes\\r\\n- one\",\"assets\":["
                + "{\"name\":\"NumaDeck.exe\",\"size\":1234,\"digest\":" + digest
                + ",\"browser_download_url\":\"https://github.com/o/r/releases/download/x/NumaDeck.exe\"}" + extraAsset + "]}";

        [Fact]
        public void ReadsTheLatestRelease()
        {
            var r = ReleaseInfo.Parse(Release("v5.1.0", "\"sha256:" + Hash + "\""));
            Assert.Equal(new Version(5, 1, 0), r.Version);
            Assert.Equal(Hash, r.Sha256);
            Assert.Equal(1234, r.Size);
            Assert.Equal("Notes\r\n- one", r.Notes);
        }

        [Fact]
        public void RefusesAReleaseThatCannotBeVerified()
        {
            Assert.Null(ReleaseInfo.Parse(Release("v5.1.0", "null")));
        }

        [Fact]
        public void AcceptsAChecksumFileInsteadOfTheDigest()
        {
            var r = ReleaseInfo.Parse(Release("v5.1.0", "null",
                ",{\"name\":\"NumaDeck.exe.sha256\",\"browser_download_url\":\"https://github.com/o/r/x.sha256\"}"));
            Assert.Null(r.Sha256);
            Assert.NotNull(r.ChecksumUrl);
        }

        [Theory]
        [InlineData("v5.1", "5.1.0")]
        [InlineData("5.1.2", "5.1.2")]
        [InlineData("v5.1-beta", null)]
        [InlineData("latest", null)]
        [InlineData(null, null)]
        public void ReadsVersionTags(string tag, string expected)
        {
            var version = ReleaseInfo.ParseVersion(tag);
            Assert.Equal(expected, version == null ? null : version.ToString());
        }

        [Theory]
        [InlineData("https://api.github.com/x", true)]
        [InlineData("https://release-assets.githubusercontent.com/x", true)]
        [InlineData("http://github.com/x", false)]
        [InlineData("https://github.com.example.com/x", false)]
        [InlineData("https://fakegithubusercontent.com/x", false)]
        public void DownloadsOnlyFromGitHub(string url, bool expected)
        {
            Assert.Equal(expected, Updater.IsTrusted(new Uri(url)));
        }

        [Fact]
        public void ComputesSha256()
        {
            Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", Updater.Hash(Encoding.ASCII.GetBytes("abc")));
        }

        [Fact]
        public void SwapsTheProgramAndCleansUpLater()
        {
            using (var folder = new TestData.Folder())
            {
                string program = folder.File("NumaDeck.exe");
                File.WriteAllText(program, "old");
                File.WriteAllText(program + ".new", "new");
                Updater.Swap(program + ".new", program);
                Assert.Equal("new", File.ReadAllText(program));
                Assert.Equal("old", File.ReadAllText(program + ".old"));
                Updater.CleanUp(program);
                Assert.Single(Directory.GetFiles(folder.Path));
            }
        }

        [Fact]
        public void PutsTheOldProgramBackIfTheSwapFails()
        {
            using (var folder = new TestData.Folder())
            {
                string program = folder.File("NumaDeck.exe");
                File.WriteAllText(program, "old");
                Assert.Throws<FileNotFoundException>(() => Updater.Swap(program + ".missing", program));
                Assert.Equal("old", File.ReadAllText(program));
            }
        }
    }
}
