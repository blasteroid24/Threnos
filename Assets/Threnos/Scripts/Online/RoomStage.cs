namespace Threnos.Online
{
    /// <summary>What one of the two in a room is doing. Sent as a number, so new ones go to the end.</summary>
    public enum RoomStage
    {
        /// <summary>Choosing a fighter, or doing nothing.</summary>
        Choosing,

        /// <summary>Wants to fight, or fight again.</summary>
        Ready,

        /// <summary>It was decided who fights where. The device is loading it.</summary>
        Preparing,

        /// <summary>Everything is loaded. Waits for the other device.</summary>
        Prepared,

        /// <summary>The match runs, or is over and still on the screen.</summary>
        Playing,
    }
}
