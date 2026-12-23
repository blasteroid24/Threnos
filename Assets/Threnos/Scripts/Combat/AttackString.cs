using System;
using System.Collections.Generic;

namespace Threnos.Combat
{
    /// <summary>A row of presses the computer opponent knows.</summary>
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

            if (farthest < 1) throw new ArgumentOutOfRangeException(nameof(farthest));
            if (weight < 1) throw new ArgumentOutOfRangeException(nameof(weight));

            Presses = presses;
            Farthest = farthest;
            Weight = weight;
        }

        /// <summary>One attack button for each step, with the direction held during it.</summary>
        public IReadOnlyList<FighterButtons> Presses { get; }

        /// <summary>It is only tried when the target seems this near, in millimeters.</summary>
        public int Farthest { get; }

        /// <summary>How often it is picked, compared with the others in range.</summary>
        public int Weight { get; }
    }
}
