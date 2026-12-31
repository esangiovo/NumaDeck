using System;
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
