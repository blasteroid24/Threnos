using System;

namespace Threnos.Combat
{
    /// <summary>What one side has done in the whole match, over all its rounds. For the page with the result; it decides nothing.</summary>
    public sealed class SideTally
    {
        /// <summary>The most hits in a row without the opponent getting away.</summary>
        public int LongestCombo { get; private set; }

        /// <summary>What the opponent has lost to this side, also through a guard.</summary>
        public int Damage { get; private set; }

        /// <summary>How many hits of the opponent met this side's guard.</summary>
        public int HitsGuarded { get; private set; }

        internal void Clear() => (LongestCombo, Damage, HitsGuarded) = (0, 0, 0);

        internal void SaveOrRestore(SavedMoment moment)
        {
            LongestCombo = moment.Keep(LongestCombo, nameof(LongestCombo));
            Damage = moment.Keep(Damage, nameof(Damage));
            HitsGuarded = moment.Keep(HitsGuarded, nameof(HitsGuarded));
        }

        /// <summary>Call once after each tick of a round.</summary>
        internal void Count(FighterState side, Fight fight)
        {
            LongestCombo = Math.Max(LongestCombo, side.Opponent.ComboHits);
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var happened = fight.Events[i];
                if (happened.Kind == CombatEventKind.HitBlocked && happened.By == side.Opponent) HitsGuarded++;
                if (happened.By == side && TakesHealth(happened.Kind)) Damage += happened.Damage;
            }
        }

        private static bool TakesHealth(CombatEventKind kind) => kind is CombatEventKind.HitLanded or CombatEventKind.HitBlocked
            or CombatEventKind.MarkBurst or CombatEventKind.FinisherStrike or CombatEventKind.FinisherBurst;
    }
}
