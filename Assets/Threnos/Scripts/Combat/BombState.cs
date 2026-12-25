namespace Threnos.Combat
{
    /// <summary>Where a paper bomb is.</summary>
    public enum BombState
    {
        /// <summary>In its fighter's sleeve. The next one may still have to be folded.</summary>
        Away,
        Flying,

        /// <summary>It sticks to the opponent and goes wherever they go.</summary>
        Stuck,

        /// <summary>It met nobody and lies on the floor.</summary>
        Lying,
    }
}
