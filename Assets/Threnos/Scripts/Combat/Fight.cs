using System;
using System.Collections.Generic;

namespace Threnos.Combat
{
    /// <summary>
    /// Two sides against each other. Call <see cref="Tick(in FighterInput, in FighterInput)"/> 60 times a second; the same
    /// inputs always give the same fight. Both sides decide and move first and strike after that, so neither one has an
    /// advantage: when both hit on the same tick, both are hit.
    /// </summary>
    public sealed class Fight
    {
        /// <summary>From the dummy, in practice.</summary>
        public const int StartDistance = 1600;
        public const int FarthestDistance = 5000;

        public const int DuelStartDistance = 2200;

        /// <summary>How far from the middle of the arena two fighters can go. The camera has to stay in front of the
        /// arena's walls.</summary>
        public const int ArenaRadius = 2800;

        public const int MarkBurstGap = 3;

        /// <summary>The freeze of the first mark that bursts. Each one after it takes a tick longer.</summary>
        public const int MarkBurstHitStop = 2;
        public const int FinisherHitStop = 14;

        /// <summary>The hit that ends a round, whatever it was.</summary>
        public const int KnockoutHitStop = 24;

        /// <summary>After it the fight runs at half speed for this many of its own ticks.</summary>
        public const int KnockoutSlowTicks = 20;

        /// <summary>How far past the closest distance a pass-through move ends.</summary>
        private const int PassThroughRoom = 250;

        /// <summary>A slide covers this share of what is left each tick, so it starts fast and dies out.</summary>
        private const int SlideShare = 4;

        /// <summary>Whoever holds back this close to the lantern's way already guards.</summary>
        private const int LanternCaution = 400;

        private const int StrikeRank = 1;

        /// <summary>A guarded hit pushes this many times less.</summary>
        internal const int BlockedPushShare = 2;

        /// <summary>Whoever holds back this near to where a bomb reaches already guards.</summary>
        private const int BombCaution = 200;

        private readonly List<CombatEvent> _events = new List<CombatEvent>(8);
        private readonly int _closestDistance;

        /// <summary>Somebody's turn has to come first in every step of a tick. Two devices need the same order, whoever sits at them.</summary>
        private readonly FighterState _first;
        private readonly FighterState _second;
        private readonly int _radius;
        private readonly bool _isDuel;
        private int _slowTicksLeft;
        private bool _waits;

        private Fight(FighterData fighter, FighterData opponent, bool isDuel, bool isSecond = false)
        {
            if (fighter == null) throw new ArgumentNullException(nameof(fighter));
            if (opponent == null) throw new ArgumentNullException(nameof(opponent));

            Fighter = new FighterState(fighter, isDummy: false);
            Opponent = new FighterState(opponent, isDummy: !isDuel);
            Fighter.Opponent = Opponent;
            Opponent.Opponent = Fighter;
            _first = isSecond ? Opponent : Fighter;
            _second = isSecond ? Fighter : Opponent;
            _isDuel = isDuel;
            _radius = isDuel ? ArenaRadius : FarthestDistance;
            _closestDistance = fighter.Movement.BodyRadius + opponent.Movement.BodyRadius;
            Reset();
        }

        /// <summary>The player's side. Between two people, each device has its own player here.</summary>
        public FighterState Fighter { get; }

        public FighterState Opponent { get; }

        /// <summary>Ticks left in the freeze after a hit.</summary>
        public int HitStop { get; private set; }

        /// <summary>Whether the last tick took the fight on, instead of being part of a freeze or of slow motion.</summary>
        public bool HasAdvanced { get; private set; }

        /// <summary>For sounds and effects that belong to one frame: whether there is one that was not shown yet. The same as
        /// <see cref="HasAdvanced"/> unless ticks were played again.</summary>
        public bool HasNewFrames => Fighter.FramesUnseen >= 0 || Opponent.FramesUnseen >= 0;

        /// <summary>Whether the last tick was one of slow motion: every second one takes the fight on, the others wait.</summary>
        public bool IsSlow { get; private set; }

        /// <summary>
        /// What happened on the last tick. The list is reused, so read it before the next tick. Read it by index:
        /// <c>foreach</c> over this interface allocates memory every tick.
        /// </summary>
        public IReadOnlyList<CombatEvent> Events => _events;

        public int Distance => Fighter.Position.DistanceTo(Opponent.Position);

        /// <summary>Whether either side's finisher is running.</summary>
        public bool IsInFinisher =>
            Fighter.Action == FighterAction.Finisher || Opponent.Action == FighterAction.Finisher;

        /// <summary>Whether either side is in the middle of a move, or a paper bomb is still out.</summary>
        public bool IsInMove => IsMoving(Fighter) || IsMoving(Opponent);

        /// <summary>Endless, against a dummy that never moves and cannot lose.</summary>
        public static Fight Practice(FighterData fighter) => new Fight(fighter, FighterData.Dummy, isDuel: false);

        /// <summary>Two real fighters. Empty health means defeat.</summary>
        public static Fight Duel(FighterData fighter, FighterData opponent) => Duel(fighter, opponent, isSecond: false);

