using System;
using System.Text;
using Xunit;

namespace NumaDeck.Tests
{
    public class TemperatureTests
    {
        [Theory]
        [InlineData(0x88370000, 0x5A0000, 35, false)] // 90 is the limit and 55 degrees are left.
        [InlineData(0x88050000, 0x5A0000, 85, true)]
        [InlineData(0x88320000, 0, 50, false)] // Limit not declared: 100.
        public void ReadsAnIntelProcessor(long status, long target, double celsius, bool isHigh)
        {
            var value = CpuTemperatures.DecodeIntel(status, target);
            Assert.Equal(celsius, value.Celsius);
            Assert.Equal(isHigh, value.IsHigh);
        }

        [Fact]
        public void IgnoresAnIntelProcessorWithoutAReading() => Assert.Null(CpuTemperatures.DecodeIntel(0x370000, 0x5A0000));

        [Theory]
        [InlineData(0x2F000000, 0, 47)]
        [InlineData(0x60080000, 0, 47)] // Wide range: starts at 49 below zero.
        [InlineData(0x60030000, 0, 47)]
        [InlineData(0x43000000, -20, 47)]
        public void ReadsAnAmdProcessor(long value, double offset, double celsius)
            => Assert.Equal(celsius, CpuTemperatures.DecodeAmd(value, offset).Celsius);

        [Theory]
        [InlineData("AMD Ryzen 7 1800X Eight-Core Processor", -20)]
        [InlineData("AMD Ryzen 7 2700X Eight-Core Processor", -10)]
        [InlineData("AMD Ryzen Threadripper 2950X 16-Core Processor", -27)]
        [InlineData("AMD Ryzen 7 7800X3D 8-Core Processor", 0)]
        public void KnowsTheOffsetOfTheFirstRyzen(string name, double offset) => Assert.Equal(offset, CpuTemperatures.OffsetOf(name));

        [Theory]
        [InlineData(0xA0C2, false, 42)] // DDR4 sends the high part first, with three flags above the number.
        [InlineData(0x02B8, true, 43.5)]
        public void ReadsAMemoryModule(int word, bool isDdr5, double celsius)
            => Assert.Equal(celsius, RamTemperatures.Decode(word, isDdr5).Celsius);

        /// <summary>A device in the format of a CPU-Z report, with some registers filled.</summary>
        private static string Device(int bus, int id, int family, params int[] offsetsAndValues)
        {
            var registers = new byte[512];
            registers[0] = 0x86;
            registers[1] = 0x80;
            registers[2] = (byte)id;
            registers[3] = (byte)family;
            for (int i = 0; i < offsetsAndValues.Length; i += 2)
                registers[offsetsAndValues[i]] = (byte)offsetsAndValues[i + 1];
            var text = new StringBuilder("Description\t\t\tSystem Device\r\nLocation\t\t\tbus " + bus + " (0x7F), device 20 (0x14), function 0 (0x00)\r\n"
                + "PCI registers\t\r\n\t\t00 01 02 03 04 05 06 07 08 09 0A 0B 0C 0D 0E 0F \r\n");
            for (int row = 0; row < 512; row += 16)
                text.Append("\t").Append(row.ToString("X2")).Append("\t").Append(BitConverter.ToString(registers, row, 16).Replace('-', ' ')).Append(" \r\n");
            return text.Append("\r\n").ToString();
        }

