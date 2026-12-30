using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace NumaDeck
{
    /// <summary>
    /// A physical disk: model, connection and size. Only asks the driver about it; needs no access to the contents.
    /// </summary>
    internal partial class PhysicalDisk
    {
        private const int MaxDisks = 32, DescriptorSize = 1024;
        private const uint ShareReadWrite = 3, OpenExisting = 3;
        private const uint QueryProperty = 0x2D1400, GetDeviceNumber = 0x2D1080, GetGeometry = 0x700A0;
        private const int DeviceProperty = 0, SeekPenaltyProperty = 7;

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateFileW")]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags,
            IntPtr template);

        [DllImport("kernel32", SetLastError = true)]
        private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize, byte[] output,
            int outputSize, out int returned, IntPtr overlapped);

        public int Number;
        public string Model;

        /// <summary>Such as "NVMe SSD", "SATA HDD" or "USB".</summary>
        public string Kind;

        public long Size;
        public bool IsHardDisk;

        public static List<PhysicalDisk> FindAll()
        {
            var disks = new List<PhysicalDisk>();
            for (int i = 0; i < MaxDisks; i++)
            {
                using (var device = Open(@"\\.\PhysicalDrive" + i))
                {
                    if (device.IsInvalid)
                        continue;
                    var descriptor = Query(device, QueryProperty, new byte[12], DescriptorSize);
                    if (descriptor == null)
                        continue;
                    var disk = Parse(descriptor, HasSeekPenalty(device));
                    disk.Number = i;
                    var geometry = Query(device, GetGeometry, null, 256);
                    disk.Size = geometry == null ? 0 : BitConverter.ToInt64(geometry, 24);
                    disks.Add(disk);
                }
            }

            return disks;
        }

        /// <summary>Number of the disk that holds a drive such as "C:\"; -1 for network drives and for volumes on several disks.</summary>
        public static int NumberOf(string drive) => drive.Length < 2 || drive[1] != ':' ? -1 : NumberOfPath(@"\\.\" + drive.Substring(0, 2));

        /// <summary>Number of the disk of a device; -1 if it has none. Its path is the ID with "#" and the class of disk interfaces.</summary>
        public static int NumberOfDevice(string deviceId)
            => NumberOfPath(@"\\?\" + deviceId.Replace('\\', '#') + "#{53f56307-b6bf-11d0-94f2-00a0c91efb8b}");

        private static int NumberOfPath(string path)
        {
            using (var volume = Open(path))
            {
                // STORAGE_DEVICE_NUMBER: kind of device, number and partition.
                var number = volume.IsInvalid ? null : Query(volume, GetDeviceNumber, null, 12);
                return number == null ? -1 : BitConverter.ToInt32(number, 4);
            }
        }

        private static SafeFileHandle Open(string path) => CreateFile(path, 0, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);

        private static byte[] Query(SafeFileHandle device, uint code, byte[] input, int size)
        {
            var output = new byte[size];
            int returned;
            return DeviceIoControl(device, code, input, input == null ? 0 : input.Length, output, size, out returned, IntPtr.Zero) ? output : null;
        }

        /// <summary>True for a hard disk, false for an SSD, null if the disk does not say.</summary>
        private static bool? HasSeekPenalty(SafeFileHandle device)
        {
            var input = new byte[12];
            input[0] = SeekPenaltyProperty;
            var answer = Query(device, QueryProperty, input, 12);
            return answer == null ? (bool?)null : answer[8] != 0;
        }

        /// <summary>Reads a STORAGE_DEVICE_DESCRIPTOR. The serial number in it is ignored on purpose.</summary>
        internal static PhysicalDisk Parse(byte[] descriptor, bool? isHardDisk)
        {
            string vendor = ReadText(descriptor, 12), product = ReadText(descriptor, 16);
            int bus = BitConverter.ToInt32(descriptor, 28);
            string connection = bus == 17 ? "NVMe" : bus == 11 ? "SATA" : bus == 7 ? "USB" : bus == 10 ? "SAS" : bus == 8 ? "RAID"
                : bus == 3 ? "ATA" : "";
            string kind = bus == 7 || isHardDisk == null ? "" : isHardDisk.Value ? "HDD" : "SSD";
            return new PhysicalDisk
            {
                Model = (vendor == "NVMe" || vendor == "ATA" ? product : vendor + " " + product).Trim(),
                IsHardDisk = isHardDisk == true,
                Kind = (connection + " " + kind).Trim()
            };
        }

        private static string ReadText(byte[] descriptor, int field)
        {
            int start = BitConverter.ToInt32(descriptor, field);
            if (start <= 0 || start >= descriptor.Length)
                return "";
            int end = Array.IndexOf(descriptor, (byte)0, start);
            return Encoding.ASCII.GetString(descriptor, start, (end < 0 ? descriptor.Length : end) - start).Trim();
        }
    }
}
