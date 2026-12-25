namespace Threnos.Game
{
    /// <summary>What can be heard of Oriel's paper on one of her frames, whether it meets somebody or not.</summary>
    internal enum PaperCue
    {
        None,

        /// <summary>Sheets fold themselves to a bomb in her hand.</summary>
        BombFolds,

        /// <summary>Her hand goes out to pull a bomb open.</summary>
        BombPulled,

        /// <summary>The first fold of the blades.</summary>
        BladesFold,

        /// <summary>A blade is on its way.</summary>
        BladeFlies,

        /// <summary>In the finisher all copies open around the target.</summary>
        CopiesOpen,

        /// <summary>A copy has struck, and its sheets wrap the target.</summary>
        SheetsWrap,

        /// <summary>The wrapping closes to one packet.</summary>
        PacketCloses,

        /// <summary>The packet can hardly hold what is in it.</summary>
        PacketCracks,

        /// <summary>After the burst the target comes down.</summary>
        TargetCrashes,
    }
}