        [Fact]
        public void ReadsTheModulesOfEachProcessorFromCpuZ()
        {
            // Two processors; the second slot of each channel is empty and keeps the 85 degrees it starts with.
            string report = Device(255, 0xB0, 0x6F, 0x150, 43, 0x154, 85) + Device(255, 0xAA, 0x6F, 0x81, 0x50) + Device(127, 0xAA, 0x6F, 0x81, 0x50)
                + Device(127, 0xB0, 0x6F, 0x150, 41, 0x154, 85) + Device(127, 0xD1, 0x6F, 0x150, 39) + Device(127, 0x6B, 0x6F, 0x81, 0x50);
            var found = MemoryControllers.Parse(report);
            Assert.Equal(2, found.Count);
            Assert.Equal("41 °C, 39 °C", string.Join(", ", found[0].ConvertAll(x => x.Text).ToArray()));
            Assert.Equal("43 °C", string.Join(", ", found[1].ConvertAll(x => x.Text).ToArray()));
            // Another generation, where the power unit has one byte for each channel and the last two are empty.
            var older = MemoryControllers.Parse(Device(63, 0xC0, 0x0E, 0x60, 38, 0x61, 37));
            Assert.Equal("38 °C, 37 °C", string.Join(", ", Assert.Single(older).ConvertAll(x => x.Text).ToArray()));
            Assert.Empty(MemoryControllers.Parse("CPU-Z TXT Report"));
            Assert.True(MemoryControllers.AreIn("Intel64 Family 6 Model 79 Stepping 1"));
            Assert.False(MemoryControllers.AreIn("Intel64 Family 6 Model 158 Stepping 10"));
        }

        [Fact]
        public void IgnoresAModuleBelowZero() => Assert.Null(RamTemperatures.Decode(0x1F00, true));

        [Fact]
        public void ReadsTheHealthReportOfAnNvmeDisk()
        {
            var answer = PhysicalDisk.NvmeHealthRequest(50);
            Assert.Equal(8 + 40 + 512, answer.Length);
            Assert.Null(PhysicalDisk.ParseNvmeHealth(answer, 70));
            BitConverter.GetBytes((ushort)(273 + 49)).CopyTo(answer, 49);
            Assert.Equal(49, PhysicalDisk.ParseNvmeHealth(answer, 70).Celsius);

            Assert.Null(DiskHealth.Parse(new byte[512], 0));
            answer[48 + 5] = 14; // Part of the life already used.
            BitConverter.GetBytes(28348000ul).CopyTo(answer, 48 + 48); // Thousands of blocks written.
            BitConverter.GetBytes(9000ul).CopyTo(answer, 48 + 128);
            var health = DiskHealth.Parse(answer, 48);
            Assert.Equal(86, health.LifeLeft);
            Assert.Equal(14514176000000, health.Written);
            Assert.Equal(9000, health.HoursOn);
            Assert.False(health.HasWarning);
        }

        [Theory]
        [InlineData(0x2F000000, 0x10, 4, 47)] // Phenom II.
        [InlineData(0x60030000, 0x15, 2, 47)] // FX, in the scale that starts at 49 below zero.
        [InlineData(0x2F000000, 0x15, 0x60, 47)]
        public void ReadsAnAmdProcessorFromBeforeRyzen(long value, int family, int model, double celsius)
            => Assert.Equal(celsius, CpuTemperatures.DecodeOldAmd(value, family, model).Celsius);

        [Fact]
        public void ReadsAnNvidiaCard()
        {
            var memory = new long[50];
            for (int i = 2; i < memory.Length; i++)
                memory[i] = 0x80000000; // No sensor here.
            memory[1] = 48;
            Assert.Null(NvidiaSensors.DecodeMemory(memory));
            memory[5] = 72;
            memory[9] = 78;
            Assert.Equal(78, NvidiaSensors.DecodeMemory(memory).Celsius);
            Assert.Null(NvidiaSensors.DecodeMemory(null));

            Assert.Equal(66.5, NvidiaSensors.DecodeHotspot(new long[] { 0x40004000, 0x40004280, 0x7000, 0, 0, 0 }).Celsius);
            Assert.Null(NvidiaSensors.DecodeHotspot(new long[6]));
            Assert.True(NvidiaSensors.IsNvidia(@"PCI\VEN_10DE&DEV_2684"));
            Assert.False(NvidiaSensors.IsNvidia(@"PCI\VEN_1002&DEV_744C"));
        }

