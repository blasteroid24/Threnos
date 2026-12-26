namespace Threnos.Combat
{
    /// <summary>The only source of chance in combat. The same seed always gives the same numbers, on every device.</summary>
    public sealed class SeededRandom
    {
        // Any value but 0, from which this generator never gets away.
        private const uint InsteadOfZero = 2463534242;

        private uint _state;

        public SeededRandom(int seed)
        {
            _state = seed == 0 ? InsteadOfZero : unchecked((uint)seed);
        }

        /// <returns>0 to <paramref name="limit"/> - 1.</returns>
        public int Next(int limit)
        {
            // Marsaglia's xorshift.
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (int)(_state % (uint)limit);
        }

        internal void SaveOrRestore(SavedMoment moment) =>
            _state = unchecked((uint)moment.Keep((int)_state, nameof(_state)));

        /// <param name="percent">0 is never, 100 is always.</param>
        public bool Chance(int percent) => Next(100) < percent;
    }
}
