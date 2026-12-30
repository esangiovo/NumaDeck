using System;
using Xunit;

namespace NumaDeck.Tests
{
    public class TemperatureTests
    {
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
