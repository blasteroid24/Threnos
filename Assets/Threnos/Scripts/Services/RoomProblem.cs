namespace Threnos.Services
{
    /// <summary>Why no room could be opened or entered, as far as a player can do something about it.</summary>
    public enum RoomProblem
    {
        /// <summary>The device is not on the internet, or Unity's services do not answer.</summary>
        NoInternet,

        /// <summary>No room has this code. It was mistyped, or the friend has left.</summary>
        NoSuchRoom,

        /// <summary>Two are in there already.</summary>
        RoomIsFull,

        /// <summary>Too many tries in a short time.</summary>
        TooManyTries,

        /// <summary>Anything else. The log says what.</summary>
        Unknown,
    }
}
