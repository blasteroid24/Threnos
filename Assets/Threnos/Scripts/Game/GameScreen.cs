namespace Threnos.Game
{
    /// <summary>What the player is looking at. There is always exactly one.</summary>
    public enum GameScreen
    {
        Loading,
        Menu,
        Controls,
        Fight,
        Pause,
        Result,
        Settings,
        Credits,

        /// <summary>Opening a room for a friend, or typing the code of theirs.</summary>
        Friend,

        /// <summary>Together with a friend, or waiting for them.</summary>
        Room,
    }
}
