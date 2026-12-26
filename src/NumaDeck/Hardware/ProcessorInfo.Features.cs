using System;
using System.Collections.Generic;

namespace NumaDeck
{
    internal partial class ProcessorInfo
    {
        private const int Windows11With24H2 = 26100;
        private const string Virtualization = "Virtualization";

        /// <summary>What Windows confirms, one by one. The number is the PF_ constant of IsProcessorFeaturePresent.</summary>
        private static readonly KeyValuePair<uint, string>[] FeaturesInWindows =
        {
            new KeyValuePair<uint, string>(3, "MMX"),
            new KeyValuePair<uint, string>(6, "SSE"),
            new KeyValuePair<uint, string>(10, "SSE2"),
            new KeyValuePair<uint, string>(13, "SSE3"),
            new KeyValuePair<uint, string>(36, "SSSE3"),
            new KeyValuePair<uint, string>(37, "SSE4.1"),
            new KeyValuePair<uint, string>(38, "SSE4.2"),
            new KeyValuePair<uint, string>(39, "AVX"),
            new KeyValuePair<uint, string>(40, "AVX2"),
            new KeyValuePair<uint, string>(41, "AVX-512"),
            new KeyValuePair<uint, string>(60, "BMI2"),
            new KeyValuePair<uint, string>(12, "NX (DEP)"),
            new KeyValuePair<uint, string>(20, "SLAT"),
            new KeyValuePair<uint, string>(21, Virtualization)
        };

        /// <summary>Confirmed by Windows: present or not.</summary>
        public List<CpuFeature> Features = new List<CpuFeature>();

        /// <summary>
        /// What Windows does not report, but every processor of this family has. Reading it from the processor itself would need
        /// machine code generated at run time, which antivirus programs distrust.
        /// </summary>
        public List<CpuFeature> FamilyFeatures = new List<CpuFeature>();

        private string VirtualizationName => Vendor == "AMD" ? "AMD-V" : Vendor == "Intel" ? "VT-x" : Virtualization;

        private void ReadFeatures(int family, int model)
        {
            foreach (var x in FeaturesInWindows)
            {
                bool isPresent = IsProcessorFeaturePresent(x.Key);
                // Older versions of Windows answer "no" to what they do not know.
                if (x.Value == "BMI2" && !isPresent && Environment.OSVersion.Version.Build < Windows11With24H2)
                    continue;
                Features.Add(new CpuFeature { Name = x.Value == Virtualization ? VirtualizationName : x.Value,
                    IsPresent = isPresent });
            }

            FamilyFeatures = FeaturesOf(Vendor, family, model, IsProcessorFeaturePresent(40)).ConvertAll(
                name => new CpuFeature { Name = name, IsPresent = true });
        }

        /// <param name="hasAvx2">Budget models of the same families come without AVX2, and without part of the others too.</param>
        internal static List<string> FeaturesOf(string vendor, int family, int model, bool hasAvx2)
        {
            var names = new List<string>();
            if (!hasAvx2)
                return names;
            bool isZen = vendor == "AMD" && family >= 23;
            bool isIntel = vendor == "Intel" && family == 6;
            if (!isZen && !isIntel)
                return names;
            names.AddRange(new[] { "AES-NI", "FMA3", "F16C", "BMI1", "RDRAND" });
            bool isHaswell = isIntel && Array.IndexOf(new[] { 60, 63, 69, 70 }, model) >= 0;
            if (!isHaswell)
                names.AddRange(new[] { "ADX", "RDSEED" });
            bool hasSha = isZen || Array.IndexOf(new[] { 126, 140, 151, 154, 167, 183, 186, 191, 198 }, model) >= 0;
            if (hasSha)
                names.Add("SHA");
            return names;
        }
    }
}
