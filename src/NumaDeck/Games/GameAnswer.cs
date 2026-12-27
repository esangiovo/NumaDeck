namespace NumaDeck
{
    /// <summary>
    /// What the user said about a game that was found.
    /// </summary>
    internal enum GameAnswer
    {
        /// <summary>Found, and the user was not told yet.</summary>
        New,

        /// <summary>The user was told and has not answered.</summary>
        Waiting,

        /// <summary>It is a game.</summary>
        Yes,

        /// <summary>It is an ordinary program.</summary>
        No
    }
}
