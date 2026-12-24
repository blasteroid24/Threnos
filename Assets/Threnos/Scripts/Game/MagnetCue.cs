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

        /// <summary>She stamps, and current runs along the floor.</summary>
        Current,

        /// <summary>The magnets take hold.</summary>
        DrawIn,

        /// <summary>The plates pass before one of the strikes of the finisher.</summary>
        Circle,
    }
}
