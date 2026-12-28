using System;

namespace Threnos.Game
{
    /// <summary>Draws whom the player meets next: anybody, themselves too, but never the same one twice in a row.</summary>
    internal sealed class OpponentDraw
    {
        private readonly Random _random;
        private readonly int _count;
        private int _last = -1;

        /// <param name="count">How many fighters there are, at least two.</param>
        public OpponentDraw(int count, int seed)
        {
            if (count < 2) throw new ArgumentOutOfRangeException(nameof(count), count, "There is nobody else to draw.");

            _count = count;
            _random = new Random(seed);
        }

        public int Next()
        {
            // Without the last one there is one less, and everybody after them moves up a place.
            var next = _random.Next(_last < 0 ? _count : _count - 1);
            if (_last >= 0 && next >= _last) next++;
            return _last = next;
        }
    }
}
