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

        /// <summary>One more than a move throws, because the last rock of a move can still fly when the next one starts.</summary>
        private readonly FlyingRock[] _rocks = new FlyingRock[MoveData.MostRocks + 1];

        /// <summary>Power on its way, in 60ths, because a tick charges less than one whole point.</summary>
        private int _charge;
        private int _ticksSinceHit;
        private int _markTicksLeft;
        private int _storeTicksLeft;

        internal FighterState(FighterData data, bool isDummy)
        {
            Data = data;
            IsDummy = isDummy;
            Buffer = new InputBuffer(data);
            _landed = new List<MoveData>(data.Moves.Count);
            for (var i = 0; i < _rocks.Length; i++) _rocks[i] = new FlyingRock();
            if (data.Bomb != null) Bomb = new PaperBomb(data.Bomb);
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

        /// <summary>How many frames right before this one were not shown yet. Usually 0, and -1 while the fight stands still, because then this
        /// one was shown before. Online, playing ticks again can leave out more. Only for the picture, so it is not saved.</summary>
        internal int FramesUnseen { get; set; }

        /// <summary>Which way the current or last sidestep goes.</summary>
        public bool SidestepsLeft { get; private set; }

        /// <summary>The line the current attack goes along. It is set when the attack starts, so a sidestep can dodge it.</summary>
        public GroundPosition Aim { get; private set; }

        /// <summary>The move that caused the current stun, catch or fall.</summary>
        public MoveData HitBy { get; private set; }

        /// <summary>How long the current stun lasts, or how long until a fighter stands again after a fall.</summary>
        public int StunTicks { get; private set; }

        /// <summary>Millimeters off the floor. 0 for everybody who was not launched.</summary>
        public int Height { get; private set; }

        /// <summary>Millimeters off the floor in a leap of this side's own. 0 for everybody who does not leap.</summary>
        public int LeapHeight => Action == FighterAction.Attack ? Move.Leap.HeightAt(Frame) : 0;

        /// <summary>Millimeters off the floor, whoever's doing it is.</summary>
        public int OffTheFloor => Height + LeapHeight;

        /// <summary>Millimeters a tick upward. Below 0 they are coming down.</summary>
        public int RiseSpeed { get; private set; }

        /// <summary>How often this side was hit since it left the floor, with the hit that launched it.</summary>
        public int AirHits { get; private set; }

        /// <summary>Whether this side lies there because it came down out of the air, and so met the floor on frame 0.</summary>
        public bool FellFromAir { get; private set; }

        /// <summary>False for a fighter who is on the floor to stay, or will be once it lands.</summary>
        public bool GetsUp { get; private set; }

        public int TotalDamage { get; private set; }

        /// <summary>The combo this side is taking.</summary>
        public int ComboHits { get; private set; }
        public int ComboDamage { get; private set; }

        /// <summary>Marks left on this side by the opponent.</summary>
        public int Marks { get; private set; }

        /// <summary>The damage of the strike this side keeps to give back. 0 means none.</summary>
        public int Stored { get; private set; }

        /// <summary>What the stone on this side can still take. 0 for everybody who wears none.</summary>
        public int ArmorLeft { get; private set; }

        /// <summary>How many parts of the stone have broken off.</summary>
        public int ArmorPartsLost => Data.Armor == null
            ? 0
            : Data.Armor.Parts - (ArmorLeft + Data.Armor.PartHealth - 1) / Data.Armor.PartHealth;

        /// <summary>Whether all the stone this side wore is gone.</summary>
        public bool IsBare => Data.Armor != null && ArmorLeft == 0;

        /// <summary>The rocks this side can throw. Only some of them, or none, are flying.</summary>
        public IReadOnlyList<FlyingRock> Rocks => _rocks;

        /// <summary>The paper bomb this side can throw, out or not. Null for everybody who throws none.</summary>
        public PaperBomb Bomb { get; }

        /// <summary>Whether this side has something out that one of its moves can use.</summary>
        public bool HasSomethingOut => Stored > 0 || (Bomb != null && Bomb.IsOut);

        /// <summary>What the current move gives back on top of its own damage.</summary>
        public int Returned { get; private set; }

        /// <summary>How far the lantern of the current move flies before it turns around.</summary>
        public int LanternRange { get; internal set; }

        /// <summary>Whether a lantern that met nobody is on its way back.</summary>
        public bool LanternComesHome => Action == FighterAction.Attack && !HasHit &&
            Frame > Move.Frames.Startup + Move.Frames.Active && LanternTicksLeft >= 0;

        /// <summary>Where the lantern is on its way back, or else the fighter.</summary>
        public GroundPosition LanternPlace => LanternComesHome
            ? Position.MovedAlong(Aim, LanternRange * LanternTicksLeft / Move.ReturnTicks)
            : Position;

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

        private int LanternTicksLeft => Move.Frames.Startup + Move.Frames.Active + Move.ReturnTicks - Frame;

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

        /// <summary>Millimeters a tick that lost stone adds to walking and dashing.</summary>
        internal int ExtraSpeed => Data.Armor == null ? 0 : ArmorPartsLost * Data.Armor.SpeedPerPart;

        /// <summary>The frame the current move started on: later than 1 for a strike without the weight of the stone.</summary>
        internal int FirstFrame { get; private set; }

        /// <summary>Nobody is grabbed out of a stun, so a grab is never part of a combo. Nor out of a leap: the hands close below.</summary>
        internal bool CanBeGrabbed => CanBeHit &&
            Action is not (FighterAction.HitStun or FighterAction.BlockStun or FighterAction.Airborne) && LeapHeight == 0;

        internal bool IsBlocking => Action is FighterAction.Guard or FighterAction.BlockStun;

        /// <summary>Whether a strike that meets this side now is caught instead.</summary>
        internal bool Catches(MoveData strike) => Action == FighterAction.Attack &&
            Move.Frames.PhaseAt(Frame) == MovePhase.Active && Move.Catches(strike);

        /// <summary>Whoever was beaten in the air only falls.</summary>
        internal bool CanBeHit => Action is not (FighterAction.Down or FighterAction.Caught) &&
            !(Action == FighterAction.Airborne && !GetsUp);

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
            ArmorLeft = Data.Armor?.Health ?? 0;
            DropRocks();
            Bomb?.Forget();
            Stand();
            _landed.Clear();
            EndCombo();
        }

        /// <summary>For sounds and effects that belong to one frame of an action: true once, also when that frame itself was never shown.</summary>
        public bool JustReached(int frame) => frame <= Frame && frame >= Frame - FramesUnseen;

        /// <summary>A new field that changes during a fight has to be added here. <c>SavedMomentTests</c> fails until it is.</summary>
        internal void SaveOrRestore(SavedMoment moment)
        {
            Position = moment.Keep(Position, nameof(Position));
            Next = moment.Keep(Next, nameof(Next));
            ClosesIn = moment.Keep(ClosesIn, nameof(ClosesIn));
            PushLeft = moment.Keep(PushLeft, nameof(PushLeft));
            Aim = moment.Keep(Aim, nameof(Aim));
            Health = moment.Keep(Health, nameof(Health));
            Power = moment.Keep(Power, nameof(Power));
            _charge = moment.Keep(_charge, nameof(_charge));
            Action = (FighterAction)moment.Keep((int)Action, nameof(Action));
            Move = moment.Keep(Move, Data, nameof(Move));
            Frame = moment.Keep(Frame, nameof(Frame));
            FirstFrame = moment.Keep(FirstFrame, nameof(FirstFrame));
            SidestepsLeft = moment.Keep(SidestepsLeft, nameof(SidestepsLeft));
            HasHit = moment.Keep(HasHit, nameof(HasHit));
            HasHitCleanly = moment.Keep(HasHitCleanly, nameof(HasHitCleanly));
            HitsDone = moment.Keep(HitsDone, nameof(HitsDone));
            NextHitFrame = moment.Keep(NextHitFrame, nameof(NextHitFrame));
            IsRepeating = moment.Keep(IsRepeating, nameof(IsRepeating));
            HasDashedInCombo = moment.Keep(HasDashedInCombo, nameof(HasDashedInCombo));
            CannotBeBeaten = moment.Keep(CannotBeBeaten, nameof(CannotBeBeaten));
            // Whatever hurts this side is a move of the other one.
            HitBy = moment.Keep(HitBy, Opponent.Data, nameof(HitBy));
            StunTicks = moment.Keep(StunTicks, nameof(StunTicks));
            Height = moment.Keep(Height, nameof(Height));
            RiseSpeed = moment.Keep(RiseSpeed, nameof(RiseSpeed));
            AirHits = moment.Keep(AirHits, nameof(AirHits));
            FellFromAir = moment.Keep(FellFromAir, nameof(FellFromAir));
            GetsUp = moment.Keep(GetsUp, nameof(GetsUp));
            TotalDamage = moment.Keep(TotalDamage, nameof(TotalDamage));
            ComboHits = moment.Keep(ComboHits, nameof(ComboHits));
            ComboDamage = moment.Keep(ComboDamage, nameof(ComboDamage));
            _ticksSinceHit = moment.Keep(_ticksSinceHit, nameof(_ticksSinceHit));
            Marks = moment.Keep(Marks, nameof(Marks));
            _markTicksLeft = moment.Keep(_markTicksLeft, nameof(_markTicksLeft));
            Detonator = moment.Keep(Detonator, Opponent.Data, nameof(Detonator));
            MarksBurst = moment.Keep(MarksBurst, nameof(MarksBurst));
            NextBurst = moment.Keep(NextBurst, nameof(NextBurst));
            Stored = moment.Keep(Stored, nameof(Stored));
            _storeTicksLeft = moment.Keep(_storeTicksLeft, nameof(_storeTicksLeft));
            Returned = moment.Keep(Returned, nameof(Returned));
            ArmorLeft = moment.Keep(ArmorLeft, nameof(ArmorLeft));
            LanternRange = moment.Keep(LanternRange, nameof(LanternRange));
            moment.Keep(_landed, Data, nameof(_landed));
            moment.Enter(nameof(Buffer));
            Buffer.SaveOrRestore(moment);
            moment.Leave();
            for (var i = 0; i < _rocks.Length; i++)
            {
                moment.Enter(nameof(FlyingRock));
                _rocks[i].SaveOrRestore(moment, Data);
                moment.Leave();
            }

            if (Bomb == null) return;

            moment.Enter(nameof(Bomb));
            Bomb.SaveOrRestore(moment, Data);
            moment.Leave();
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
            Height = 0;
            RiseSpeed = 0;
            AirHits = 0;
            FellFromAir = false;
        }

        internal void StartMove(MoveData move)
        {
            Action = FighterAction.Attack;
            Move = move;
            FirstFrame = 1 + (IsBare && move.IsStrike ? Data.Armor.BareHeadStart : 0);
            Frame = FirstFrame;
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

        /// <summary>The rocks of one move count as one strike of a combo, whatever the fighter does by the time they land.</summary>
        internal void RememberThrown(MoveData move, bool isNewCombo)
        {
            if (isNewCombo)
            {
                _landed.Clear();
                HasDashedInCombo = false;
            }

            if (!_landed.Contains(move)) _landed.Add(move);
        }

        internal void ThrowRock(int index)
        {
            foreach (var rock in _rocks)
            {
                if (rock.IsFlying) continue;
                rock.Throw(Move, index, Position, Aim);
                return;
            }
        }

        /// <summary>Whatever is still in the air falls down.</summary>
        internal void DropRocks()
        {
            foreach (var rock in _rocks) rock.Stop();
        }

        /// <param name="getUpAfter">Ticks until the fighter stands again. 0 means never.</param>
        internal void FallDown(MoveData hitBy, int getUpAfter)
        {
            StartReaction(FighterAction.Down, hitBy, getUpAfter);
            GetsUp = getUpAfter > 0;
        }

        /// <summary>Off the floor, or on with the flight after another hit. Whoever leaps is hit where they are.</summary>
        /// <param name="rise">Speed upward. Below 0 slams them down.</param>
        internal void Launch(MoveData hitBy, int rise)
        {
            var height = OffTheFloor;
            var airHits = AirHits;
            StartReaction(FighterAction.Airborne, hitBy, AirRules.TicksToLand(height, rise));
            GetsUp = true;
            Height = height;
            RiseSpeed = rise;
            AirHits = airHits + 1;
        }

        /// <summary>One tick of flight.</summary>
        /// <returns>Whether the floor came.</returns>
        internal bool Fly()
        {
            RiseSpeed -= AirRules.Gravity;
            Height = Math.Max(0, Height + RiseSpeed);
            return Height == 0;
        }

        /// <summary>Beaten in the air: they fall, and stay down.</summary>
        internal void GiveUpInTheAir() => GetsUp = false;

        /// <summary>The end of a flight.</summary>
        internal void MeetTheFloor()
        {
            FallDown(HitBy, GetsUp ? AirRules.DownTicks : 0);
            FellFromAir = true;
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
                : Action is not (
                    FighterAction.HitStun or FighterAction.Airborne or FighterAction.Caught or FighterAction.Down);
            if (isOver) EndCombo();
        }

        internal void LoseHealth(int amount) => Health = Math.Max(CannotBeBeaten ? 1 : 0, Health - amount);

        internal void Heal()
        {
            Health = Data.Health;
            ArmorLeft = Data.Armor?.Health ?? 0;
        }

        /// <summary>A clean hit. Stone takes its share first.</summary>
        /// <returns>What it cost in health.</returns>
        internal int TakeHit(int damage)
        {
            if (ArmorLeft > 0)
            {
                var taken = Math.Min(ArmorLeft, damage / Data.Armor.DamageShare);
                ArmorLeft -= taken;
                damage -= taken;
            }

            TotalDamage += damage;
            LoseHealth(damage);
            ComboDamage += damage;
            ComboHits++;
            _ticksSinceHit = 0;
            return damage;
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
