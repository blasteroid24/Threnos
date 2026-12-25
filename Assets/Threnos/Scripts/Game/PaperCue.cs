namespace Threnos.Game
{
    /// <summary>What a fighter with a paper decoy does on a tick that can be heard, apart from hitting somebody.</summary>
    internal enum PaperCue
    {
        None,

        /// <summary>Both sheets begin to shut, to trade places.</summary>
        Swap,

        /// <summary>The first fold of the blades.</summary>
        BladesFold,

        /// <summary>A blade is on its way.</summary>
        BladeFlies,

        /// <summary>A copy opens in the finisher.</summary>
        CopyOpens,

        /// <summary>A copy has struck, and crumples.</summary>
        CopyCrumples,

        /// <summary>In the silence the crumpled sheets lift off the floor.</summary>
        SheetsGather,

        /// <summary>After the end of the finisher, what is left of them comes down.</summary>
        SheetsFall,
    }
}
