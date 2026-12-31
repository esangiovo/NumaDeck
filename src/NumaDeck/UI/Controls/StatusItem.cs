using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// One item of the status band. Level: 0 neutral, 1 good, 2 needs attention.
    /// </summary>
    internal class StatusItem
    {
        public string Label, Value, Tip;
        public int Level, TargetTab;

        /// <summary>When it opens the settings, which part of them.</summary>
        public SettingsTab Settings;

        /// <summary>Instead of a value: names side by side, each one on or off.</summary>
        public List<KeyValuePair<string, bool>> Switches;

        /// <summary>Width compared with an ordinary item.</summary>
        public double Weight = 1;
    }
}
