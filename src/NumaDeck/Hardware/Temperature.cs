using System;

namespace NumaDeck
{
    /// <summary>
    /// Temperature of one device and from where on it is too hot.
    /// </summary>
    internal class Temperature
    {
        public double Celsius;

        /// <summary>Limit that the device itself declares; 0 if it does not say.</summary>
        public double Limit;

        /// <summary>Used when the device declares no limit.</summary>
        public double UsualLimit;

        /// <summary>How many degrees before the limit it already deserves attention.</summary>
        public double Margin;

        public bool IsHigh => Celsius >= (Limit > 0 ? Limit - Margin : UsualLimit);

        public string Text => Celsius.ToString("0") + " °C";

        /// <summary>Returns null for the values that devices without a sensor give.</summary>
        public static Temperature Create(double celsius, double limit, double usualLimit, double margin = 0)
        {
            const double Coldest = 1, Hottest = 150, LowestLimit = 30;
            if (celsius < Coldest || celsius > Hottest)
                return null;
            return new Temperature { Celsius = celsius, Limit = limit >= LowestLimit && limit <= Hottest ? limit : 0, UsualLimit = usualLimit,
                Margin = margin };
        }
    }
}