        /// <param name="isSecond">Whether the opponent is the first in the order of play, as on one of the two devices of an online
        /// match. The fight is the same one then, only seen from the other side.</param>
        public static Fight Duel(FighterData fighter, FighterData opponent, bool isSecond) =>
            new Fight(fighter, opponent, isDuel: true, isSecond);

        public void Reset()
        {
            _events.Clear();
            HitStop = 0;
            HasAdvanced = false;
            Fighter.FramesUnseen = Opponent.FramesUnseen = -1;
            IsSlow = false;
            _slowTicksLeft = 0;
            _waits = false;
            if (_isDuel)
            {
                _first.Reset(new GroundPosition(-DuelStartDistance / 2, 0));
                _second.Reset(new GroundPosition(DuelStartDistance / 2, 0));
            }
            else
            {
                Fighter.Reset(new GroundPosition(-StartDistance, 0));
                Opponent.Reset(new GroundPosition(0, 0));
            }
        }

        public void FillPower() => Fighter.AddPower(Fighter.Data.MaxPower);

        public void FillPowerOfBoth()
        {
            FillPower();
            Opponent.AddPower(Opponent.Data.MaxPower);
        }

        public void HurtFighter(int amount)
        {
            Fighter.LoseHealth(amount);
            FallIfBeaten(Fighter, null);
        }

        public void ClearMarks()
        {
            Fighter.ClearMarks();
            Opponent.ClearMarks();
        }

        /// <summary>The events are not part of it: they only tell about the last tick that was played, so there are none after going back.</summary>
        internal void SaveOrRestore(SavedMoment moment)
        {
            if (moment.IsRestoring) _events.Clear();
            HitStop = moment.Keep(HitStop, nameof(HitStop));
            HasAdvanced = moment.Keep(HasAdvanced, nameof(HasAdvanced));
            IsSlow = moment.Keep(IsSlow, nameof(IsSlow));
            _slowTicksLeft = moment.Keep(_slowTicksLeft, nameof(_slowTicksLeft));
            _waits = moment.Keep(_waits, nameof(_waits));
            moment.Enter("First");
            _first.SaveOrRestore(moment);
            moment.Leave();
            moment.Enter("Second");
            _second.SaveOrRestore(moment);
            moment.Leave();
        }

        /// <summary>For online play: what still has to be shown, after ticks were played again.</summary>
        internal void ReportInstead(List<CombatEvent> events)
        {
            _events.Clear();
            _events.AddRange(events);
        }

        /// <summary>For practice: nobody can be beaten.</summary>
        internal void SetEndless(bool isEndless)
        {
            Fighter.CannotBeBeaten = isEndless;
            Opponent.CannotBeBeaten = isEndless;
        }

        internal void ForgetPresses()
        {
            Fighter.Buffer.ClearAll();
            Opponent.Buffer.ClearAll();
        }

        /// <summary>After a round: no more moves, and no marks left over unless they are being set off.</summary>
        internal void Settle()
        {
            ForgetPresses();
            DropRocks();
            LoseBombs();
            if (Fighter.Detonator == null) Fighter.ClearMarks();
            if (Opponent.Detonator == null) Opponent.ClearMarks();
        }

        private static bool IsMoving(FighterState side) =>
            side.Action == FighterAction.Attack || (side.Bomb != null && side.Bomb.IsOut);

        private void DropRocks()
        {
            Fighter.DropRocks();
            Opponent.DropRocks();
        }

        public void Tick(in FighterInput fighter) => Tick(fighter, default);

        public void Tick(in FighterInput fighter, in FighterInput opponent)
        {
            _events.Clear();
            var first = _first == Fighter ? fighter : opponent;
            var second = _first == Fighter ? opponent : fighter;
            _first.Buffer.Record(first);
            _second.Buffer.Record(second);

            // The freeze stops the buffers' clocks too, so a press during it is never lost.
            IsSlow = HitStop == 0 && _slowTicksLeft > 0;
            HasAdvanced = HitStop == 0 && !WaitsInSlowMotion();
            _first.FramesUnseen = _second.FramesUnseen = HasAdvanced ? 0 : -1;
            if (HitStop > 0) HitStop--;
            if (!HasAdvanced) return;

            if (IsInFinisher)
            {
                RunFinisher(_first.Action == FighterAction.Finisher ? _first : _second);
                return;
            }

            _first.PassTime();
            _second.PassTime();
            FadeStored(_first);
            FadeStored(_second);
            BurstMarks(_first);
            BurstMarks(_second);
            Advance(_first);
            Advance(_second);
            PassBombTime(_first);
            PassBombTime(_second);

            // Looked at before either side acts, so neither one sees more than the other.
            var firstInDanger = IsInDanger(_first);
            var secondInDanger = IsInDanger(_second);
            if (_first.IsFree) Obey(_first, first, firstInDanger);
            if (_second.IsFree) Obey(_second, second, secondInDanger);
            StepIn(_first);
            StepIn(_second);
            Slide();
            UseBomb(_first);
            UseBomb(_second);
            MoveBoth();
            StrikeWithAll();
            _first.Buffer.Age();
            _second.Buffer.Age();
        }

