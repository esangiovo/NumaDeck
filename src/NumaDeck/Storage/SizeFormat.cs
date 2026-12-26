namespace NumaDeck
{
    /// <summary>
    /// Writes sizes for people: 1.23 MB, 45.6 GB, 789 KB.
    /// </summary>
    internal static class SizeFormat
    {
        private static readonly string[] Units = { "B", "KB", "MB", "GB", "TB", "PB" };

        public static string Format(long bytes)
        {
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < Units.Length - 1)
            {
                value /= 1024;
                unit++;
            }

            string format = unit == 0 || value >= 100 ? "0" : value >= 10 ? "0.0" : "0.00";
            return value.ToString(format) + " " + Units[unit];
        }

        public static string Count(long count) => count.ToString("N0");

        /// <summary>Percent with one decimal place; small shares never look like zero.</summary>
        public static string Percent(double percent) => percent >= 0.1 || percent <= 0 ? percent.ToString("0.0") + "%" : "< " + 0.1 + "%";
    }
}
