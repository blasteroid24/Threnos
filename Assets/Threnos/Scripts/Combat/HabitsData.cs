using System;
using System.Collections.Generic;

namespace Threnos.Combat
{
    /// <summary>What the computer opponent likes to do with one fighter. How well it does it is <see cref="MindData"/>.</summary>
    public sealed class HabitsData
    {
        /// <param name="fighter">The id of the fighter these are for.</param>
        public HabitsData(
            string fighter, int dashChance, IReadOnlyList<RangeHabits> ranges, IReadOnlyList<AttackString> attacks,
            IReadOnlyList<MoveHabit> afterHit = null, IReadOnlyList<MoveHabit> whenAttacked = null)
        {
            if (dashChance < 0 || dashChance > 100) throw new ArgumentOutOfRangeException(nameof(dashChance), dashChance, "Must be 0 to 100.");
            if (ranges == null || ranges.Count == 0) throw new ArgumentException("The opponent has no habits.");
            if (attacks == null || attacks.Count == 0) throw new ArgumentException("The opponent has no attacks.");
            for (var i = 1; i < ranges.Count; i++)
            {
                if (ranges[i].Farthest <= ranges[i - 1].Farthest)
                    throw new ArgumentException("Ranges must go from near to far.");
            }

            Fighter = fighter;
            DashChance = dashChance;
            Ranges = ranges;
            Attacks = attacks;
            AfterHit = afterHit ?? Array.Empty<MoveHabit>();
            WhenAttacked = whenAttacked ?? Array.Empty<MoveHabit>();
        }

        public string Fighter { get; }

        /// <summary>For covering ground with a dash when it wants to come closer or get away, instead of walking. In percent.</summary>
        public int DashChance { get; }

        /// <summary>From near to far. The last one also holds beyond its distance.</summary>
        public IReadOnlyList<RangeHabits> Ranges { get; }

        /// <summary>What it starts by itself.</summary>
        public IReadOnlyList<AttackString> Attacks { get; }

        /// <summary>What a strike that hit can turn into. The first one that fits is tried first.</summary>
        public IReadOnlyList<MoveHabit> AfterHit { get; }

        /// <summary>What it answers an attack with that it sees coming, instead of a guard.</summary>
        public IReadOnlyList<MoveHabit> WhenAttacked { get; }

        /// <summary>Stops a file that names a move its fighter does not have. Otherwise that habit would just never show.</summary>
        internal void CheckAgainst(FighterData fighter)
        {
            for (var i = 0; i < Attacks.Count; i++)
                if (Attacks[i].Move != null) Check(fighter, Attacks[i].Move);
            for (var i = 0; i < AfterHit.Count; i++) Check(fighter, AfterHit[i].Move);
            for (var i = 0; i < WhenAttacked.Count; i++) Check(fighter, WhenAttacked[i].Move);
        }

        private void Check(FighterData fighter, string move)
        {
            if (fighter.FindMove(move) == null)
                throw new ArgumentException($"The habits of '{Fighter}' name the move '{move}', which {fighter.Id} does not have.");
        }
    }
}