        /// <summary>Which bombs burst is looked at before anybody strikes. So one that goes off on the same tick as its target strikes still
        /// counts, like any other trade.</summary>
        private void StrikeWithAll()
        {
            _first.Bomb?.Follow(_second);
            _second.Bomb?.Follow(_first);
            var firstBursts = _first.Bomb != null && _first.Bomb.IsDue(_second);
            var secondBursts = _second.Bomb != null && _second.Bomb.IsDue(_first);
            Strike();
            FlyRocks(_first);
            FlyRocks(_second);
            if (IsInFinisher) return;
            if (firstBursts) Burst(_first);
            if (secondBursts) Burst(_second);
        }

        /// <summary>Slow motion is every other tick standing still.</summary>
        private bool WaitsInSlowMotion()
        {
            if (_slowTicksLeft == 0) return false;

            _waits = !_waits;
            if (!_waits) _slowTicksLeft--;
            return _waits;
        }

        /// <summary>Moves the current action on by one frame, or ends it.</summary>
        private void Advance(FighterState side)
        {
            switch (side.Action)
            {
                case FighterAction.Sidestep:
                    side.Frame++;
                    if (side.Frame > side.Data.Movement.SidestepTicks) side.Stand();
                    else Circle(side);
                    break;
                case FighterAction.DashForward:
                case FighterAction.DashBack:
                    side.Frame++;
                    if (TryDashAttack(side)) break;

                    var isForward = side.Action == FighterAction.DashForward;
                    var movement = side.Data.Movement;
                    if (side.Frame > (isForward ? movement.DashForwardTicks : movement.DashBackTicks)) side.Stand();
                    else Dash(side);
                    break;
                case FighterAction.Attack:
                    side.Frame++;
                    switch (side.Move.Frames.PhaseAt(side.Frame))
                    {
                        // A strike that has met its target has done its work, so the next one need not wait.
                        case MovePhase.Active when side.HasHit && side.HasFinished(side.Move):
                        case MovePhase.Recovery:
                            TryFollowUp(side);
                            break;
                        case MovePhase.Finished:
                            side.Stand();
                            break;
                    }

                    break;
                case FighterAction.HitStun:
                case FighterAction.BlockStun:
                    side.Frame++;
                    if (side.Frame > side.StunTicks) side.Stand();
                    break;
                case FighterAction.Airborne:
                    side.Frame++;
                    if (side.Fly()) side.MeetTheFloor();
                    break;
                case FighterAction.Down:
                    side.Frame++;
                    if (side.GetsUp && side.Frame > side.StunTicks) side.Stand();
                    break;
            }
        }

        /// <summary>A dash forward can turn into a strike at any moment. Presses that nothing answers wait for its end.</summary>
        private bool TryDashAttack(FighterState side)
        {
            if (side.Action != FighterAction.DashForward) return false;

            var move = side.Data.FindDashAttack(side.Buffer.Button);
            return move != null && TryStart(side, move);
        }

        /// <summary>
        /// The rest of a move can be cut short by a follow-up from its own list, or, if it hit, by a special or a dash. After a clean hit
        /// any strike that this combo has not landed yet may follow; that each lands only once keeps combos finite. A strike
        /// that is itself part of a special's row of presses does not have to hit, or that row would fail out of reach.
        /// </summary>
        private void TryFollowUp(FighterState side)
        {
            // Whoever holds somebody has both hands full until the throw is over.
            if (side.Move.Effect == MoveEffect.Grab && side.HasHitCleanly) return;

            var buffer = side.Buffer;
            if (CanDashOut(side))
            {
                side.HasDashedInCombo = true;
                StartDash(side);
                return;
            }

            if ((buffer.Button & FighterButtons.Attacks) == 0) return;

            if (buffer.Command != null && !side.Move.IsSpecial &&
                (side.HasHit || buffer.Command.CommandPasses(side.Move)) && TryCommand(side)) return;

            var next = side.Data.FindFollowUp(side.Move, buffer.Button, buffer.Direction, side.HasSomethingOut);
            if (next == null && side.HasHit && !side.Move.IsSpecial)
            {
                next = side.Data.FindStarter(buffer.Button, buffer.Direction, side.HasSomethingOut);
                if (next != null && !next.IsSpecial && !side.HasHitCleanly) next = null;
            }

            // Nobody can be grabbed while reeling, so the press waits until this strike is over.
            if (next != null && next.Effect == MoveEffect.Grab && side.HasHitCleanly) return;
            if (next == null || (side.HasHitCleanly && !next.IsSpecial && side.HasLanded(next))) return;
            TryStart(side, next);
        }

        /// <summary>Toward the opponent only once per combo, because a strike after a dash may repeat one from before it. Away from
        /// them always, because that ends the combo.</summary>
        private static bool CanDashOut(FighterState side)
        {
            if (!side.HasHitCleanly || side.Move.IsSpecial) return false;
            return side.Buffer.Button == FighterButtons.DashBack ||
                (side.Buffer.Button == FighterButtons.DashForward && !side.HasDashedInCombo);
        }

