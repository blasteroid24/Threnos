namespace Threnos.Game
{
    /// <summary>What a fighter with magnets does on a tick that can be heard, apart from hitting somebody.</summary>
    internal enum MagnetCue
    {
        None,

        /// <summary>The iron plates fly out.</summary>
        PlatesLeave,

        /// <summary>They fly back, and clamp to her.</summary>
        PlatesComeHome,

        /// <summary>She springs off the floor.</summary>
        Leap,

        /// <summary>Both boots are on the floor, and current runs off along it.</summary>
        Current,

        /// <summary>The magnets take hold.</summary>
        DrawIn,

        /// <summary>The rails shoot her out.</summary>
        Launch,

        /// <summary>The plates pass before one of the strikes of the finisher.</summary>
        Circle,

        /// <summary>The finisher reaches the floor.</summary>
        Lightning,
    }
}
