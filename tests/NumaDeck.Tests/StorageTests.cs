using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using Xunit;

namespace NumaDeck.Tests
{
    public class StorageTests
    {
        private static void Write(TestData.Folder folder, string path, int size)
        {
            string file = Path.Combine(folder.Path, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, new byte[size]);
        }

        [Fact]
        public void ScanAddsUpFoldersAndRanksFiles()
        {
            using (var folder = new TestData.Folder())
            {
                Write(folder, "a/one.mp4", 3000);
                Write(folder, "a/deep/two.zip", 2000);
                Write(folder, "b/three.txt", 1000);
                Write(folder, "four.txt", 10);
                var scan = new DiskScanner(CancellationToken.None).Scan(folder.Path);
                Assert.Equal(6010, scan.Root.TotalSize);
                Assert.Equal(4, scan.Root.TotalFileCount);
                Assert.Equal(4, scan.FolderCount);
                Assert.Equal(new[] { "a", "b" }, scan.Root.Children.Select(x => x.Name).ToArray());
                Assert.Equal(new[] { "one.mp4", "two.zip", "three.txt", "four.txt" }, scan.LargestFiles.Select(x => x.Name).ToArray());
                Assert.Equal("two.zip", scan.LargestOf(FileCategory.Archive, 5)[0].Name);
                Assert.Empty(scan.LargestOf(FileCategory.Music, 5));
            }
        }

        [Fact]
        public void ScanKeepsOnlyTheLargestFilesOfEachFolder()
        {
            using (var folder = new TestData.Folder())
            {
                for (int i = 1; i <= 150; i++)
                    Write(folder, i + ".bin", i);
                var root = new DiskScanner(CancellationToken.None).Scan(folder.Path).Root;
                Assert.Equal(DiskScanner.FilesKeptPerFolder, root.LargestFiles.Count);
                Assert.Equal(150, root.LargestFiles[0].Size);
                Assert.Equal(121, root.LargestFiles[29].Size);
                var items = FolderItem.ListOf(root);
                Assert.Equal(root.TotalSize, items.Sum(x => x.Size));
                Assert.Equal(150, items.Sum(x => x.FileCount));
            }
        }

        [Fact]
        public void ReadsPathsLongerThanWindowsNormallyOpens()
        {
            using (var folder = new TestData.Folder())
            {
                string part = new string('x', 60);
                string path = folder.Path;
                for (int i = 0; i < 6; i++)
                    path = Path.Combine(path, part + i);
                string prefix = path[1] == ':' ? @"\\?\" : "";
                Directory.CreateDirectory(prefix + path);
                File.WriteAllBytes(prefix + Path.Combine(path, "deep.bin"), new byte[77]);
                try
                {
                    var scan = new DiskScanner(CancellationToken.None).Scan(folder.Path);
                    Assert.Equal(77, scan.Root.TotalSize);
                    Assert.Equal(0, scan.DeniedFolders);
                    Assert.Equal(path, scan.LargestFiles[0].Folder);
                    Assert.Equal(77, FolderReader.Measure(folder.Path, null, CancellationToken.None).Bytes);
                }
                finally
                {
                    Directory.Delete(prefix + Path.Combine(folder.Path, part + "0"), true);
                }
            }
        }

        [Fact]
        public void ScanCanBeCanceled()
        {
            using (var folder = new TestData.Folder())
            {
                var error = Record(() => new DiskScanner(new CancellationToken(true)).Scan(folder.Path));
                Assert.True(DiskScanner.IsCancellation(error));
                Assert.False(DiskScanner.IsCancellation(new IOException()));
            }
        }

        private static Exception Record(Action action)
        {
            try
            {
                action();
                return null;
            }
            catch (Exception e)
            {
                return e;
            }
        }