        /// <summary>Whether a strike is on its way that could reach this side.</summary>
        private bool IsInDanger(FighterState side)
        {
            var other = side.Opponent;
            for (var i = 0; i < other.Rocks.Count; i++)
            {
                if (other.Rocks[i].IsNear(side)) return true;
            }

            if (BombIsAboutToReach(side)) return true;
            if (other.LanternComesHome) return LanternRules.WillPassTheOpponent(other, LanternCaution);
            return other.Action == FighterAction.Attack && !other.HasHit &&
                other.Move.Effect is not (MoveEffect.Catch or MoveEffect.Toss or MoveEffect.Burst) &&
                other.Move.Frames.PhaseAt(other.Frame) is MovePhase.Startup or MovePhase.Active &&
                CouldReach(other);
        }

        private bool CouldReach(FighterState attacker)
        {
            var move = attacker.Move;
            return Distance <= move.Hit.Box.Reach + move.Advance + attacker.Opponent.Data.Movement.HurtRadius;
        }

        /// <summary>Whether the other side's bomb is close and bursts in a moment, by itself or because it is being pulled open.</summary>
        private static bool BombIsAboutToReach(FighterState side)
        {
            var other = side.Opponent;
            var bomb = other.Bomb;
            if (bomb == null || !bomb.IsOut) return false;

            var isPulled = other.Action == FighterAction.Attack && other.Move.Effect == MoveEffect.Burst;
            return (isPulled || bomb.Warns) && bomb.IsNear(side, other.Data.FindMove(MoveEffect.Burst), BombCaution);
        }

        private void Obey(FighterState side, in FighterInput input, bool inDanger)
        {
            var buffer = side.Buffer;
            if ((buffer.Button & FighterButtons.Sidesteps) != 0)
            {
                side.StartSidestep(buffer.Button == FighterButtons.SidestepLeft);
                buffer.Clear();
                Circle(side);
                return;
            }

            if ((buffer.Button & FighterButtons.Dashes) != 0)
            {
                StartDash(side);
                return;
            }

            if (buffer.Button != FighterButtons.None)
            {
                if (buffer.Command != null && TryCommand(side)) return;

                var move = side.Data.FindStarter(buffer.Button, buffer.Direction, side.HasSomethingOut);
                if (move != null && TryStart(side, move)) return;
            }

            if (input.IsHeld(FighterButtons.Forward) && !input.IsHeld(FighterButtons.Back))
            {
                side.Action = FighterAction.WalkForward;
                Walk(side, Math.Max(_closestDistance, Distance - side.Data.Movement.WalkForward - side.ExtraSpeed));
                side.ClosesIn = true;
            }
            else if (input.IsHeld(FighterButtons.Back) && !input.IsHeld(FighterButtons.Forward))
            {
                side.Action = inDanger ? FighterAction.Guard : FighterAction.WalkBack;
                if (!inDanger) Walk(side, Distance + side.Data.Movement.WalkBack + side.ExtraSpeed);
            }
            else
            {
                side.Action = FighterAction.Idle;
            }
        }

        /// <summary>Without enough power the last press of the row still does what it does alone.</summary>
        private bool TryCommand(FighterState side)
        {
            var move = side.Buffer.Command;
            if (move.Cost <= side.Power) return TryStart(side, move);

            side.Buffer.ForgetCommand();
            _events.Add(new CombatEvent(CombatEventKind.SpecialRefused, side, move, 0));
            return false;
        }

        private bool TryStart(FighterState side, MoveData move)
        {
            // The press waits in the buffer, in case it came only a little early.
            if (move.Effect == MoveEffect.Toss && !side.Bomb.CanBeThrown) return false;

            side.Buffer.Clear();
            if (move.Cost > side.Power)
            {
                _events.Add(new CombatEvent(CombatEventKind.SpecialRefused, side, move, 0));
                return false;
            }

            side.SpendPower(move.Cost);
            side.StartMove(move);
            side.LanternRange = move.ReturnTicks > 0 ? LanternRules.RangeOf(side, move, _radius) : 0;
            _events.Add(new CombatEvent(CombatEventKind.MoveStarted, side, move, 1));
            return true;
        }

        private static void Walk(FighterState side, int distance) =>
            side.Next = side.Position.AtDistanceFrom(side.Opponent.Position, distance);

        private static void Circle(FighterState side)
        {
            var step = side.Data.Movement.SidestepPerTick;
            side.Next = side.Position.CircledAround(side.Opponent.Position, side.SidestepsLeft ? step : -step);
        }

        private void StartDash(FighterState side)
        {
            side.StartDash(side.Buffer.Button == FighterButtons.DashForward);
            side.Buffer.Clear();
            Dash(side);
        }

