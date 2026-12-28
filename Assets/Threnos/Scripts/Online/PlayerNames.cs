using System;

namespace Threnos.Online
{
    /// <summary>
    /// What players are called: two of our words and a number, such as "SILENT BELL 482". Nobody types a name, so no name can insult
    /// somebody. Devices tell each other only its place in here, so a changed game cannot send other words either.
    /// </summary>
    public static class PlayerNames
    {
        private const int Numbers = 1000;

        // A saved name is a place in these lists. So words may be exchanged, but none may be moved, added or taken away.
        private static readonly string[] Firsts =
        {
            "SILENT", "DROWNED", "BRONZE", "HOLLOW", "GILDED", "TIDAL", "ASHEN", "LUNAR",
            "COPPER", "VEILED", "DISTANT", "RESTLESS", "STORMY", "PATIENT", "WINTER", "MIDNIGHT",
            "SALTED", "ECHOING", "GOLDEN", "QUIET", "BURNING", "FROZEN", "WANDERING", "IRON",
            "VELVET", "HUMMING", "SUNKEN", "NIMBLE", "STEADY", "CORAL", "RINGING", "SILVER",
        };

        private static readonly string[] Seconds =
        {
            "BELL", "TIDE", "RAVEN", "LANTERN", "HARBOR", "CHORUS", "ANCHOR", "FALCON",
            "MOON", "HERON", "VERSE", "EMBER", "COMPASS", "TURBINE", "OTTER", "THUNDER",
            "FIDDLE", "GLACIER", "COMET", "DRUM", "WILLOW", "SPARROW", "BEACON", "CELLO",
            "RIDDLE", "MARBLE", "RIVER", "KITE", "ANVIL", "HARP", "PETREL", "SONG",
        };

        /// <summary>How many names there are.</summary>
        public static readonly int Count = Firsts.Length * Seconds.Length * Numbers;

        public static bool Has(int place) => place >= 0 && place < Count;

        public static string WordsFor(int place)
        {
            if (!Has(place)) throw new ArgumentOutOfRangeException(nameof(place), place, $"There are {Count} names.");

            var words = place / Numbers;
            return $"{Firsts[words / Seconds.Length]} {Seconds[words % Seconds.Length]} {place % Numbers:000}";
        }
    }
}
