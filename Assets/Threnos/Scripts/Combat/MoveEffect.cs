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

        /// <summary>Needs a stored strike, spends it, and deals its damage on top of its own. It takes the place of another
        /// move on the same button.</summary>
        Return,

        /// <summary>Hits nobody. A strike that meets it while it is active is stored instead, and the attacker reels.</summary>
        Catch,

        /// <summary>Throws the lantern. If it meets nobody, it stays burning on the floor where it lands. Needs it at the hip.</summary>
        Cast,

        /// <summary>Pulls the planted lantern home, and hits whoever stands on its way. It takes the place of another move on the
        /// same button while the lantern is planted.</summary>
        Reel,

        /// <summary>Swings the lantern without letting go of it. Needs it at the hip.</summary>
        Lash,

        /// <summary>Hits all around the lantern, wherever it is.</summary>
        Flare,
    }
}