        private void Dash(FighterState side)
        {
            var movement = side.Data.Movement;
            if (side.Action == FighterAction.DashBack)
            {
                Walk(side, Distance + movement.DashBackPerTick + side.ExtraSpeed);
                return;
            }

            Walk(side, Math.Max(_closestDistance, Distance - movement.DashForwardPerTick - side.ExtraSpeed));
            side.ClosesIn = true;
        }

        /// <summary>An attack carries its fighter along the line it started on.</summary>
        private static void StepIn(FighterState side)
        {
            if (side.Action != FighterAction.Attack) return;

            // Whoever starts later into a move takes the steps left out all at once, so it still goes as far.
            var step = side.Frame == side.FirstFrame
                ? side.Move.AdvanceUpTo(side.Frame)
                : side.Move.AdvanceOnFrame(side.Frame);
            if (step == 0) return;

            side.Next = side.Position.MovedAlong(side.Aim, step);
            side.ClosesIn = true;
        }

        private void Slide()
        {
            var notByFirst = Slide(_first);
            var notBySecond = Slide(_second);

            // With no room left behind the one who is hit, the one who hits goes back instead.
            _first.PushLeft += notBySecond;
            if (!_second.IsDummy) _second.PushLeft += notByFirst;
        }

        /// <summary>A slide below 0 goes toward the opponent.</summary>
        /// <returns>How much of the slide the edge of the arena stopped.</returns>
        private int Slide(FighterState side)
        {
            if (side.PushLeft == 0) return 0;

            var step = Math.Sign(side.PushLeft) * ((Math.Abs(side.PushLeft) + SlideShare - 1) / SlideShare);
            side.PushLeft -= step;
            var from = side.Opponent.Position;
            var before = side.Next.DistanceTo(from);
            side.Next = side.Next.AtDistanceFrom(from, before + step).Within(_radius);
            // A glide just ends at the edge. Only somebody who was hit there pushes back.
            if (step < 0 || (side.Action == FighterAction.Attack && side.Move.Effect == MoveEffect.Toss)) return 0;

            // Rounding can cost a millimeter, which is not the edge.
            var lost = before + step - side.Next.DistanceTo(from);
            return lost > 1 ? lost : 0;
        }

        /// <summary>Takes both sides to where they decided to go, inside the arena and never into each other.</summary>
        private void MoveBoth()
        {
            _first.Next = _first.Next.Within(_radius);
            if (!_second.IsDummy) _second.Next = _second.Next.Within(_radius);
            var distance = _first.Next.DistanceTo(_second.Next);
            if (distance == 0)
            {
                // Two leaps at each other can end on the very same point, which has no sides. A millimeter back gives them theirs again.
                _first.Next = _first.Next.MovedAlong(_second.Position.To(_first.Position), 1);
                distance = _first.Next.DistanceTo(_second.Next);
            }

            if (distance < _closestDistance)
            {
                if (_first.ClosesIn && _second.ClosesIn)
                    _first.Next = _first.Next.AtDistanceFrom(_second.Next, (distance + _closestDistance) / 2);
                if (_second.ClosesIn) _second.Next = _second.Next.AtDistanceFrom(_first.Next, _closestDistance);
                else _first.Next = _first.Next.AtDistanceFrom(_second.Next, _closestDistance);
                if (_isDuel) BringBothInside();
            }

            _first.Position = _first.Next;
            _second.Position = _second.Next;
            _first.ClosesIn = false;
            _second.ClosesIn = false;
        }

        /// <summary>Shifts both together, so the distance between them stays.</summary>
        private void BringBothInside()
        {
            BringInside(_first);
            BringInside(_second);
        }

        private void BringInside(FighterState side)
        {
            var back = side.Next.To(side.Next.Within(_radius));
            var other = side.Opponent;
            side.Next = new GroundPosition(side.Next.X + back.X, side.Next.Z + back.Z);
            other.Next = new GroundPosition(other.Next.X + back.X, other.Next.Z + back.Z);
        }

        /// <summary>Checks both strikes before either one changes anything.</summary>
        private void Strike()
        {
            var firstMove = Connects(_first) ? _first.Move : null;
            var secondMove = Connects(_second) ? _second.Move : null;
            // A catching move has no strike of its own, so never more than one of these happens.
            if (TryCatch(_second, firstMove) || TryCatch(_first, secondMove)) return;

            var clash = false;
            if (firstMove != null && secondMove != null)
            {
                // A finisher beats a normal strike, and a strike beats a grab. Two finishers stop each other, and so do two grabs.
                var fighterRank = RankOf(firstMove);
                var opponentRank = RankOf(secondMove);
                clash = fighterRank == opponentRank && fighterRank != StrikeRank;
                if (fighterRank > opponentRank) secondMove = null;
                if (opponentRank > fighterRank) firstMove = null;
            }

            var isTrade = firstMove != null && secondMove != null;
            var firstFrame = _first.Frame;
            var secondFrame = _second.Frame;
            var firstReturns = _first.Returned;
            var secondReturns = _second.Returned;
            if (firstMove != null) Land(_first, firstMove, firstFrame, firstReturns, isTrade, clash);
            if (secondMove != null) Land(_second, secondMove, secondFrame, secondReturns, isTrade, clash);
        }

