namespace Threnos.Game
{
    /// <summary>What a clip means for the feet of a fighter who plants them.</summary>
    internal enum FootRule
    {
        /// <summary>The clip has them wherever it likes, as in a strike or a fall.</summary>
        Free,

        /// <summary>The clip lifts them by itself, and one that is down stays where it is on the floor.</summary>
        Steps,

        /// <summary>The clip never lifts them. One that is in the wrong place gets there with a small step.</summary>
        Stands,
    }
}
