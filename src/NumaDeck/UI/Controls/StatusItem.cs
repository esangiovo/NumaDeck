
namespace NumaDeck
{
    /// <summary>
    /// One item of the status band. Level: 0 neutral, 1 good, 2 needs attention.
    /// </summary>
    internal class StatusItem
    {
        public string Label, Value, Tip;
        public int Level, TargetTab;
    }
}