        private static int RankOf(MoveData move) => move.Effect switch
        {
            MoveEffect.Finisher => StrikeRank + 1,
            MoveEffect.Grab => StrikeRank - 1,
            _ => StrikeRank,
        };

        /// <summary>Keeps the strike and leaves the attacker reeling, while the one who caught it can act again at once.</summary>
        private bool TryCatch(FighterState side, MoveData strike)
        {
            if (strike == null || !side.Catches(strike)) return false;

            var catching = side.Move;
            var frame = side.Frame;
            Freeze(catching.Hit.HitStop);
            side.Stand();
            Keep(side, strike, strike.Hit.Damage + catching.StoreBonus);
            side.Opponent.StartReaction(FighterAction.HitStun, catching, catching.Hit.HitStun);
            side.Opponent.PushLeft = catching.Hit.PushBack;
            _events.Add(new CombatEvent(CombatEventKind.HitCaught, side, catching, frame, side.Stored));
            return true;
        }

        private void Keep(FighterState side, MoveData strike, int damage)
        {
            side.Store(damage);
            _events.Add(new CombatEvent(CombatEventKind.HitStored, side, strike, 0, side.Stored));
        }

        private void FadeStored(FighterState side)
        {
            if (side.FadeStored()) _events.Add(new CombatEvent(CombatEventKind.StoredHitLost, side, null, 0));
        }

        private void KnockOutStored(FighterState side, MoveData strike)
        {
            if (side.Stored == 0) return;

            side.LoseStored();
            _events.Add(new CombatEvent(CombatEventKind.StoredHitLost, side, strike, 0));
        }

        private static bool Connects(FighterState side)
        {
            if (side.Action != FighterAction.Attack || side.Move.IsHarmless) return false;
            if (side.HasFinished(side.Move) || side.Frame < side.NextHitFrame) return false;
            if (!side.Opponent.CanBeHit) return false;
            if (side.Move.Effect == MoveEffect.Grab && !side.Opponent.CanBeGrabbed) return false;
            if (side.LanternComesHome) return LanternRules.MeetsTheOpponent(side);
            if (side.Move.Frames.PhaseAt(side.Frame) != MovePhase.Active) return false;

            var body = side.Opponent.Data.Movement;
            var (ahead, aside) = side.Position.Locate(side.Opponent.Position, side.Aim);
            return side.Move.Hit.Box.Touches(ahead, aside, body.HurtRadius, body.Height, side.Opponent.OffTheFloor);
        }

        private void Land(FighterState side, MoveData move, int frame, int returned, bool isTrade, bool clash)
        {
            var target = side.Opponent;
            var hit = move.Hit;
            side.CountHit(move);

            var isGuarded = target.IsBlocking && move.Effect != MoveEffect.Grab;
            if (isGuarded || clash)
            {
                Block(side, move, frame, isGuarded);
                return;
            }

            KnockOutStored(target, move);

            if (move.Effect == MoveEffect.Finisher)
            {
                Freeze(hit.HitStop);
                DropRocks();
                LoseBombs();
                side.StartFinisher();
                if (!target.IsDummy) target.StartReaction(FighterAction.Caught, move, 0);
                _events.Add(new CombatEvent(CombatEventKind.FinisherStarted, side, move, frame));
                return;
            }

            var wasAirborne = target.Action == FighterAction.Airborne;
            var isRepeated = side.RememberLanded(move, isNewCombo: target.ComboHits == 0);
            Hurt(side, move, frame, returned, isRepeated, isLast: side.HasFinished(move));
            // Feet on the floor hold against the magnets.
            if (!target.IsDummy && !isTrade && (move.Effect != MoveEffect.Recall || wasAirborne)) Pull(side, move);

            if (move.Effect == MoveEffect.PassThrough && !isTrade) PassThrough(side);
            else if (move.Effect == MoveEffect.Detonate && target.Marks > 0) target.SetOffMarks(move, MarkBurstGap);
        }

        private void Block(FighterState side, MoveData move, int frame, bool isGuarded, bool isByBomb = false)
        {
            var target = side.Opponent;
            var hit = move.Hit;
            Freeze(hit.HitStop);
            side.AddPower(hit.Power / 2);
            var through = target.TakeBlockedHit(hit.BlockDamage);
            target.StartReaction(FighterAction.BlockStun, move, hit.BlockStun);
            target.PushLeft = hit.PushBack / BlockedPushShare;
            _events.Add(new CombatEvent(CombatEventKind.HitBlocked, side, move, frame, through, 0, isByBomb));
            if (isGuarded && target.Data.Store != null) Keep(target, move, hit.Damage);
        }

