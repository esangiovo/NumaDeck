using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace NumaDeck.Tests
{
    public class StorageMapTests
    {
        private static Device Node(uint number, uint parent, string id, string service = "pci", string name = "")
            => new Device { NodeId = number, Parent = parent, Id = id, Service = service, Name = name };

        private static List<StorageGroup> Build(List<Device> devices, params LaneUsage[] lanes)
        {
            // The number of the disk is in the ID of the device: DISK3 is the disk 3.
            return StorageMap.Build(devices, lanes.ToList(), device =>
            {
                int number = device.Id[device.Id.Length - 1] - '0';
                return number == 9 ? null : new PhysicalDisk
                {
                    Number = number,
                    Kind = device.Id.StartsWith("USB") ? "USB" : device.Id.Contains("NVME") ? "NVMe SSD" : "SATA SSD",
                    Model = device.Id
                };
            });
        }

        [Fact]
        public void SeparatesTheProcessorsFromTheChipset()
        {
            var groups = Build(new List<Device>
            {
                Node(1, 0, @"ACPI\PNP0A08\0", null),
                Node(2, 1, @"PCI\VEN_8086&DEV_6F04"),
                Node(3, 2, @"PCI\VEN_2646", "stornvme"),
                Node(4, 3, @"SCSI\NVME_DISK0", "disk"),
                Node(5, 1, @"PCI\VEN_8086&DEV_8D02", "storahci"),
                Node(6, 5, @"SCSI\DISK2", "disk"),
                Node(7, 5, @"SCSI\DISK1", "Disk"),
                Node(8, 1, @"PCI\VEN_8086&DEV_8D31", "usbxhci"),
                Node(9, 8, @"USB\ROOT_HUB30", "usbhub3"),
                Node(10, 9, @"USB\VID_0951", "usbstor"),
                Node(11, 10, @"USBSTOR\DISK3", "disk"),
                Node(12, 10, @"USBSTOR\DISK9", "disk"), // Empty card reader.
                Node(13, 1, @"PCI\VEN_8086&DEV_6F08"),
                Node(14, 13, @"PCI\VEN_144D", "stornvme"),
                Node(15, 14, @"SCSI\NVME_DISK4", "disk"),
                Node(16, 0, @"ROOT\SPACEPORT", "spaceport"),
                Node(17, 16, @"STORAGE\DISK5", "disk") // Storage pool.
            }, new LaneUsage { NodeId = 2, Lanes = 4, Generation = 3, Cpu = 0 }, new LaneUsage { NodeId = 13, Lanes = 4, Generation = 3, Cpu = 1 });

            Assert.Equal(3, groups.Count);
            Assert.True(groups[0].IsChipset);
            Assert.Equal(0, groups[0].Cpu);
            Assert.Equal(new[] { 1, 2, 3 }, groups[0].Disks.Select(x => x.Number).ToArray());
            Assert.Equal(new[] { 0, 1 }, new[] { groups[1].Cpu, groups[2].Cpu });
            Assert.Equal(4, groups[1].Lanes);
            Assert.Null(groups[1].Controller);
            Assert.Equal(4, groups[2].Disks[0].Number);
        }

        [Fact]
        public void KeepsTheDisksOfAControllerCardTogether()
        {
            var groups = Build(new List<Device>
            {
                Node(2, 0, @"PCI\VEN_8086&DEV_6F08"),
                Node(3, 2, @"PCI\VEN_1000", "lsi_sas3", "SAS card"),
                Node(4, 3, @"SCSI\DISK0", "disk"),
                Node(5, 3, @"SCSI\DISK1", "disk")
            }, new LaneUsage { NodeId = 2, Lanes = 8, Generation = 3, Cpu = 1 });
            var group = Assert.Single(groups);
            Assert.Equal("SAS card", group.Controller);
            Assert.Equal(1, group.Cpu);
            Assert.Equal(2, group.Disks.Count);
            Assert.False(group.IsChipset);
        }

        [Fact]
        public void RecognizesTheChipsetsForDesktops()
        {
            var amd = Build(new List<Device>
            {
                Node(2, 0, @"PCI\VEN_1022&DEV_1483"),
                Node(3, 2, @"PCI\VEN_1022&DEV_43EE"),
                Node(4, 3, @"PCI\VEN_144D", "stornvme"),
                Node(5, 4, @"SCSI\NVME_DISK0", "disk")
            }, new LaneUsage { NodeId = 2, Lanes = 4, Generation = 4, Cpu = 0 });
            Assert.True(Assert.Single(amd).IsChipset);

            const int Device28 = 28 << 16, Device1 = 1 << 16;
            Assert.True(MachineInfo.IsChipsetPort("Intel(R) PCI Express Root Port #9 - A298", @"PCI\VEN_8086&DEV_A298", 0, Device28));
            Assert.False(MachineInfo.IsChipsetPort("Intel(R) PCIe Controller (x16) - 1901", @"PCI\VEN_8086&DEV_1901", 0, Device1));
            Assert.False(MachineInfo.IsChipsetPort("PCI Express Root Port", @"PCI\VEN_8086&DEV_2030", 58, Device28));
            Assert.False(MachineInfo.IsChipsetPort("PCI Express Root Port", @"PCI\VEN_1022&DEV_1483", 0, Device28));
        }

        [Fact]
        public void AnNvmeWithoutAKnownPortStaysWithTheProcessor()
        {
            var group = Assert.Single(Build(new List<Device>
            {
                Node(3, 0, @"PCI\VEN_8086&DEV_467F", "iastorvd"),
                Node(5, 3, @"SCSI\NVME_DISK0", "disk")
            }));
            Assert.False(group.IsChipset);
            Assert.Equal(0, group.Lanes);
        }
    }
}
