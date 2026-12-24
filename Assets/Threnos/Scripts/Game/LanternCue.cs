namespace Threnos.Game
{
    /// <summary>What a lantern on a chain does on a tick that can be heard, apart from hitting somebody.</summary>
    internal enum LanternCue
    {
        None,

        /// <summary>It leaves the hand.</summary>
        Cast,

        /// <summary>It is swung low and all around.</summary>
        Lash,

        /// <summary>A stream of fire comes out of it.</summary>
        Breath,

        /// <summary>It met nobody and turns around.</summary>
        ComesHome,

        /// <summary>One of the swings of the finisher, or the blow that opens it.</summary>
        Swing,

        /// <summary>The chain goes around the target and holds.</summary>
        Wind,

        /// <summary>All the flames fly at the target.</summary>
        Rush,
    }
}
