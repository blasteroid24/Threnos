using System;

namespace Threnos.Combat
{
    /// <summary>One side's condition at the current tick. Only the fight itself changes it.</summary>
    public sealed class FighterState
    {
        public const int MostMarks = 5;
        public const int MarkTicks = 6 * CombatClock.TicksPerSecond;

        /// <summary>The dummy cannot be stunned, so on it a combo continues while hits land this close together.</summary>
        public const int DummyComboGapTicks = 30;

        /// <summary>Power on its way, in 60ths, because a tick charges less than one whole point.</summary>
        private int _charge;
        private int _ticksSinceHit;
        private int _markTicksLeft;

        internal FighterState(FighterData data, bool isDummy)
        {
            Data = data;
            IsDummy = isDummy;
            Buffer = new InputBuffer(data);
        }

        public FighterData Data { get; }

        /// <summary>The practice dummy never moves, acts or flinches. Empty health fills up again when the combo ends, so
        /// there is always something to hit.</summary>
        public bool IsDummy { get; }

        public FighterState Opponent { get; internal set; }
        public GroundPosition Position { get; internal set; }
        public int Health { get; private set; }
        public int Power { get; private set; }
        public FighterAction Action { get; internal set; }

        /// <summary>The move in progress, or null.</summary>
        public MoveData Move { get; private set; }

        /// <summary>The frame of the current attack, sidestep, finisher, stun or fall, counted from 1. A stun and a fall start
        /// at 0, on the tick of the hit.</summary>
        public int Frame { get; internal set; }

        /// <summary>Which way the current or last sidestep goes.</summary>
        public bool SidestepsLeft { get; private set; }

        /// <summary>The line the current attack goes along. It is set when the attack starts, so a sidestep can dodge it.</summary>
        public GroundPosition Aim { get; private set; }

        /// <summary>The move that caused the current stun, catch or fall.</summary>
        public MoveData HitBy { get; private set; }

        /// <summary>How long the current stun lasts, or how long until a fighter stands again after a fall.</summary>
        public int StunTicks { get; private set; }

        /// <summary>False for a fighter who is on the floor to stay.</summary>
        public bool GetsUp { get; private set; }

        public int TotalDamage { get; private set; }

        /// <summary>The combo this side is taking.</summary>
        public int ComboHits { get; private set; }
        public int ComboDamage { get; private set; }

        /// <summary>Marks left on this side by the opponent.</summary>
        public int Marks { get; private set; }

        public bool HasHit { get; internal set; }

        internal InputBuffer Buffer { get; }

        /// <summary>Where this tick takes the fighter. Both sides decide before either one moves.</summary>
        internal GroundPosition Next { get; set; }

        /// <summary>Whether the fighter went toward the opponent this tick, and so gives way if there is no room.</summary>
        internal bool ClosesIn { get; set; }

        /// <summary>Millimeters still to slide away from the opponent.</summary>
        internal int PushLeft { get; set; }

        /// <summary>The move setting off the marks on this side, or null.</summary>
        internal MoveData Detonator { get; private set; }
        internal int MarksBurst { get; private set; }
        internal int NextBurst { get; set; }

        internal bool IsFree => !IsDummy &&
            Action is FighterAction.Idle or FighterAction.WalkForward or FighterAction.WalkBack or FighterAction.Guard;

        internal bool IsBlocking => Action is FighterAction.Guard or FighterAction.BlockStun;

        internal bool CanBeHit => Action is not (FighterAction.Down or FighterAction.Caught);

        internal void Reset(GroundPosition position)
        {
            Position = position;
            Next = position;
            Health = Data.Health;
            Power = 0;
            _charge = 0;
            TotalDamage = 0;
            Buffer.ClearAll();
            ClearMarks();
            Stand();
            EndCombo();
        }

        internal void Stand()
        {
            Action = FighterAction.Idle;
            Move = null;
            Frame = 0;
            HasHit = false;
            HitBy = null;
            StunTicks = 0;
            GetsUp = false;
            PushLeft = 0;
        }

