namespace Threnos.Combat
{
    /// <summary>What a move does besides its own hit.</summary>
    public enum MoveEffect
    {
        None,

        /// <summary>Ends behind the opponent.</summary>
        PassThrough,

        /// <summary>Sets off the opponent's marks, one after another.</summary>
        Detonate,

        /// <summary>Starts the fighter's finisher.</summary>
        Finisher,
    }
}
