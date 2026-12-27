using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xunit;

namespace NumaDeck.Tests
{
    /// <summary>
    /// The names each maker gives to the memory slots, and other ways in which PCs differ.
    /// </summary>
    public class HardwareTests
    {
        /// <param name="names">"bank|slot@array", separated by commas; bank and array may be missing.</param>
        private static List<MemoryModule> Slots(string names)
            => names.Split(',').Select(text =>
            {
                var array = text.Split('@');
                var name = array[0].Split('|');
                return new MemoryModule
                {
                    Megabytes = 16384,
                    Bank = name.Length > 1 ? name[0] : null,
                    Slot = name[name.Length - 1],
                    Array = array.Length > 1 ? int.Parse(array[1]) : 0
                };
            }).ToList();

        [Theory]
        // Machinist and others: one group for each memory controller.
        [InlineData("DIMM_A1@0,DIMM_B1@0,DIMM_C1@1,DIMM_D1@1,DIMM_E1@2,DIMM_F1@2,DIMM_G1@3,DIMM_H1@3", "00001111", "ABCDEFGH")]
        [InlineData("NODE 1|DIMM_A1,NODE 1|DIMM_B1,NODE 2|DIMM_C1,NODE 2|DIMM_D1,NODE 3|DIMM_E1,NODE 3|DIMM_F1,NODE 4|DIMM_G1,NODE 4|DIMM_H1",
            "00001111", "ABCDEFGH")]
        // Supermicro
        [InlineData("P0_Node0_Channel0_Dimm0|P1-DIMMA1,P0_Node0_Channel1_Dimm0|P1-DIMMB1,P1_Node1_Channel0_Dimm0|P2-DIMME1,P1_Node1_Channel1_Dimm0|P2-DIMMF1",
            "0011", "0101")]
        // Intel and Gigabyte
        [InlineData("NODE 0|CPU1_DIMM_A1,NODE 0|CPU1_DIMM_B1,NODE 0|CPU2_DIMM_A1,NODE 0|CPU2_DIMM_B1", "0011", "ABAB")]
        // HP: no channel in the name.
        [InlineData("PROC 1 DIMM 1,PROC 1 DIMM 2,PROC 2 DIMM 1,PROC 2 DIMM 2", "0011", "----")]
        // Dell: the letter is the processor.
        [InlineData("A1,A2,A3,A4,B1,B2,B3,B4", "00001111", "--------")]
        // Asus: letters run through both processors.
        [InlineData("DIMM_A1,DIMM_B1,DIMM_C1,DIMM_D1,DIMM_E1,DIMM_F1,DIMM_G1,DIMM_H1", "00001111", "ABCDEFGH")]
        public void FindsTheProcessorOfEachSlot(string names, string cpus, string channels)
        {
            var slots = Slots(names);
            Assert.False(MemoryLayout.Assign(slots, 2));
            Assert.Equal(cpus, string.Concat(slots.Select(x => x.Cpu)));
            Assert.Equal(channels, string.Concat(slots.Select(x => x.Channel ?? "-")));
        }

        [Theory]
        [InlineData("A1,B1,A1,B1", "0011")] // The same names for each processor.
        [InlineData("DIMM 0,DIMM 1,DIMM 2,DIMM 3", "0011")] // No clue at all.
        public void EstimatesByTheOrderWhenThereIsNoClue(string names, string cpus)
        {
            var slots = Slots(names);
            Assert.True(MemoryLayout.Assign(slots, 2));
            Assert.Equal(cpus, string.Concat(slots.Select(x => x.Cpu)));
        }

        [Fact]
        public void DoesNotGuessWhenTheSlotsDoNotSplitEvenly()
        {
            var slots = Slots("DIMM 0,DIMM 1,DIMM 2");
            Assert.False(MemoryLayout.Assign(slots, 2));
            Assert.All(slots, x => Assert.Equal(-1, x.Cpu));
        }

        [Theory]
        [InlineData("BANK 0|ChannelA-DIMM0,BANK 2|ChannelB-DIMM0", "A,B")]
        [InlineData("BANK 0|Controller0-ChannelA-DIMM0,BANK 0|Controller1-ChannelA-DIMM0", "A0,A1")]
        [InlineData("P0 CHANNEL A|DIMM 1,P0 CHANNEL B|DIMM 1", "A,B")]
        public void FindsTheChannelsOfOrdinaryPcs(string names, string channels)
        {
            var slots = Slots(names);
            Assert.False(MemoryLayout.Assign(slots, 1));
            Assert.All(slots, x => Assert.Equal(0, x.Cpu));
            Assert.Equal(channels, string.Join(",", slots.Select(x => x.Channel)));
        }

        private static byte[] Record(int type, int handle, int size, Action<byte[]> fill, params string[] texts)
        {
            var data = new byte[size];
            data[0] = (byte)type;
            data[1] = (byte)size;
            BitConverter.GetBytes((ushort)handle).CopyTo(data, 2);
            fill(data);
            string text = texts.Length == 0 ? "\0\0" : string.Join("\0", texts) + "\0\0";
            return data.Concat(Encoding.ASCII.GetBytes(text)).ToArray();
        }

