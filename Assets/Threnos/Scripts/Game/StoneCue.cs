namespace Threnos.Game
{
    /// <summary>What a fighter of stone does on a tick that can be heard, apart from hitting somebody.</summary>
    internal enum StoneCue
    {
        None,

        /// <summary>The stone hand goes along the floor.</summary>
        Scrape,

        /// <summary>The boot comes down, and the floor cracks.</summary>
        Stomp,

        /// <summary>Two blocks break out of the floor.</summary>
        BlocksRise,

        /// <summary>A boulder is pulled out of the floor.</summary>
        BoulderPull,

        /// <summary>Dust falls in the silence of the finisher.</summary>
        Dust,

        /// <summary>The last stone of the arch comes down from above.</summary>
        KeystoneFalls,

        /// <summary>The arch comes down after it.</summary>
        ArchFalls,
    }
}