        internal void StartMove(MoveData move)
        {
            Action = FighterAction.Attack;
            Move = move;
            Frame = 1;
            HasHit = false;
            FaceOpponent();
        }

        internal void FaceOpponent() => Aim = Position.To(Opponent.Position);

        internal void StartSidestep(bool left)
        {
            Stand();
            SidestepsLeft = left;
            Action = FighterAction.Sidestep;
            Frame = 1;
        }

        /// <summary>The finisher's own frames start on the next tick.</summary>
        internal void StartFinisher()
        {
            Action = FighterAction.Finisher;
            Frame = 0;
            PushLeft = 0;
        }

        /// <param name="action">A stun, or being caught.</param>
        internal void StartReaction(FighterAction action, MoveData hitBy, int ticks)
        {
            Stand();
            Action = action;
            HitBy = hitBy;
            StunTicks = ticks;
        }

        /// <param name="getUpAfter">Ticks until the fighter stands again. 0 means never.</param>
        internal void FallDown(MoveData hitBy, int getUpAfter)
        {
            StartReaction(FighterAction.Down, hitBy, getUpAfter);
            GetsUp = getUpAfter > 0;
        }

        internal void SpendPower(int amount) => Power -= amount;

        internal void AddPower(int amount) => Power = Math.Min(Data.MaxPower, Power + amount);

        /// <summary>One tick of everything that runs by itself: power, fading marks and the combo's end.</summary>
        internal void PassTime()
        {
            ChargePower();

            if (_markTicksLeft > 0)
            {
                _markTicksLeft--;
                if (_markTicksLeft == 0) Marks = 0;
            }

            if (ComboHits == 0) return;

            _ticksSinceHit++;
            var isOver = IsDummy
                ? _ticksSinceHit > DummyComboGapTicks
                : Action is not (FighterAction.HitStun or FighterAction.Caught or FighterAction.Down);
            if (isOver) EndCombo();
        }

        internal void LoseHealth(int amount) => Health = Math.Max(0, Health - amount);

        internal void TakeHit(int damage)
        {
            TotalDamage += damage;
            LoseHealth(damage);
            ComboDamage += damage;
            ComboHits++;
            _ticksSinceHit = 0;
        }

        /// <summary>What comes through a guard. It never takes the last point of health.</summary>
        /// <returns>The damage really done.</returns>
        internal int TakeBlockedHit(int damage)
        {
            damage = Math.Min(damage, Health - 1);
            TotalDamage += damage;
            LoseHealth(damage);
            return damage;
        }

        internal void AddMarks(int amount)
        {
            if (amount == 0) return;

            Marks = Math.Min(MostMarks, Marks + amount);
            _markTicksLeft = MarkTicks;
        }

        /// <summary>Starts the row of bursts, and the marks' countdown again, so they cannot fade during it.</summary>
        internal void SetOffMarks(MoveData detonator, int firstBurst)
        {
            Detonator = detonator;
            MarksBurst = 0;
            NextBurst = firstBurst;
            _markTicksLeft = MarkTicks;
        }

        internal void BurstMark()
        {
            Marks--;
            MarksBurst++;
            _markTicksLeft = Marks > 0 ? MarkTicks : 0;
            if (Marks == 0) Detonator = null;
        }

        internal void ClearMarks()
        {
            Marks = 0;
            _markTicksLeft = 0;
            Detonator = null;
        }

        private void ChargePower()
        {
            _charge = Power < Data.MaxPower ? _charge + Data.PowerPerSecond : 0;
            AddPower(_charge / CombatClock.TicksPerSecond);
            _charge %= CombatClock.TicksPerSecond;
        }

        private void EndCombo()
        {
            ComboHits = 0;
            ComboDamage = 0;
            _ticksSinceHit = 0;
            if (IsDummy && Health == 0) Health = Data.Health;
        }
    }
}
