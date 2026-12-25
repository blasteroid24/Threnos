namespace Threnos.Game
{
    /// <summary>What a move of a fighter of stone hits with.</summary>
    internal enum StoneBlow
    {
        /// <summary>Flesh, as with everybody else.</summary>
        None,
        Hand,
        Shoulder,
        Boot,

        /// <summary>The floor sounds of it, whether it meets somebody or not.</summary>
        Stomp,
        Grab,
        Block,
        Boulder,
    }
}
