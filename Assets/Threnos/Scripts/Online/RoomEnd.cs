namespace Threnos.Online
{
    /// <summary>Why a room cannot go on.</summary>
    public enum RoomEnd
    {
        None,

        /// <summary>The other one went away on purpose.</summary>
        OtherLeft,

        /// <summary>Nothing was heard for too long, or the connection was cut.</summary>
        LineLost,

        /// <summary>The two devices have another version of the game or of the fighters, so they could not have the same match.</summary>
        DifferentVersion,
    }
}
