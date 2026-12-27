namespace NumaDeck
{
    /// <summary>
    /// What puts a program at the top of the list on the map.
    /// </summary>
    internal enum ProgramOrder
    {
        /// <summary>Everything together: processor, graphics card and disk.</summary>
        Automatic,
        Cpu,
        Ram,
        Gpu
    }
}
