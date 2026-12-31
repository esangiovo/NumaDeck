using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace NumaDeck
{
    // Temperature: first asks Windows. For the disks that do not answer it, the health report of NVMe or SMART.
    internal partial class PhysicalDisk
    {
        // Kinds of question of IOCTL_STORAGE_QUERY_PROPERTY.
        private const int AdapterProtocol = 49, DeviceProtocol = 50, AdapterTemperature = 51, DeviceTemperature = 52;
        private const uint ReadSmart = 0x7C088, ReadAccess = 0x80000000, ReadWriteAccess = 0xC0000000;
        private const int ProtocolDataSize = 40, HealthStart = 8 + ProtocolDataSize, HealthSize = 512;

        private string lastError = "";

        /// <summary>Where a disk starts to be too hot, when it does not say: makers rate hard disks for less than SSDs.</summary>
        private const double UsualHardDiskLimit = 55, UsualSsdLimit = 70;

        private double UsualLimit => IsHardDisk ? UsualHardDiskLimit : UsualSsdLimit;

        /// <summary>What each way of asking answered, for the report. Empty until the first reading.</summary>
        public string TemperatureNote { get; private set; } = "";

        /// <summary>The question that worked, so that the others are not asked again.</summary>
        private Func<Temperature> working;
        private int failures;

        /// <summary>Null if the disk does not say, as with most USB ones.</summary>
        /// <param name="canAskDisk">False to only use what Windows already knows.</param>
        public Temperature ReadTemperature(bool canAskDisk = true)
        {
            const int MostFailures = 3;
            if (!canAskDisk)
                return AskWindows(DeviceTemperature, 0);
            if (working != null)
                return working();
            if (failures >= MostFailures)
                return null;
            var notes = new List<string>();
            foreach (var way in Ways())
            {
                SensorTrace.Note("disk " + Number + " " + way.Key);
                var value = way.Value();
                notes.Add(way.Key + (value != null ? " ok" : " " + lastError));
                if (value == null)
                    continue;
                working = way.Value;
                break;
            }

            failures++;
            TemperatureNote = string.Join(", ", notes.ToArray());
            return working == null ? null : working();
        }

        private bool IsNvme => Kind.StartsWith("NVMe", StringComparison.Ordinal);

        /// <summary>From the one that needs the least access to the disk to the one that needs the most. None of them changes anything.</summary>
        private Dictionary<string, Func<Temperature>> Ways()
        {
            var ways = new Dictionary<string, Func<Temperature>> { { "windows", () => AskWindows(DeviceTemperature, 0) } };
            if (IsNvme)
            {
                ways.Add("adapter", () => AskWindows(AdapterTemperature, 0));
                ways.Add("health", () => AskNvme(DeviceProtocol, 0));
                ways.Add("health-read", () => AskNvme(DeviceProtocol, ReadAccess));
                ways.Add("health-full", () => AskNvme(DeviceProtocol, ReadWriteAccess));
                ways.Add("health-adapter", () => AskNvme(AdapterProtocol, ReadWriteAccess));
            }
            else if (Kind.StartsWith("SATA", StringComparison.Ordinal) || Kind.StartsWith("ATA", StringComparison.Ordinal))
                ways.Add("smart", AskSmart);
            return ways;
        }

        private byte[] Ask(uint access, uint code, byte[] input, int size)
        {
            using (var device = CreateFile(@"\\.\PhysicalDrive" + Number, access, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero))
            {
                var answer = device.IsInvalid ? null : Query(device, code, input, size);
                lastError = answer == null ? "error " + Marshal.GetLastWin32Error() : "empty";
                return answer;
            }
        }

        private Temperature AskWindows(int property, uint access)
        {
            var query = new byte[12];
            query[0] = (byte)property;
            var answer = Ask(access, QueryProperty, query, 512);
            return answer == null ? null : ParseTemperature(answer, UsualLimit);
        }

        /// <summary>The health report that every NVMe disk has to keep (log page 2).</summary>
        private Temperature AskNvme(int property, uint access)
        {
            var query = NvmeHealthRequest(property);
            var answer = Ask(access, QueryProperty, query, query.Length);
            return answer == null ? null : ParseNvmeHealth(answer, UsualLimit);
        }

        /// <summary>Null if it is not NVMe or does not say.</summary>
        public DiskHealth ReadHealth()
        {
            if (!IsNvme)
                return null;
            foreach (var way in new[] { new KeyValuePair<int, uint>(DeviceProtocol, 0), new KeyValuePair<int, uint>(DeviceProtocol, ReadWriteAccess),
                new KeyValuePair<int, uint>(AdapterProtocol, ReadWriteAccess) })
            {
                var query = NvmeHealthRequest(way.Key);
                var answer = Ask(way.Value, QueryProperty, query, query.Length);
                var health = answer == null ? null : DiskHealth.Parse(answer, HealthStart);
                if (health != null)
                    return health;
            }

            return null;
        }

        private Temperature AskSmart()
        {
            var answer = Ask(ReadWriteAccess, ReadSmart, SmartRequest(), 16 + 512);
            return answer == null ? null : ParseSmart(answer, UsualLimit);
        }

        /// <summary>STORAGE_PROPERTY_QUERY followed by STORAGE_PROTOCOL_SPECIFIC_DATA, with room for the answer.</summary>
        internal static byte[] NvmeHealthRequest(int property)
        {
            const int Nvme = 3, LogPage = 2, Health = 2;
            var r = new byte[HealthStart + HealthSize];
            int[] fields = { property, 0, Nvme, LogPage, Health, 0, ProtocolDataSize, HealthSize };
            Buffer.BlockCopy(fields, 0, r, 0, fields.Length * sizeof(int));
            return r;
        }

        /// <summary>The temperature of the whole disk, in kelvins, is right after the first byte.</summary>
        internal static Temperature ParseNvmeHealth(byte[] answer, double usualLimit)
        {
            int kelvin = BitConverter.ToUInt16(answer, HealthStart + 1);
            return kelvin == 0 ? null : Temperature.Create(kelvin - 273, 0, usualLimit);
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
