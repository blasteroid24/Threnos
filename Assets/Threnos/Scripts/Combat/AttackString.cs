using System;
using System.Collections.Generic;

namespace Threnos.Combat
{
    /// <summary>A row of presses the computer opponent knows, or one move by its name.</summary>
    public sealed class AttackString
    {
        /// <param name="weightOnGuard">Null: the same as <paramref name="weight"/>.</param>
        public AttackString(
            IReadOnlyList<FighterButtons> presses, int farthest, int weight, int nearest = 0, int? weightOnGuard = null)
            : this(farthest, weight, nearest, weightOnGuard)
        {
            if (presses == null || presses.Count == 0) throw new ArgumentException("An attack needs a press.");
            foreach (var press in presses)
            {
                if ((press & FighterButtons.Attacks) == 0)
                    throw new ArgumentException($"'{press}' has no attack button.", nameof(presses));
            }

            Presses = presses;
        }

        /// <param name="move">The id of a move that starts by itself, not after a hit. Unlike a press, it is only tried when the button
        /// would really start this one.</param>
        public AttackString(string move, int farthest, int weight, int nearest = 0, int? weightOnGuard = null)
            : this(farthest, weight, nearest, weightOnGuard)
        {
            if (string.IsNullOrEmpty(move)) throw new ArgumentException("It needs a move.", nameof(move));

            Move = move;
            Presses = Array.Empty<FighterButtons>();
        }

        private AttackString(int farthest, int weight, int nearest, int? weightOnGuard)
        {
            if (nearest < 0) throw new ArgumentOutOfRangeException(nameof(nearest));
            if (farthest < 1 || farthest < nearest) throw new ArgumentOutOfRangeException(nameof(farthest));
            if (weight < 1) throw new ArgumentOutOfRangeException(nameof(weight));
            if (weightOnGuard < 1) throw new ArgumentOutOfRangeException(nameof(weightOnGuard));

            Nearest = nearest;
            Farthest = farthest;
            Weight = weight;
            WeightOnGuard = weightOnGuard ?? weight;
        }

        /// <summary>Null for a row of presses.</summary>
        public string Move { get; }

        /// <summary>One attack button for each step, with the direction held during it. The first one can come out of a dash
        /// forward. Empty for a move by its name.</summary>
        public IReadOnlyList<FighterButtons> Presses { get; }

        /// <summary>It is only tried when the target seems at least this far away, in millimeters.</summary>
        public int Nearest { get; }

        /// <summary>It is only tried when the target seems this near, in millimeters.</summary>
        public int Farthest { get; }

        /// <summary>How often it is picked, compared with the others in range.</summary>
        public int Weight { get; }

        /// <summary>The same while the player is seen holding back. A grab is worth more then.</summary>
        public int WeightOnGuard { get; }
    }
}