        [Fact]
        public void FindsAFolderInsideAScan()
        {
            var root = new DirectoryNode(@"C:\", @"C:\", null);
            var games = new DirectoryNode("Games", @"C:\Games", root);
            var similar = new DirectoryNode("Games2", @"C:\Games2", root);
            var one = new DirectoryNode("One", @"C:\Games\One", games);
            root.Children.AddRange(new[] { similar, games });
            games.Children.Add(one);
            Assert.Same(one, root.Find(@"c:\games\one\"));
            Assert.Same(games, root.Find(@"C:\Games"));
            Assert.Null(root.Find(@"C:\Games\Two"));
            Assert.Null(root.Find(@"D:\Games"));
        }

        [Fact]
        public void TopListKeepsTheLargest()
        {
            var top = new TopList<int>(5);
            var random = new Random(1);
            var all = Enumerable.Range(0, 500).Select(x => random.Next(100000)).ToList();
            all.ForEach(x => top.Add(x, x));
            Assert.Equal(all.Distinct().OrderByDescending(x => x).Take(5).ToArray(), top.ToSortedList().ToArray());
        }

        [Fact]
        public void TreemapFillsTheAreaInProportion()
        {
            var sizes = new long[] { 600, 300, 200, 100, 50, 1 };
            var area = new RectangleF(0, 0, 400, 200);
            var blocks = TreemapLayout.Arrange(sizes, area);
            double total = sizes.Sum();
            for (int i = 0; i < sizes.Length; i++)
            {
                double expected = sizes[i] / total * 400 * 200, actual = blocks[i].Width * (double)blocks[i].Height;
                Assert.True(Math.Abs(expected - actual) < 1, i + ": " + expected + " x " + actual);
                Assert.True(blocks[i].Right <= 400.1 && blocks[i].Bottom <= 200.1);
            }
        }

        [Fact]
        public void TreemapAcceptsNothing()
        {
            Assert.Empty(TreemapLayout.Arrange(new List<long>(), new RectangleF(0, 0, 10, 10)));
        }

        [Theory]
        [InlineData("movie.MKV", false, "Video")]
        [InlineData("data.pak", false, "GameData")]
        [InlineData("pagefile.sys", false, "System")]
        [InlineData("anything.mp4", true, "System")]
        [InlineData("notes", false, "Other")]
        public void SortsFilesByType(string name, bool isSystem, string expected)
        {
            Assert.Equal(expected, FileCategories.Of(new FileEntry { Name = name, Folder = "x", IsSystem = isSystem }).ToString());
        }

        [Theory]
        [InlineData("\"C:\\Program Files\\X\\unins000.exe\" /SILENT", @"C:\Program Files\X\unins000.exe", "/SILENT")]
        [InlineData(@"C:\Program Files\X\remove.exe -a -b", @"C:\Program Files\X\remove.exe", "-a -b")]
        [InlineData("MsiExec.exe /X{1234}", "MsiExec.exe", "/X{1234}")]
        [InlineData("rundll32 file,Entry", "rundll32", "file,Entry")]
        [InlineData("tool", "tool", "")]
        public void SplitsUninstallCommands(string command, string program, string arguments)
        {
            Assert.Equal(new[] { program, arguments }, InstalledProgram.SplitCommand(command));
        }

        [Fact]
        public void KeepsTheBestEntryOfARepeatedProgram()
        {
            var list = InstalledPrograms.RemoveDuplicates(new List<InstalledProgram>
            {
                new InstalledProgram { Name = "Tool", Version = "1", Size = 900 },
                new InstalledProgram { Name = "TOOL", Version = "1", Size = 10, Location = @"C:\Tool" },
                new InstalledProgram { Name = "Tool", Version = "2" }
            });
            Assert.Equal(2, list.Count);
            Assert.Equal(@"C:\Tool", list.Single(x => x.Version == "1").Location);
        }

        [Theory]
        [InlineData(0, "0 B")]
        [InlineData(1023, "1023 B")]
        [InlineData(1048576, "1#00 MB")]
        [InlineData(48318382080, "45#0 GB")]
        public void WritesSizesForPeople(long bytes, string expected)
        {
            string separator = System.Globalization.NumberFormatInfo.CurrentInfo.NumberDecimalSeparator;
            Assert.Equal(expected.Replace("#", separator), SizeFormat.Format(bytes));
        }

        [Theory]
        [InlineData(@"C:\Program Files\NumaDeck\", @"c:\program files\numadeck", true)]
        [InlineData(@"C:\Program Files\NumaDeck", @"D:\NumaDeck", false)]
        [InlineData(null, @"D:\NumaDeck", false)]
        public void RecognizesItsOwnInstallation(string installed, string running, bool expected)
        {
            Assert.Equal(expected, Installation.IsSameFolder(installed, running));
        }
    }
}
