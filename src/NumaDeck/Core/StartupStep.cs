namespace NumaDeck
{
    internal enum StepState
    {
        Waiting,
        Running,
        Good,
        Attention
    }

    /// <summary>
    /// One line of the opening screen.
    /// </summary>
    internal class StartupStep
    {
        public string Name, Detail = "";
        public volatile StepState State;

        public StartupStep(string name)
        {
            Name = name;
        }
    }
}
