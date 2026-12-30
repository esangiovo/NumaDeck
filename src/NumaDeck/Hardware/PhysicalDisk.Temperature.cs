using System;

namespace NumaDeck
{
    // Temperature: first asks Windows, which knows how to talk to NVMe; the rest answer through SMART.
    internal partial class PhysicalDisk
    {
        private const int TemperatureProperty = 52;
        private const uint ReadSmart = 0x7C088, ReadWriteAccess = 0xC0000000;

        /// <summary>Where a disk starts to be too hot, when it does not say: makers rate hard disks for less than SSDs.</summary>
        private const double UsualHardDiskLimit = 55, UsualSsdLimit = 70;

        private double UsualLimit => IsHardDisk ? UsualHardDiskLimit : UsualSsdLimit;

        /// <summary>Null if the disk does not say, as with most USB ones.</summary>
        public Temperature ReadTemperature()
        {
            string path = @"\\.\PhysicalDrive" + Number;
            using (var device = Open(path))
            {
                if (device.IsInvalid)
                    return null;
                var query = new byte[12];
                query[0] = TemperatureProperty;
                var answer = Query(device, QueryProperty, query, 512);
                var value = answer == null ? null : ParseTemperature(answer, UsualLimit);
                if (value != null || !Kind.StartsWith("SATA", StringComparison.Ordinal) && !Kind.StartsWith("ATA", StringComparison.Ordinal))
                    return value;
            }

            using (var device = CreateFile(path, ReadWriteAccess, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero))
            {
                var answer = device.IsInvalid ? null : Query(device, ReadSmart, SmartRequest(), 16 + 512);
                return answer == null ? null : ParseSmart(answer, UsualLimit);
            }
        }

        /// <summary>SENDCMDINPARAMS with the ATA command SMART READ DATA, which changes nothing on the disk.</summary>
        private static byte[] SmartRequest()
        {
            var r = new byte[33];
            BitConverter.GetBytes(512).CopyTo(r, 0);
            r[4] = 0xD0; // Read data.
            r[5] = 1;
            r[6] = 1;
            r[7] = 0x4F; // These two are the signature of SMART.
            r[8] = 0xC2;
            r[9] = 0xA0;
            r[10] = 0xB0; // SMART.
            return r;
        }

        /// <summary>Reads a STORAGE_TEMPERATURE_DATA_DESCRIPTOR: the first sensor is the one of the whole disk.</summary>
        internal static Temperature ParseTemperature(byte[] answer, double usualLimit)
            => BitConverter.ToInt16(answer, 12) < 1 ? null
                : Temperature.Create(BitConverter.ToInt16(answer, 26), BitConverter.ToInt16(answer, 10), usualLimit);

        /// <summary>Attribute 194 is the temperature, and 190 the one of the air inside, for the disks that only have that.</summary>
        internal static Temperature ParseSmart(byte[] answer, double usualLimit)
        {
            const int FirstAttribute = 16 + 2, AttributeSize = 12, Attributes = 30, ValueOffset = 5;
            Temperature airflow = null;
            for (int i = 0; i < Attributes; i++)
            {
                int start = FirstAttribute + i * AttributeSize;
                if (answer[start] != 194 && answer[start] != 190)
                    continue;
                var value = Temperature.Create(answer[start + ValueOffset], 0, usualLimit);
                if (answer[start] == 194 && value != null)
                    return value;
                airflow = value ?? airflow;
            }

            return airflow;
        }
    }
}
