using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Xunit;

namespace NumaDeck.Tests
{
    public class DiskUseTests
    {
        private const int DiskClass = 0x3d6fa8d4, FileClass = unchecked((int)0x90cbdc39);
        private const long Megabyte = 1024 * 1024;

        private static bool Send(DiskEvents events, int provider, byte opcode, byte[] data)
        {
            IntPtr record = Marshal.AllocHGlobal(112), content = Marshal.AllocHGlobal(data.Length);
            try
            {
                Marshal.Copy(new byte[112], 0, record, 112);
                Marshal.Copy(data, 0, content, data.Length);
                Marshal.WriteInt32(record, 24, provider);
                Marshal.WriteByte(record, 45, opcode);
                Marshal.WriteInt16(record, 86, (short)data.Length);
                Marshal.WriteIntPtr(record, 96, content);
                return events.Add(record);
            }
            finally
            {
                Marshal.FreeHGlobal(record);
                Marshal.FreeHGlobal(content);
            }
        }

        private static byte[] Transfer(int disk, int bytes, long file, int thread)
        {
            var data = new byte[52];
            BitConverter.GetBytes(disk).CopyTo(data, 0);
            BitConverter.GetBytes(bytes).CopyTo(data, 8);
            BitConverter.GetBytes(file).CopyTo(data, 24);
            BitConverter.GetBytes(thread).CopyTo(data, 48);
            return data;
        }

        private static byte[] FileUse(long file, int thread)
        {
            var data = new byte[48];
            BitConverter.GetBytes(file).CopyTo(data, 24);
            BitConverter.GetBytes(thread).CopyTo(data, 32);
            return data;
        }

        [Fact]
        public void AddsUpWhatEachProcessUsed()
        {
            var events = new DiskEvents();
            Assert.True(Send(events, DiskClass, 10, Transfer(1, 4096, 7, 100)));
            Assert.True(Send(events, DiskClass, 10, Transfer(1, 4096, 8, 101)));
            Assert.True(Send(events, DiskClass, 11, Transfer(1, 512, 7, 100)));
            Assert.True(Send(events, DiskClass, 14, Transfer(1, 9999, 7, 100))); // Flush.
            Assert.False(Send(events, 1234, 10, Transfer(1, 9999, 7, 100)));
            var use = Assert.Single(events.ByProcess(new Dictionary<uint, uint> { { 100, 50 }, { 101, 50 } }));
            Assert.Equal(50u, use.Pid);
            Assert.Equal(8192, use.Read);
            Assert.Equal(512, use.Written);
        }

        [Fact]
        public void LateWritesBelongToWhoWroteTheFile()
        {
            var events = new DiskEvents();
            var owners = new Dictionary<uint, uint> { { 8, 4 }, { 100, 50 } };
            Send(events, FileClass, 68, FileUse(7, 100));
            Send(events, DiskClass, 11, Transfer(0, 4096, 7, 8));
            Send(events, DiskClass, 11, Transfer(0, 1024, 9, 8)); // Nobody was seen writing to this file.
            var uses = events.ByProcess(owners);
            Assert.Equal(4096, uses.Find(x => x.Pid == 50).Written);
            Assert.Equal(1024, uses.Find(x => x.Pid == 4).Written);
        }

        private static Measurement Measure(params DiskUse[] uses)
        {
            var measurement = new Measurement { Seconds = 2 };
            measurement.Disks.AddRange(uses);
            return measurement;
        }

        private static string NameOf(uint pid) => pid == 1 ? null : pid == 4 ? "backup.exe" : "torrent.exe";

        [Fact]
        public void FindsWhoDisturbsTheGame()
        {
            var measurement = Measure(
                new DiskUse { Disk = 3, Pid = 1, Read = 100 * Megabyte },
                new DiskUse { Disk = 3, Pid = 2, Written = 60 * Megabyte },
                new DiskUse { Disk = 3, Pid = 3, Written = 60 * Megabyte },
                new DiskUse { Disk = 0, Pid = 4, Written = 900 * Megabyte });
            var rival = DiskRival.Find(measurement, 3, 90, NameOf);
            Assert.Equal("torrent.exe", rival.Name);
            Assert.Equal(60 * Megabyte, rival.BytesPerSecond);
            Assert.Null(DiskRival.Find(measurement, 3, 20, NameOf)); // The disk has time left.
            Assert.Null(DiskRival.Find(measurement, 5, 90, NameOf));
            Assert.Null(DiskRival.Find(measurement, -1, 90, NameOf));
        }

        [Fact]
        public void SmallUseDoesNotDisturbTheGame()
        {
            var few = Measure(new DiskUse { Disk = 3, Pid = 2, Written = 10 * Megabyte });
            Assert.Null(DiskRival.Find(few, 3, 100, NameOf));
            var share = Measure(new DiskUse { Disk = 3, Pid = 1, Read = 900 * Megabyte }, new DiskUse { Disk = 3, Pid = 2, Read = 40 * Megabyte });
            Assert.Null(DiskRival.Find(share, 3, 100, NameOf));
        }
    }
}
