using System;

namespace Threnos.Combat
{
    /// <summary>The training dummy: never moves, and counts what hits it. In practice, empty
    /// health fills up again when the combo ends, so there is always something to hit.</summary>
    public sealed class DummyState
    {
        public const int BodyRadius = 180;
        public const int Height = 1800;

        /// <summary>
        /// The dummy cannot be stunned, so a combo continues while hits land this close together. Replace this with
        /// real hit-stun when there is a dummy that reacts.
        /// </summary>
        public const int ComboGapTicks = 30;

        public const int MostHealth = 200;
        public const int MostMarks = 5;
        public const int MarkTicks = 6 * CombatClock.TicksPerSecond;

        private readonly bool _refills;
        private int _ticksSinceHit;
        private int _markTicksLeft;

        internal DummyState(GroundPosition position, bool refills)
        {
            _refills = refills;
            Position = position;
        }

        public GroundPosition Position { get; }
        public int Health { get; private set; }

        /// <summary>Beaten, and not about to fill up again.</summary>
        public bool IsDown => Health == 0 && !_refills;

        public int TotalDamage { get; private set; }
        public int ComboHits { get; private set; }
        public int ComboDamage { get; private set; }
        public int Marks { get; private set; }

        internal void Reset()
        {
            TotalDamage = 0;
            Health = MostHealth;
            ClearMarks();
            EndCombo();
        }

        internal void Tick()
        {
            if (_markTicksLeft > 0)
            {
                _markTicksLeft--;
                if (_markTicksLeft == 0) Marks = 0;
            }

            if (ComboHits == 0) return;

            _ticksSinceHit++;
            if (_ticksSinceHit > ComboGapTicks) EndCombo();
        }

        internal void TakeHit(int damage)
        {
            TotalDamage += damage;
            Health = Math.Max(0, Health - damage);
            ComboDamage += damage;
            ComboHits++;
            _ticksSinceHit = 0;
        }

        internal void AddMarks(int amount)
        {
            if (amount == 0) return;

            Marks = Math.Min(MostMarks, Marks + amount);
            _markTicksLeft = MarkTicks;
        }

        /// <summary>Restarts the countdown, so marks cannot fade while they are being set off.</summary>
        internal void HoldMarks() => _markTicksLeft = MarkTicks;

        internal void RemoveMark()
        {
            Marks--;
            _markTicksLeft = Marks > 0 ? MarkTicks : 0;
        }

        internal void ClearMarks()
        {
            Marks = 0;
            _markTicksLeft = 0;
        }

        private void EndCombo()
        {
            ComboHits = 0;
            ComboDamage = 0;
            _ticksSinceHit = 0;
            if (_refills && Health == 0) Health = MostHealth;
        }
    }
}
