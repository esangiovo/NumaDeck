using System;
using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// One record of the <see cref="SmbiosTable"/>. Fields missing in older versions of the standard read as 0 or null.
    /// </summary>
    internal class SmbiosRecord
    {
        public const int MemoryArray = 16, MemoryDevice = 17;

        public int Type;
        public byte[] Data;
        public List<string> Texts = new List<string>();

        public int Handle => Word(2);

        public int Byte(int offset) => offset < Data.Length ? Data[offset] : 0;

        public int Word(int offset) => offset + 2 <= Data.Length ? BitConverter.ToUInt16(Data, offset) : 0;

        public int Number(int offset) => offset + 4 <= Data.Length ? BitConverter.ToInt32(Data, offset) : 0;

        /// <summary>The field holds the position of the text, counting from 1.</summary>
        public string Text(int offset)
        {
            int index = Byte(offset);
            string text = index > 0 && index <= Texts.Count ? Texts[index - 1] : null;
            return string.IsNullOrEmpty(text) ? null : text;
        }
    }
}
