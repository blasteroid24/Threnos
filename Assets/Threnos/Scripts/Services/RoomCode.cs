namespace Threnos.Services
{
    /// <summary>What the code of a room is made of.</summary>
    public static class RoomCode
    {
        public const int Length = 6;

        /// <summary>Unity's rooms use no others. There are no vowels, so no words, and nothing that looks like something else.</summary>
        public const string Letters = "6789BCDFGHJKLMNPQRTW";
    }
}
