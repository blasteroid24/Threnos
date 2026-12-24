namespace Threnos.Game
{
    /// <summary>Where the opening of the app is. The steps follow each other in this order.</summary>
    internal enum IntroStep
    {
        /// <summary>The bell, its crack, and the name of the game.</summary>
        Name,

        /// <summary>Nothing to see. The fight's scene opens here, because that frame is long.</summary>
        Dark,

        /// <summary>Who made it. Stays as long as the game still loads.</summary>
        Studio,

        /// <summary>The menu appears behind it.</summary>
        Lifting,
        Over,
    }
}