        /// <summary>What a clean hit does to its target, whether a limb, a rock or a paper bomb brought it.</summary>
        /// <param name="isLast">Whether it is the last hit of its move. Only that one launches or throws down.</param>
        private void Hurt(
            FighterState side, MoveData move, int frame, int returned, bool isRepeated, bool isLast, bool isByBomb = false)
        {
            var target = side.Opponent;
            var hit = move.Hit;
            side.AddPower(hit.Power);
            target.AddMarks(hit.Marks);
            var hitsBefore = target.ComboHits;
            Freeze(ComboRules.HitStopOf(move, hitsBefore));
            var hadArmor = target.ArmorLeft > 0;
            var partsLost = target.ArmorPartsLost;
            var damage = target.TakeHit(ComboRules.DamageOf(move, hitsBefore, returned));
            _events.Add(new CombatEvent(CombatEventKind.HitLanded, side, move, frame, damage, 0, isByBomb));
            ReportArmor(target, move, partsLost);
            if (target.IsDummy) return;

            var throwsDown = hit.Knockdown > 0 && isLast;
            if (target.Action == FighterAction.Airborne || target.LeapHeight > 0 || (hit.Launch > 0 && isLast))
                target.Launch(
                    move, throwsDown ? -AirRules.SlamSpeed : AirRules.RiseOf(move, target.AirHits, isRepeated, isLast));
            else target.StartReaction(FighterAction.HitStun, move, ComboRules.StunOf(move, hitsBefore, isRepeated));
            FallIfBeaten(target, move);
            if (throwsDown && target.Action == FighterAction.HitStun) target.FallDown(move, hit.Knockdown);
            target.PushLeft = hadArmor ? hit.PushBack / target.Data.Armor.PushShare : hit.PushBack;
        }

        private void ReportArmor(FighterState side, MoveData move, int lostBefore)
        {
            for (var part = lostBefore; part < side.ArmorPartsLost; part++)
                _events.Add(new CombatEvent(CombatEventKind.ArmorBroken, side, move, 0, 0, part));
        }

        /// <summary>Lets go of new rocks and takes the others one tick on. What they hit does not matter for the one who threw them.</summary>
        private void FlyRocks(FighterState side)
        {
            for (var i = 0; i < side.Rocks.Count; i++)
            {
                var rock = side.Rocks[i];
                if (!rock.IsFlying) continue;

                rock.Fly(_radius);
                if (rock.IsFlying && side.Opponent.CanBeHit && rock.Meets(side.Opponent)) LandRock(side, rock);
            }

            if (side.Action != FighterAction.Attack) return;

            var index = side.Move.RockOn(side.Frame);
            if (index < 0) return;

            side.ThrowRock(index);
            _events.Add(new CombatEvent(CombatEventKind.RockThrown, side, side.Move, side.Frame, 0, index));
        }

        private void LandRock(FighterState side, FlyingRock rock)
        {
            var target = side.Opponent;
            var move = rock.Move;
            rock.Stop();
            if (target.Catches(move))
            {
                CatchFromAfar(target, move);
                return;
            }

            if (target.IsBlocking)
            {
                Block(side, move, 0, isGuarded: true);
                return;
            }

            KnockOutStored(target, move);
            side.RememberThrown(move, isNewCombo: target.ComboHits == 0);
            Hurt(side, move, 0, 0, isRepeated: false, isLast: rock.Index == move.Hits - 1);
        }

        /// <summary>A rock or the burst of a bomb was caught. Its fighter is not near enough to reel.</summary>
        private void CatchFromAfar(FighterState side, MoveData strike)
        {
            var catching = side.Move;
            var frame = side.Frame;
            Freeze(catching.Hit.HitStop);
            side.Stand();
            Keep(side, strike, strike.Hit.Damage + catching.StoreBonus);
            _events.Add(new CombatEvent(CombatEventKind.HitCaught, side, catching, frame, side.Stored));
        }

        private void PassBombTime(FighterState side)
        {
            var bomb = side.Bomb;
            if (bomb == null) return;

            var before = bomb.State;
            bomb.PassTime(side.Opponent, _radius);
            if (before != BombState.Flying || bomb.State == before) return;

            var kind = bomb.State == BombState.Stuck ? CombatEventKind.BombStuck : CombatEventKind.BombLanded;
            _events.Add(new CombatEvent(kind, side, side.Data.FindMove(MoveEffect.Toss), 0));
        }

        /// <summary>On its first active frame a throw lets go of the bomb, and a pull sets it off.</summary>
        private void UseBomb(FighterState side)
        {
            if (side.Action != FighterAction.Attack || side.Frame != side.Move.Frames.FirstActiveFrame) return;

            if (side.Move.Effect == MoveEffect.Toss)
            {
                side.Bomb.Throw(side.Move, side.Position, side.Aim);
                side.PushLeft = side.Data.Bomb.Glide;
                _events.Add(new CombatEvent(CombatEventKind.BombThrown, side, side.Move, side.Frame));
            }
            else if (side.Move.Effect == MoveEffect.Burst && side.Bomb.IsOut)
            {
                side.Bomb.PullOpen();
            }
        }

