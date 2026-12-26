using System;
using System.Collections.Generic;
using Xunit;

namespace NumaDeck.Tests
{
    public class ParsingTests
    {
        private static object Json(string text)
        {
            int position = 0;
            return MiniJson.Parse(text, ref position);
        }

        [Fact]
        public void ReadsJson()
        {
            var root = Json("{ \"a\": [1, -2.5, true, null, {\"b\": \"x\"}], \"text\": \"line\\n\\\"quoted\\\" \\u00e9\", \"empty\": {} }");
            var list = (List<object>)MiniJson.Get(root, "a");
            Assert.Equal(new object[] { 1.0, -2.5, true, null }, list.GetRange(0, 4).ToArray());
            Assert.Equal("x", MiniJson.Get(list[4], "b"));
            Assert.Equal("line\n\"quoted\" é", MiniJson.Get(root, "text"));
            Assert.Null(MiniJson.Get(root, "empty", "missing"));
        }

        [Theory]
        [InlineData("{\"a\"")]
        [InlineData("{\"a\": 1")]
        [InlineData("{a: 1}")]
        [InlineData("[1, 2")]
        [InlineData("\"open")]
        [InlineData("\"\\u12\"")]
        [InlineData("<html>")]
        public void RefusesBrokenJson(string text)
        {
            Assert.Throws<FormatException>(() => Json(text));
        }

        [Fact]
        public void ReadsAMeasurement()
        {
            var reader = new MeasurementReader(10, 20);
            reader.Read("t 0 1000\r\nn 0 10 11 400\nn 0 12 13 5\nk 0 30 my driver.sys\nu 300 engine file.dll\n10 400 100\n\nnoise\n");
            Assert.Null(reader.Error);
            Assert.Equal(1000, reader.Result.Total[0]);
            Assert.Equal(2, reader.Result.Cores[0].Count);
            Assert.Equal(400, reader.Result.Cores[0][0].N);
            Assert.Equal(30, reader.Result.Drivers[0]["my driver.sys"]);
            Assert.Equal(300, reader.Result.Modules["engine file.dll"]);
            Assert.Equal(new[] { 400, 100 }, reader.Placement[10]);
            Assert.Equal(20u, reader.Result.HelperPid);
        }

        [Fact]
        public void ReadsTheUseOfTheDisks()
        {
            var reader = new MeasurementReader(0, 0);
            reader.Read("d 3 10 5000000000 200\nd 3 bad\nw 3 1500\n");
            Assert.Null(reader.Error);
            var use = Assert.Single(reader.Result.Disks);
            Assert.Equal(3, use.Disk);
            Assert.Equal(10u, use.Pid);
            Assert.Equal(5000000200, use.Total);
            Assert.Equal(1.5, reader.Result.DiskResponseMs[3]);
            Assert.Empty(reader.Placement);
        }

        [Fact]
        public void ReportsAnErrorOfTheMeasurement()
        {
            var reader = new MeasurementReader(0, 0);
            reader.Read("error access denied\n10 1 1");
            Assert.Equal("access denied", reader.Error);
            Assert.Empty(reader.Placement);
        }
    }
}
