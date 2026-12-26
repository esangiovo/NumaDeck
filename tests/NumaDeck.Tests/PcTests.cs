using System;
using System.Collections.Generic;
using System.Text;
using Xunit;

namespace NumaDeck.Tests
{
    public class PcTests
    {
        [Theory]
        [InlineData("Intel(R) C610 series/X99 chipset LPC Controller - 8D44", "Intel C610 series/X99")]
        [InlineData("Intel(R) LPC Controller/eSPI Controller (Z790) - 7A04", "Intel Z790")]
        [InlineData("Intel(R) 300 Series Chipset Family SMBus - A323", "Intel 300 Series")]
        [InlineData("PCI standard ISA bridge", null)]
        public void FindsTheChipsetInTheNamesOfDevices(string name, string expected)
        {
            Assert.Equal(expected, Motherboard.FindChipset(new List<string> { "USB Root Hub", null, name }));
        }

        [Theory]
        [InlineData("Windows 10 Pro", 26100, "Windows 11 Pro")]
        [InlineData("Windows 10 Pro", 19045, "Windows 10 Pro")]
        [InlineData("Windows Server 2025 Datacenter", 26100, "Windows Server 2025 Datacenter")]
        [InlineData(null, 26100, "Windows")]
        public void NamesWindows(string productName, int build, string expected)
        {
            Assert.Equal(expected, WindowsState.NameOf(productName, build));
        }

        [Fact]
        public void ReadsTheDescriptionOfADisk()
        {
            var bytes = new byte[200];
            BitConverter.GetBytes(40).CopyTo(bytes, 12);
            BitConverter.GetBytes(60).CopyTo(bytes, 16);
            BitConverter.GetBytes(17).CopyTo(bytes, 28);
            Encoding.ASCII.GetBytes("NVMe    ").CopyTo(bytes, 40);
            Encoding.ASCII.GetBytes("KINGSTON SNV3S1000G  ").CopyTo(bytes, 60);
            var disk = PhysicalDisk.Parse(bytes, false);
            Assert.Equal("KINGSTON SNV3S1000G", disk.Model);
            Assert.Equal("NVMe SSD", disk.Kind);
            BitConverter.GetBytes(7).CopyTo(bytes, 28);
            Assert.Equal("USB", PhysicalDisk.Parse(bytes, true).Kind);
        }

        [Theory]
        [InlineData("Intel", 6, 79, true, "ADX", true)] // Broadwell-EP
        [InlineData("Intel", 6, 79, true, "SHA", false)]
        [InlineData("Intel", 6, 63, true, "FMA3", true)] // Haswell-EP
        [InlineData("Intel", 6, 63, true, "ADX", false)]
        [InlineData("Intel", 6, 60, false, "AES-NI", false)] // Haswell without AVX2, such as a Pentium
        [InlineData("AMD", 25, 97, true, "SHA", true)]
        [InlineData("Other", 6, 79, true, "ADX", false)]
        public void KnowsWhatEachFamilyHas(string vendor, int family, int model, bool hasAvx2, string feature, bool expected)
        {
            Assert.Equal(expected, ProcessorInfo.FeaturesOf(vendor, family, model, hasAvx2).Contains(feature));
        }

        [Fact]
        public void DriverDatesFollowTheFormatOfTheUser()
        {
            Assert.Equal(new DateTime(2026, 12, 3).ToShortDateString(), GpuDevice.FormatDriverDate("12-3-2026"));
            Assert.Null(GpuDevice.FormatDriverDate("soon"));
            Assert.Null(GpuDevice.FormatDriverDate(null));
        }

        [Fact]
        public void CopiesOnlyTheFeaturesThatArePresent()
        {
            var list = new DetailsList();
            list.Heading("Processor");
            list.Pair("Model", "Xeon");
            list.Pair("Unknown", null);
            list.ChipsOf(new List<CpuFeature>
            {
                new CpuFeature { Name = "AVX2", IsPresent = true },
                new CpuFeature { Name = "AVX-512" }
            });
            Assert.Equal("\nProcessor\n  Model: Xeon\n  AVX2\n", list.ToText().Replace("\r", ""));
        }

        [Theory]
        [InlineData(256, 255.9, false)]
        [InlineData(256, 128, true)] // Mirroring
        [InlineData(256, 0, false)] // Not read
        public void NoticesWhenWindowsSeesLessMemory(double installed, double visible, bool expected)
        {
            Assert.Equal(expected, MachineInfo.IsMemoryMissing(installed, visible));
        }
    }
}