        [Fact]
        public void ReadsTheTableOfTheBios()
        {
            var table = Record(16, 0x40, 0x17, d => { }).Concat(Record(16, 0x50, 0x17, d => { })).Concat(Record(17, 0x51, 0x28, d =>
            {
                BitConverter.GetBytes((ushort)0x50).CopyTo(d, 4);
                BitConverter.GetBytes((ushort)72).CopyTo(d, 8);
                BitConverter.GetBytes((ushort)64).CopyTo(d, 0xA);
                BitConverter.GetBytes((ushort)0x7FFF).CopyTo(d, 0xC);
                d[0x10] = 1;
                d[0x12] = 0x1A;
                BitConverter.GetBytes((ushort)0x2080).CopyTo(d, 0x13);
                BitConverter.GetBytes((ushort)2400).CopyTo(d, 0x15);
                d[0x17] = 2;
                BitConverter.GetBytes(65536).CopyTo(d, 0x1C);
                BitConverter.GetBytes((ushort)2133).CopyTo(d, 0x20);
            }, "DIMM_A1", "Samsung")).Concat(Record(127, 0xFF, 4, d => { })).ToArray();
            var bytes = new byte[4].Concat(BitConverter.GetBytes(table.Length)).Concat(table).ToArray();

            var records = SmbiosTable.Parse(bytes);
            Assert.Equal(new[] { 16, 16, 17 }, records.Select(x => x.Type).ToArray());
            var module = MachineInfo.ReadModule(records[2], new List<int> { 0x40, 0x50 });
            Assert.Equal(1, module.Array);
            Assert.Equal(65536, module.Megabytes);
            Assert.Equal("DIMM_A1", module.Slot);
            Assert.Equal("Samsung", module.Brand);
            Assert.Equal("DDR4", module.Kind);
            Assert.Equal(2400, module.RatedSpeed);
            Assert.Equal(2133, module.CurrentSpeed);
            Assert.True(module.HasEcc && module.IsRegistered);
            Assert.Null(module.Model);
        }

        [Fact]
        public void SurvivesABrokenTable()
        {
            var bytes = new byte[40];
            BitConverter.GetBytes(5000).CopyTo(bytes, 4);
            bytes[8] = 17;
            bytes[9] = 200;
            Assert.Empty(SmbiosTable.Parse(bytes));
        }

        [Theory]
        [InlineData("0,127,128,255", 128)] // E5
        [InlineData("0,23,58,93,128,133,174,215", 128)] // Xeon Scalable
        [InlineData("0,64", 64)]
        [InlineData("0", 128)]
        [InlineData("0,128,255", 128)]
        public void FindsWhereTheSecondProcessorStarts(string roots, int expected)
        {
            Assert.Equal(expected, PciRoots.StartOfSecondCpu(roots.Split(',').Select(int.Parse).ToList()));
        }

        [Theory]
        [InlineData("Intel", 6, 79, "Intel(R) Xeon(R) CPU E5-2680 v4 @ 2.40GHz", 40, 3)]
        [InlineData("Intel", 6, 45, "Intel(R) Xeon(R) CPU E5-2420 0 @ 1.90GHz", 24, 3)]
        [InlineData("Intel", 6, 63, "Intel(R) Core(TM) i7-5820K CPU @ 3.30GHz", 28, 3)]
        [InlineData("Intel", 6, 85, "Intel(R) Xeon(R) Gold 6148 CPU @ 2.40GHz", 48, 3)]
        [InlineData("Intel", 6, 44, "Intel(R) Xeon(R) CPU X5670 @ 2.93GHz", 0, 0)]
        [InlineData("AMD", 25, 1, "AMD EPYC 7543 32-Core Processor", 0, 4)]
        [InlineData("AMD", 25, 33, "AMD Ryzen 7 5800X 8-Core Processor", 0, 4)]
        [InlineData(null, 0, 0, null, 0, 0)]
        public void KnowsThePciExpressOfTheProcessor(string vendor, int family, int model, string name, int lanes, int generation)
        {
            var platform = CpuPlatform.Find(vendor, family, model, name);
            Assert.Equal(lanes, platform.Lanes);
            Assert.Equal(generation, platform.PcieGeneration);
        }

        [Fact]
        public void DescribesTheChannelsOfTheRam()
        {
            Localizer.Use("en");
            var view = new RamView { Channels = 8, MaxChannels = 8, Speed = 2400 };
            Assert.Equal("8 channels, up to " + 153.6.ToString("0.0") + " GB/s", view.LinkTexts(1)[0]);
            Assert.Equal("4 channels", view.LinkTexts(2)[1]); // NUMA off: half next to each processor.
            Assert.Equal("x4", view.LinkTexts(2)[2]);
            view.Channels = 3;
            view.MaxChannels = 4;
            Assert.Equal("3 of 4 channels", view.LinkTexts(1)[1]);
            view.Channels = 0;
            Assert.True(view.LinkTexts(1).Length == 0);
        }
    }
}
