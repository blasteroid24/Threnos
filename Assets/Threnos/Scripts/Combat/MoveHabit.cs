using System;

namespace Threnos.Combat
{
    /// <summary>A move the computer opponent turns to in one kind of moment, like right after a hit.</summary>
    public sealed class MoveHabit
    {
        public const int Always = 100;

        /// <param name="move">The id of the move.</param>
        public MoveHabit(string move, int farthest, int chance)
        {
            if (string.IsNullOrEmpty(move)) throw new ArgumentException("A habit needs a move.", nameof(move));
            if (farthest < 1) throw new ArgumentOutOfRangeException(nameof(farthest));
            if (chance < 1 || chance > Always) throw new ArgumentOutOfRangeException(nameof(chance), chance, "Must be 1 to 100.");

            Move = move;
            Farthest = farthest;
            Chance = chance;
        }

        public string Move { get; }

        /// <summary>It is only tried when the target seems this near, in millimeters.</summary>
        public int Farthest { get; }

        /// <summary>In percent, each time the moment comes and there is power for it.</summary>
        public int Chance { get; }
    }
}