        [Theory]
        [InlineData("AMDFamily10")]
        [InlineData("Nvidia")]
        [InlineData("SmbusNCT6793")]
        [InlineData("IntelMSR")]
        [InlineData("AMDFamily17")]
        [InlineData("SmbusI801")]
        [InlineData("SmbusPIIX4")]
        [InlineData("SmbusIntelSkylakeIMC")]
        public void CarriesTheModulesOfTheDriver(string name) => Assert.True(PawnIo.ReadModule(name).Length > 1000);

        private static byte[] Descriptor(short celsius, short warning, short sensors)
        {
            var answer = new byte[512];
            BitConverter.GetBytes(warning).CopyTo(answer, 10);
            BitConverter.GetBytes(sensors).CopyTo(answer, 12);
            BitConverter.GetBytes(celsius).CopyTo(answer, 26);
            return answer;
        }

        [Fact]
        public void ReadsWhatWindowsSaysOfADisk()
        {
            var value = PhysicalDisk.ParseTemperature(Descriptor(44, 82, 1), 70);
            Assert.Equal("44 °C", value.Text);
            Assert.False(value.IsHigh);
            Assert.True(PhysicalDisk.ParseTemperature(Descriptor(83, 82, 1), 70).IsHigh);
            Assert.True(PhysicalDisk.ParseTemperature(Descriptor(71, 0, 1), 70).IsHigh); // No limit declared: the usual one.
            Assert.Null(PhysicalDisk.ParseTemperature(Descriptor(44, 82, 0), 70));
            Assert.Null(PhysicalDisk.ParseTemperature(Descriptor(short.MinValue, 82, 1), 70));
            Assert.Null(PhysicalDisk.ParseTemperature(Descriptor(0, 0, 1), 70));
        }

        [Fact]
        public void ReadsTheSmartAttributes()
        {
            var answer = new byte[16 + 512];
            Assert.Null(PhysicalDisk.ParseSmart(answer, 55));
            const int First = 18;
            answer[First] = 9; // Hours of use.
            answer[First + 5] = 99;
            answer[First + 12] = 190;
            answer[First + 12 + 5] = 31;
            Assert.Equal("31 °C", PhysicalDisk.ParseSmart(answer, 55).Text);
            answer[First + 24] = 194;
            answer[First + 24 + 5] = 38;
            answer[First + 24 + 7] = 20; // Some disks keep the lowest and the highest in the same number.
            Assert.Equal("38 °C", PhysicalDisk.ParseSmart(answer, 55).Text);
        }

        [Fact]
        public void ReadsTheSensorsOfAnAmdCard()
        {
            var data = new byte[AmdSensors.SensorsSize];
            Action<int, int> set = (sensor, value) =>
            {
                data[4 + sensor * 8] = 1;
                data[8 + sensor * 8] = (byte)value;
            };
            set(8, 58);
            set(9, 84);
            var gpu = new GpuUsage();
            AmdSensors.Fill(gpu, data);
            Assert.Equal("58 °C", gpu.Temperature.Text);
            Assert.Equal("84 °C", gpu.MemoryTemperature.Text);
            Assert.Null(gpu.HotspotTemperature);
            set(27, 71);
            gpu.Temperature = Temperature.Create(57, 0, 95); // What Windows says stays.
            AmdSensors.Fill(gpu, data);
            Assert.Equal("57 °C", gpu.Temperature.Text);
            Assert.Equal("71 °C", gpu.HotspotTemperature.Text);
        }

        [Fact]
        public void FindsEachAmdCardByItsBus()
        {
            var info = new byte[AmdSensors.AdapterSize * 3];
            for (int i = 0; i < 3; i++)
            {
                info[i * AmdSensors.AdapterSize + AmdSensors.IndexOffset] = (byte)(i + 1);
                info[i * AmdSensors.AdapterSize + AmdSensors.BusOffset] = (byte)(i < 2 ? 134 : 3);
            }

            var adapters = AmdSensors.ParseAdapters(info);
            Assert.Equal(1, adapters[134]);
            Assert.Equal(3, adapters[3]);
        }
    }
}
