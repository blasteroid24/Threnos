namespace Threnos.Combat
{
    /// <summary>The direction that must be held for a button to start a move.</summary>
    public enum MoveDirection
    {
        /// <summary>Used when no move asks for the held direction.</summary>
        Any,
        Forward,
        Down,

        /// <summary>Never starts by itself; only follows the move that chains to it.</summary>
        ChainOnly,

        /// <summary>Started out of a dash forward, whatever direction is held.</summary>
        Dash,

        /// <summary>Started by its own row of presses, for example forward, Light, forward, Light.</summary>
        Command,
    }
}
