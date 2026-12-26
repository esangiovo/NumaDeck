using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace NumaDeck
{
    /// <summary>
    /// The table in which every BIOS describes the machine, in the format of the SMBIOS standard.
    /// </summary>
    internal static class SmbiosTable
    {
        private const uint Provider = 0x52534D42; // "RSMB"
        private const int HeaderSize = 8, EndOfTable = 127;

        [DllImport("kernel32")]
        private static extern uint GetSystemFirmwareTable(uint provider, uint id, byte[] buffer, uint size);

        public static List<SmbiosRecord> Read()
        {
            uint size = GetSystemFirmwareTable(Provider, 0, null, 0);
            if (size <= HeaderSize)
                return new List<SmbiosRecord>();
            var bytes = new byte[size];
            return GetSystemFirmwareTable(Provider, 0, bytes, size) == 0 ? new List<SmbiosRecord>() : Parse(bytes);
        }

        /// <param name="bytes">What Windows returns: 8 bytes of header, with the size of the table at 4, and the table.</param>
        internal static List<SmbiosRecord> Parse(byte[] bytes)
        {
            var records = new List<SmbiosRecord>();
            int position = HeaderSize, end = Math.Min(bytes.Length, HeaderSize + BitConverter.ToInt32(bytes, 4));
            while (position + 4 <= end)
            {
                int size = bytes[position + 1];
                if (size < 4 || position + size > end)
                    break;
                var record = new SmbiosRecord { Type = bytes[position], Data = new byte[size] };
                Array.Copy(bytes, position, record.Data, 0, size);
                position = ReadTexts(bytes, position + size, end, record.Texts);
                if (record.Type == EndOfTable)
                    break;
                records.Add(record);
            }

            return records;
        }

        /// <summary>The texts come after the data, each one ended by a zero; an empty one ends the list. Returns where the next record starts.</summary>
        private static int ReadTexts(byte[] bytes, int position, int end, List<string> texts)
        {
            while (position < end && bytes[position] != 0)
            {
                int start = position;
                while (position < end && bytes[position] != 0)
                    position++;
                texts.Add(Encoding.ASCII.GetString(bytes, start, position - start).Trim());
                position++;
            }

            return position + (texts.Count == 0 ? 2 : 1);
        }
    }
}
