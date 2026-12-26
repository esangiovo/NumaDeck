using System.Drawing;

namespace NumaDeck
{
    /// <summary>
    /// One card of <see cref="UsageCards"/>: a name, a bar and what it means.
    /// </summary>
    internal class UsageCard
    {
        public string Title, Value, Detail;

        /// <summary>Second line of details, only in the vertical form.</summary>
        public string Note = "";

        /// <summary>From 0 to 100; negative hides the bar.</summary>
        public double Percent = -1;

        /// <summary>Color of the bar. By default it warns when the space runs out.</summary>
        public Color? Color;
    }
}
