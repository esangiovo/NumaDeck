using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// What the hardware map shows about one CPU.
    /// </summary>
    internal class CpuView
    {
        public string Name, Subtitle, SubtitleExtra, Tip = "";
        public double Load;
        public Temperature Temperature;
        public bool IsGameCpu;
        public List<double[]> Cores = new List<double[]>();
        public List<bool[]> FreeCores = new List<bool[]>();
        public List<int[]> Lines = new List<int[]>();
        public List<string> Tips = new List<string>();
    }
}