        private void Burst(FighterState side)
        {
            var target = side.Opponent;
            var move = side.Data.FindMove(MoveEffect.Burst);
            var reaches = side.Bomb.Reaches(target, move);
            side.Bomb.End();
            _events.Add(new CombatEvent(CombatEventKind.BombBurst, side, move, 0, 0, 0, isByBomb: true));
            if (!reaches) return;

            if (target.Catches(move))
            {
                CatchFromAfar(target, move);
                return;
            }

            if (target.IsBlocking)
            {
                Block(side, move, 0, isGuarded: true, isByBomb: true);
                return;
            }

            KnockOutStored(target, move);
            var isNewCombo = target.ComboHits == 0;
            var isRepeated = !isNewCombo && side.HasLanded(move);
            side.RememberThrown(move, isNewCombo);
            Hurt(side, move, 0, 0, isRepeated, isLast: true, isByBomb: true);
        }

        private void LoseBombs()
        {
            LoseBomb(_first);
            LoseBomb(_second);
        }

        private void LoseBomb(FighterState side)
        {
            if (side.Bomb == null || !side.Bomb.IsOut) return;

            side.Bomb.End();
            _events.Add(new CombatEvent(CombatEventKind.BombLost, side, side.Data.FindMove(MoveEffect.Toss), 0));
        }

        /// <summary>Brings the target to where the move wants it: along the floor like any other push, or at once over to the
        /// other side.</summary>
        private void Pull(FighterState side, MoveData move)
        {
            var target = side.Opponent;
            if (move.PullTo > 0) target.PushLeft = Math.Max(_closestDistance, move.PullTo) - Distance;
            if (move.PullTo >= 0) return;

            target.PushLeft = 0;
            target.Next = target.Position.AtDistanceFrom(side.Position, Math.Min(-_closestDistance, move.PullTo));
            side.Next = side.Position;
            if (_isDuel) BringBothInside();
            side.Position = side.Next;
            target.Position = target.Next;
            side.FaceOpponent();
        }

        private void PassThrough(FighterState side)
        {
            var target = side.Opponent;
            side.Next = side.Position.AtDistanceFrom(target.Position, -(_closestDistance + PassThroughRoom));
            if (_isDuel) BringBothInside();
            side.Position = side.Next;
            target.Position = target.Next;
            side.FaceOpponent();
        }

        private void FallIfBeaten(FighterState side, MoveData hitBy)
        {
            if (!_isDuel || side.Health > 0 || IsInFinisher) return;
            // Marks can still burst on someone who was only knocked down.
            if (side.Action is FighterAction.Down or FighterAction.Airborne && !side.GetsUp) return;

            if (side.Action == FighterAction.Airborne)
            {
                side.GiveUpInTheAir();
                KnockOut();
                return;
            }

            side.FallDown(hitBy, getUpAfter: 0);
            KnockOut();
        }

        private void KnockOut()
        {
            Freeze(KnockoutHitStop);
            _slowTicksLeft = KnockoutSlowTicks;
        }

        private void Freeze(int ticks) => HitStop = Math.Max(HitStop, ticks);

        /// <param name="side">The one who carries the marks.</param>
        private void BurstMarks(FighterState side)
        {
            var detonator = side.Detonator;
            if (detonator == null) return;

            side.NextBurst--;
            if (side.NextBurst > 0) return;

            Freeze(MarkBurstHitStop + side.MarksBurst);
            var partsLost = side.ArmorPartsLost;
            var damage = side.TakeHit(detonator.DamagePerMark);
            _events.Add(new CombatEvent(
                CombatEventKind.MarkBurst, side.Opponent, detonator, 0, damage, side.MarksBurst));
            ReportArmor(side, detonator, partsLost);
            side.BurstMark();
            side.NextBurst = MarkBurstGap;
            FallIfBeaten(side, detonator);
        }

        private void RunFinisher(FighterState side)
        {
            ForgetPresses();
            side.Frame++;

            var target = side.Opponent;
            var move = side.Move;
            var finisher = side.Data.Finisher;
            var strike = finisher.StrikeAt(side.Frame);
            var partsLost = target.ArmorPartsLost;
            if (strike >= 0)
            {
                var damage = target.TakeHit(finisher.StrikeDamage);
                _events.Add(new CombatEvent(
                    CombatEventKind.FinisherStrike, side, move, side.Frame, damage, strike));
                ReportArmor(target, move, partsLost);
            }
            else if (side.Frame == finisher.BurstFrame)
            {
                var rest = move.Hit.Damage - finisher.Strikes * finisher.StrikeDamage;
                target.ClearMarks();
                rest = target.TakeHit(rest);
                Freeze(FinisherHitStop);
                _events.Add(new CombatEvent(CombatEventKind.FinisherBurst, side, move, side.Frame, rest));
                ReportArmor(target, move, partsLost);
                if (target.IsDummy) return;

                // Both can act again on the same tick, unless this was the end.
                target.FallDown(move, target.Health > 0 ? finisher.Ending : 0);
                target.PushLeft = finisher.SlamTicks > 0 ? 0 : move.Hit.PushBack;
                if (target.Health == 0) KnockOut();
            }
            else if (side.Frame > finisher.BurstFrame)
            {
                Advance(target);
                Slide();
                MoveBoth();
                if (side.Frame > finisher.Total) side.Stand();
            }
        }
    }
}
