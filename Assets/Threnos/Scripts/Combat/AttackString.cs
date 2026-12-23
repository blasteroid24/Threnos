using System;
using System.Collections.Generic;

namespace Threnos.Combat
{
    /// <summary>A row of presses the computer opponent knows, or one special.</summary>
    public sealed class AttackString
    {
        public AttackString(IReadOnlyList<FighterButtons> presses, int farthest, int weight)
        {
            if (presses == null || presses.Count == 0) throw new ArgumentException("An attack needs a press.");
            foreach (var press in presses)
            {
                if ((press & FighterButtons.Attacks) == 0)
                    throw new ArgumentException($"'{press}' has no attack button.", nameof(presses));
            }

            Presses = presses;
            (Farthest, Weight) = Checked(farthest, weight);
        }

        /// <param name="special">The id of a special that starts by itself, not after a hit.</param>
        public AttackString(string special, int farthest, int weight)
        {
            if (string.IsNullOrEmpty(special)) throw new ArgumentException("It needs a move.", nameof(special));

            Special = special;
            Presses = Array.Empty<FighterButtons>();
            (Farthest, Weight) = Checked(farthest, weight);
        }

        /// <summary>Null for a row of presses.</summary>
        public string Special { get; }

        /// <summary>One attack button for each step, with the direction held during it. The first one can come out of a dash
        /// forward. Empty for a special.</summary>
        public IReadOnlyList<FighterButtons> Presses { get; }

        /// <summary>It is only tried when the target seems this near, in millimeters.</summary>
        public int Farthest { get; }

        /// <summary>How often it is picked, compared with the others in range.</summary>
        public int Weight { get; }

        private static (int Farthest, int Weight) Checked(int farthest, int weight)
        {
            if (farthest < 1) throw new ArgumentOutOfRangeException(nameof(farthest));
            if (weight < 1) throw new ArgumentOutOfRangeException(nameof(weight));
            return (farthest, weight);
        }
    }
}
