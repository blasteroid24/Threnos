using System;
using System.Collections.Generic;

namespace Threnos.Combat
{
    /// <summary>One side's condition at the current tick. Only the fight itself changes it.</summary>
    public sealed class FighterState
    {
        public const int MostMarks = 5;
        public const int MarkTicks = 6 * CombatClock.TicksPerSecond;

        /// <summary>The dummy cannot be stunned, so on it a combo continues while hits land this close together.</summary>
        public const int DummyComboGapTicks = 30;

        /// <summary>What this side has landed in the combo it is doing.</summary>
        private readonly List<MoveData> _landed;

        /// <summary>Power on its way, in 60ths, because a tick charges less than one whole point.</summary>
        private int _charge;
        private int _ticksSinceHit;
        private int _markTicksLeft;
        private int _storeTicksLeft;
        private GroundPosition _planted;

        internal FighterState(FighterData data, bool isDummy)
        {
            Data = data;
            IsDummy = isDummy;
            Buffer = new InputBuffer(data);
            _landed = new List<MoveData>(data.Moves.Count);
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

        /// <summary>The frame of the current attack, sidestep, dash, finisher, stun or fall, counted from 1. A stun and a fall start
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

        /// <summary>The damage of the strike this side keeps to give back. 0 means none.</summary>
        public int Stored { get; private set; }

        /// <summary>What the current move gives back on top of its own damage.</summary>
        public int Returned { get; private set; }

        /// <summary>How long the lantern still burns on the floor. 0 means it hangs at the hip.</summary>
        public int LanternTicksLeft { get; private set; }

        public bool LanternIsPlanted => LanternTicksLeft > 0;

        /// <summary>Where the lantern is: on the floor where it was planted, or with the fighter.</summary>
        public GroundPosition LanternPlace => LanternIsPlanted ? _planted : Position;

        /// <summary>A stored strike or a planted lantern changes which move a button starts.</summary>
        public bool IsSwitched => Stored > 0 || LanternIsPlanted;

        /// <summary>Whether the current move has met the opponent, blocked or not.</summary>
        public bool HasHit { get; internal set; }

        /// <summary>Whether it met them without a guard in between.</summary>
        public bool HasHitCleanly { get; private set; }

        /// <summary>How often the current move has hit already, and the first frame on which it can again.</summary>
        internal int HitsDone { get; private set; }
        internal int NextHitFrame { get; private set; }

        /// <summary>Whether the current move had landed in this combo before it started.</summary>
        internal bool IsRepeating { get; private set; }

        /// <summary>For practice: health never falls below 1, so nobody is beaten.</summary>
        internal bool CannotBeBeaten { get; set; }

        /// <summary>Whether this combo has already gone on with a dash.</summary>
        internal bool HasDashedInCombo { get; set; }

        internal InputBuffer Buffer { get; }

        /// <summary>Where this tick takes the fighter. Both sides decide before either one moves.</summary>
        internal GroundPosition Next { get; set; }

        /// <summary>Whether the fighter went toward the opponent this tick, and so gives way if there is no room.</summary>
        internal bool ClosesIn { get; set; }

        /// <summary>Millimeters still to slide away from the opponent. Below 0 is toward them.</summary>
        internal int PushLeft { get; set; }

        /// <summary>The move setting off the marks on this side, or null.</summary>
        internal MoveData Detonator { get; private set; }
        internal int MarksBurst { get; private set; }
        internal int NextBurst { get; set; }

        internal bool IsFree => !IsDummy &&
            Action is FighterAction.Idle or FighterAction.WalkForward or FighterAction.WalkBack or FighterAction.Guard;

        internal bool IsBlocking => Action is FighterAction.Guard or FighterAction.BlockStun;

        /// <summary>Whether a strike that meets this side now is caught instead.</summary>
        internal bool Catches(MoveData strike) => Action == FighterAction.Attack &&
            Move.Frames.PhaseAt(Frame) == MovePhase.Active && Move.Catches(strike);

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
            LoseStored();
            BringLanternHome();
            Stand();
            _landed.Clear();
            EndCombo();
        }

        internal void Stand()
        {
            Action = FighterAction.Idle;
            Move = null;
            Frame = 0;
            HasHit = false;
            HasHitCleanly = false;
            HitsDone = 0;
            NextHitFrame = 0;
            Returned = 0;
            Buffer.EndStun();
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
            HasHitCleanly = false;
            HitsDone = 0;
            NextHitFrame = 0;
            Returned = 0;
            if (move.Effect == MoveEffect.Return)
            {
                Returned = Stored;
                LoseStored();
            }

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

        internal void StartDash(bool forward)
        {
            Stand();
            Action = forward ? FighterAction.DashForward : FighterAction.DashBack;
            Frame = 1;
        }

        /// <summary>The finisher's own frames start on the next tick.</summary>
        internal void StartFinisher()
        {
            Action = FighterAction.Finisher;
            Frame = 0;
            PushLeft = 0;
            BringLanternHome();
        }

        /// <param name="action">A stun, or being caught.</param>
        internal void StartReaction(FighterAction action, MoveData hitBy, int ticks)
        {
            Stand();
            Action = action;
            HitBy = hitBy;
            StunTicks = ticks;
            Buffer.StartStun();
        }

        /// <param name="move">Given, because after a trade the side is already reeling and has no move any more.</param>
        internal void CountHit(MoveData move)
        {
            HasHit = true;
            HitsDone++;
            NextHitFrame = Frame + move.HitGap;
        }

        /// <summary>Whether the move has met the opponent as often as it can.</summary>
        internal bool HasFinished(MoveData move) => HitsDone >= move.Hits;

        internal bool HasLanded(MoveData move) => _landed.Contains(move);

        /// <returns>Whether the move had landed in this combo before. The hits of one move count as one.</returns>
        internal bool RememberLanded(MoveData move, bool isNewCombo)
        {
            var isFirstHit = !HasHitCleanly;
            HasHitCleanly = true;
            if (isNewCombo)
            {
                _landed.Clear();
                HasDashedInCombo = false;
            }

            if (!isFirstHit && !isNewCombo) return IsRepeating;

            IsRepeating = _landed.Contains(move);
            if (!IsRepeating) _landed.Add(move);
            return IsRepeating;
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

        internal void LoseHealth(int amount) => Health = Math.Max(CannotBeBeaten ? 1 : 0, Health - amount);

        internal void Heal() => Health = Data.Health;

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

        /// <summary>Keeps a strike, unless a stronger one is held already. Either way the time for it starts anew.</summary>
        internal void Store(int damage)
        {
            Stored = Math.Max(Stored, Math.Min(Data.Store.Most, damage));
            _storeTicksLeft = Data.Store.Ticks;
        }

        internal void LoseStored()
        {
            Stored = 0;
            _storeTicksLeft = 0;
        }

        /// <returns>Whether a stored strike has faded on this tick.</returns>
        internal bool FadeStored()
        {
            if (_storeTicksLeft == 0) return false;

            _storeTicksLeft--;
            if (_storeTicksLeft > 0) return false;

            Stored = 0;
            return true;
        }

        internal void PlantLantern(GroundPosition place)
        {
            _planted = place;
            LanternTicksLeft = Data.Lantern.Ticks;
        }

        internal void BringLanternHome() => LanternTicksLeft = 0;

        /// <summary>One tick less to burn on the floor. It does not go out in the middle of being pulled home.</summary>
        internal void BurnLantern()
        {
            if (LanternIsPlanted && Move?.Effect != MoveEffect.Reel) LanternTicksLeft--;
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
