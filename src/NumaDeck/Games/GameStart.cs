using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// A game that just opened and where it went.
    /// </summary>
    internal class GameStart
    {
        public string Name;

        /// <summary>0 or 1, or 2 for both.</summary>
        public int Cpu;

        public bool IsPlaced;

        /// <summary>Card attached to that processor, or null.</summary>
        public string Card;

        public string Title => IsPlaced ? T("{0} started", Name) : T("{0} started, but could not be moved", Name);

        public string Text => !IsPlaced ? T("Windows did not let it be pinned to CPU{0}. An anti-cheat may be blocking it.", Cpu)
            : Cpu == 2 ? T("Running on both CPUs, as its rule says.")
            : Card == null ? T("Running only on CPU{0}, as you chose for games.", Cpu)
            : T("Running only on CPU{0}, next to the {1}.", Cpu, Card);
    }
}
