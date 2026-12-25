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

        /// <summary>A paper decoy's hit freezes the fight this many times shorter.</summary>
        private const int PaperFreezeShare = 2;

        private readonly List<CombatEvent> _events = new List<CombatEvent>(8);
        private readonly int _closestDistance;
        private readonly int _radius;
        private readonly bool _isDuel;
        private int _slowTicksLeft;
        private bool _waits;

        private Fight(FighterData fighter, FighterData opponent, bool isDuel)
        {
            if (fighter == null) throw new ArgumentNullException(nameof(fighter));
            if (opponent == null) throw new ArgumentNullException(nameof(opponent));

            Fighter = new FighterState(fighter, isDummy: false);
            Opponent = new FighterState(opponent, isDummy: !isDuel);
            Fighter.Opponent = Opponent;
            Opponent.Opponent = Fighter;
            _isDuel = isDuel;
            _radius = isDuel ? ArenaRadius : FarthestDistance;
            _closestDistance = fighter.Movement.BodyRadius + opponent.Movement.BodyRadius;
            Reset();
        }

        /// <summary>The player's side.</summary>
        public FighterState Fighter { get; }

        public FighterState Opponent { get; }

        /// <summary>Ticks left in the freeze after a hit.</summary>
        public int HitStop { get; private set; }

        /// <summary>Whether the last tick took the fight on, instead of being part of a freeze or of slow motion.</summary>
        public bool HasAdvanced { get; private set; }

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

        /// <summary>Whether either side, or a paper decoy, is in the middle of a move.</summary>
        public bool IsInMove => IsMoving(Fighter) || IsMoving(Opponent);

        /// <summary>Endless, against a dummy that never moves and cannot lose.</summary>
        public static Fight Practice(FighterData fighter) => new Fight(fighter, FighterData.Dummy, isDuel: false);

        /// <summary>Two real fighters. Empty health means defeat.</summary>
        public static Fight Duel(FighterData fighter, FighterData opponent) =>
            new Fight(fighter, opponent, isDuel: true);

        public void Reset()
        {
            _events.Clear();
            HitStop = 0;
            HasAdvanced = false;
            IsSlow = false;
            _slowTicksLeft = 0;
            _waits = false;
            if (_isDuel)
            {
                Fighter.Reset(new GroundPosition(-DuelStartDistance / 2, 0));
                Opponent.Reset(new GroundPosition(DuelStartDistance / 2, 0));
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
            CrumpleBoth();
            if (Fighter.Detonator == null) Fighter.ClearMarks();
            if (Opponent.Detonator == null) Opponent.ClearMarks();
        }

        private static bool IsMoving(FighterState side) =>
            side.Action == FighterAction.Attack || (side.Decoy != null && side.Decoy.IsStriking);

        private void DropRocks()
        {
            Fighter.DropRocks();
            Opponent.DropRocks();
        }

        public void Tick(in FighterInput fighter) => Tick(fighter, default);

        public void Tick(in FighterInput fighter, in FighterInput opponent)
        {
            _events.Clear();
            Fighter.Buffer.Record(fighter);
            Opponent.Buffer.Record(opponent);

            // The freeze stops the buffers' clocks too, so a press during it is never lost.
            IsSlow = HitStop == 0 && _slowTicksLeft > 0;
            HasAdvanced = HitStop == 0 && !WaitsInSlowMotion();
            if (HitStop > 0) HitStop--;
            if (!HasAdvanced) return;

            if (IsInFinisher)
            {
                RunFinisher(Fighter.Action == FighterAction.Finisher ? Fighter : Opponent);
                return;
            }

            Fighter.PassTime();
            Opponent.PassTime();
            FadeStored(Fighter);
            FadeStored(Opponent);
            BurstMarks(Fighter);
            BurstMarks(Opponent);
            Advance(Fighter);
            Advance(Opponent);
            PassDecoyTime(Fighter);
            PassDecoyTime(Opponent);

            // Looked at before either side acts, so neither one sees more than the other.
            var fighterInDanger = IsInDanger(Fighter);
            var opponentInDanger = IsInDanger(Opponent);
            if (Fighter.IsFree) Obey(Fighter, fighter, fighterInDanger);
            if (Opponent.IsFree) Obey(Opponent, opponent, opponentInDanger);
            StepIn(Fighter);
            StepIn(Opponent);
            Slide();
            UsePaper(Fighter);
            UsePaper(Opponent);
            MoveBoth();
            StrikeWithAll();
            Fighter.Buffer.Age();
            Opponent.Buffer.Age();
        }

        /// <summary>Whom the decoys reach, and which of them are torn, is looked at before anybody strikes. So a copy that meets its target on
        /// the same tick as it is torn, or as its fighter is hit, still counts, like any other trade.</summary>
        private void StrikeWithAll()
        {
            var fighterCopies = Fighter.Decoy != null && Fighter.Decoy.Reaches(Opponent);
            var opponentCopies = Opponent.Decoy != null && Opponent.Decoy.Reaches(Fighter);
            TearDecoy(Fighter);
            TearDecoy(Opponent);
            Strike();
            FlyRocks(Fighter);
            FlyRocks(Opponent);
            if (IsInFinisher) return;
            if (fighterCopies) LandCopy(Fighter);
            if (opponentCopies) LandCopy(Opponent);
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

            if (other.Decoy != null && other.Decoy.IsDangerous && IsNear(other.Decoy, side)) return true;
            if (other.LanternComesHome) return LanternRules.WillPassTheOpponent(other, LanternCaution);
            return other.Action == FighterAction.Attack && !other.HasHit &&
                other.Move.Effect is not (MoveEffect.Catch or MoveEffect.Fold or MoveEffect.Swap) &&
                other.Move.Frames.PhaseAt(other.Frame) is MovePhase.Startup or MovePhase.Active &&
                CouldReach(other);
        }

        private bool CouldReach(FighterState attacker)
        {
            var move = attacker.Move;
            return Distance <= move.Hit.Box.Reach + move.Advance + attacker.Opponent.Data.Movement.HurtRadius;
        }

        private static bool IsNear(PaperDecoy decoy, FighterState target) =>
            decoy.Place.DistanceTo(target.Position) <=
            decoy.Copies.Hit.Box.Reach + decoy.Copies.Advance + target.Data.Movement.HurtRadius;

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
            if (move.Effect == MoveEffect.Fold && !side.Decoy.CanBeFolded) return false;
            if (move.Effect == MoveEffect.Swap && !side.Decoy.HasTimeFor(move)) return false;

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
            var notByFighter = Slide(Fighter);
            var notByOpponent = Slide(Opponent);

            // With no room left behind the one who is hit, the one who hits goes back instead.
            Fighter.PushLeft += notByOpponent;
            if (!Opponent.IsDummy) Opponent.PushLeft += notByFighter;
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
            if (step < 0 || (side.Action == FighterAction.Attack && side.Move.Effect == MoveEffect.Fold)) return 0;

            // Rounding can cost a millimeter, which is not the edge.
            var lost = before + step - side.Next.DistanceTo(from);
            return lost > 1 ? lost : 0;
        }

        /// <summary>Takes both sides to where they decided to go, inside the arena and never into each other.</summary>
        private void MoveBoth()
        {
            Fighter.Next = Fighter.Next.Within(_radius);
            if (!Opponent.IsDummy) Opponent.Next = Opponent.Next.Within(_radius);
            StepOffTheSameSpot();
            var distance = Fighter.Next.DistanceTo(Opponent.Next);
            if (distance < _closestDistance)
            {
                if (Fighter.ClosesIn && Opponent.ClosesIn)
                    Fighter.Next = Fighter.Next.AtDistanceFrom(Opponent.Next, (distance + _closestDistance) / 2);
                if (Opponent.ClosesIn) Opponent.Next = Opponent.Next.AtDistanceFrom(Fighter.Next, _closestDistance);
                else Fighter.Next = Fighter.Next.AtDistanceFrom(Opponent.Next, _closestDistance);
                if (_isDuel) BringBothInside();
            }

            Fighter.Position = Fighter.Next;
            Opponent.Position = Opponent.Next;
            Fighter.ClosesIn = false;
            Opponent.ClosesIn = false;
        }

        /// <summary>A swap can end exactly where the other side stands. A millimeter back toward where it came from gives the two a line
        /// to stand on, and they make room for each other along it.</summary>
        private void StepOffTheSameSpot()
        {
            if (!Fighter.Next.Equals(Opponent.Next)) return;

            var side = Fighter.Next.Equals(Fighter.Position) ? Opponent : Fighter;
            side.Next = side.Next.MovedAlong(side.Next.To(side.Position), 1);
        }

        /// <summary>Shifts both together, so the distance between them stays.</summary>
        private void BringBothInside()
        {
            BringInside(Fighter);
            BringInside(Opponent);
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
            var fighterMove = Connects(Fighter) ? Fighter.Move : null;
            var opponentMove = Connects(Opponent) ? Opponent.Move : null;
            // A catching move has no strike of its own, so never more than one of these happens.
            if (TryCatch(Opponent, fighterMove) || TryCatch(Fighter, opponentMove)) return;

            var clash = false;
            if (fighterMove != null && opponentMove != null)
            {
                // A finisher beats a normal strike, and a strike beats a grab. Two finishers stop each other, and so do two grabs.
                var fighterRank = RankOf(fighterMove);
                var opponentRank = RankOf(opponentMove);
                clash = fighterRank == opponentRank && fighterRank != StrikeRank;
                if (fighterRank > opponentRank) opponentMove = null;
                if (opponentRank > fighterRank) fighterMove = null;
            }

            var isTrade = fighterMove != null && opponentMove != null;
            var fighterFrame = Fighter.Frame;
            var opponentFrame = Opponent.Frame;
            var fighterReturns = Fighter.Returned;
            var opponentReturns = Opponent.Returned;
            if (fighterMove != null) Land(Fighter, fighterMove, fighterFrame, fighterReturns, isTrade, clash);
            if (opponentMove != null) Land(Opponent, opponentMove, opponentFrame, opponentReturns, isTrade, clash);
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
            CrumpleDecoy(target);

            if (move.Effect == MoveEffect.Finisher)
            {
                Freeze(hit.HitStop);
                DropRocks();
                CrumpleBoth();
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

        /// <param name="isByDecoy">Paper costs a guard no health, pushes nobody and gives no power.</param>
        private void Block(FighterState side, MoveData move, int frame, bool isGuarded, bool isByDecoy = false)
        {
            var target = side.Opponent;
            var hit = move.Hit;
            Freeze(isByDecoy ? hit.HitStop / PaperFreezeShare : hit.HitStop);
            if (!isByDecoy) side.AddPower(hit.Power / 2);
            var through = isByDecoy ? 0 : target.TakeBlockedHit(hit.BlockDamage);
            target.StartReaction(FighterAction.BlockStun, move, hit.BlockStun);
            target.PushLeft = isByDecoy ? 0 : hit.PushBack / BlockedPushShare;
            _events.Add(new CombatEvent(CombatEventKind.HitBlocked, side, move, frame, through, 0, isByDecoy));
            if (isGuarded && target.Data.Store != null) Keep(target, move, hit.Damage);
        }

        /// <summary>What a clean hit does to its target, whether a limb, a rock or a paper decoy brought it.</summary>
        /// <param name="isLast">Whether it is the last hit of its move. Only that one launches or throws down.</param>
        /// <param name="isByDecoy">Paper pushes nobody and gives no power, and the fight freezes only half as long.</param>
        private void Hurt(
            FighterState side, MoveData move, int frame, int returned, bool isRepeated, bool isLast, bool isByDecoy = false)
        {
            var target = side.Opponent;
            var hit = move.Hit;
            if (!isByDecoy) side.AddPower(hit.Power);
            target.AddMarks(hit.Marks);
            var hitsBefore = target.ComboHits;
            var freeze = ComboRules.HitStopOf(move, hitsBefore);
            Freeze(isByDecoy ? freeze / PaperFreezeShare : freeze);
            var hadArmor = target.ArmorLeft > 0;
            var partsLost = target.ArmorPartsLost;
            var damage = target.TakeHit(ComboRules.DamageOf(move, hitsBefore, returned));
            _events.Add(new CombatEvent(CombatEventKind.HitLanded, side, move, frame, damage, 0, isByDecoy));
            ReportArmor(target, move, partsLost);
            if (target.IsDummy) return;

            var throwsDown = hit.Knockdown > 0 && isLast;
            if (target.Action == FighterAction.Airborne || target.LeapHeight > 0 || (hit.Launch > 0 && isLast))
                target.Launch(
                    move, throwsDown ? -AirRules.SlamSpeed : AirRules.RiseOf(move, target.AirHits, isRepeated, isLast));
            else target.StartReaction(FighterAction.HitStun, move, ComboRules.StunOf(move, hitsBefore, isRepeated));
            FallIfBeaten(target, move);
            if (throwsDown && target.Action == FighterAction.HitStun) target.FallDown(move, hit.Knockdown);
            if (isByDecoy) target.PushLeft = 0;
            else target.PushLeft = hadArmor ? hit.PushBack / target.Data.Armor.PushShare : hit.PushBack;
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
            CrumpleDecoy(target);
            side.RememberThrown(move, isNewCombo: target.ComboHits == 0);
            Hurt(side, move, 0, 0, isRepeated: false, isLast: rock.Index == move.Hits - 1);
        }

        /// <summary>A rock or a paper decoy was caught. Its fighter is not near enough to reel.</summary>
        private void CatchFromAfar(FighterState side, MoveData strike)
        {
            var catching = side.Move;
            var frame = side.Frame;
            Freeze(catching.Hit.HitStop);
            side.Stand();
            Keep(side, strike, strike.Hit.Damage + catching.StoreBonus);
            _events.Add(new CombatEvent(CombatEventKind.HitCaught, side, catching, frame, side.Stored));
        }

        private void PassDecoyTime(FighterState side)
        {
            var decoy = side.Decoy;
            if (decoy == null) return;

            if (decoy.PassTime(side.Opponent.Position)) CrumpleDecoy(side);
            else if (decoy.IsStriking && decoy.StrikeFrame == 1)
                _events.Add(new CombatEvent(CombatEventKind.DecoyStarted, side, decoy.Copies, 1));
        }

        /// <summary>On its first active frame a fold leaves the decoy where the fighter stands, and a swap trades places with it.</summary>
        private void UsePaper(FighterState side)
        {
            if (side.Action != FighterAction.Attack || side.Frame != side.Move.Frames.FirstActiveFrame) return;

            var decoy = side.Decoy;
            if (side.Move.Effect == MoveEffect.Fold)
            {
                decoy.Fold(side.Position, side.Aim, side.LastStrike);
                side.PushLeft = side.Data.Decoy.Glide;
                _events.Add(new CombatEvent(CombatEventKind.DecoyFolded, side, side.Move, side.Frame));
            }
            else if (side.Move.Effect == MoveEffect.Swap && decoy.Stands)
            {
                side.Next = decoy.Place;
                side.ClosesIn = true;
                side.PushLeft = 0;
                decoy.Place = side.Position;
                _events.Add(new CombatEvent(CombatEventKind.DecoySwapped, side, side.Move, side.Frame));
            }
        }

        /// <summary>Paper stops nothing: whatever goes through it flies or strikes on.</summary>
        private void TearDecoy(FighterState side)
        {
            var decoy = side.Decoy;
            if (decoy == null || !decoy.Stands) return;

            var by = MoveThrough(decoy, side.Opponent, side.Data.Movement);
            if (by == null) return;

            decoy.Crumple();
            _events.Add(new CombatEvent(CombatEventKind.DecoyTorn, side, by, 0));
        }

        /// <summary>The strike, lantern or rock that goes through it on this tick, or null.</summary>
        private static MoveData MoveThrough(PaperDecoy decoy, FighterState other, MovementData body)
        {
            for (var i = 0; i < other.Rocks.Count; i++)
            {
                var rock = other.Rocks[i];
                if (rock.IsFlying && rock.WillMeet(decoy.Place, body.HurtRadius, body.Height)) return rock.Move;
            }

            if (other.Action != FighterAction.Attack || other.Move.IsHarmless) return null;
            if (other.LanternComesHome)
                return LanternRules.Meets(other, decoy.Place, body.HurtRadius) ? other.Move : null;
            if (other.Move.Frames.PhaseAt(other.Frame) != MovePhase.Active) return null;

            var (ahead, aside) = other.Position.Locate(decoy.Place, other.Aim);
            return other.Move.Hit.Box.Touches(ahead, aside, body.HurtRadius, body.Height) ? other.Move : null;
        }

        /// <summary>The copied strike has met the opponent. That was all the paper could do.</summary>
        private void LandCopy(FighterState side)
        {
            var target = side.Opponent;
            var move = side.Decoy.Copies;
            CrumpleDecoy(side);
            if (!target.CanBeHit) return;

            if (target.Catches(move))
            {
                CatchFromAfar(target, move);
                return;
            }

            if (target.IsBlocking)
            {
                Block(side, move, 0, isGuarded: true, isByDecoy: true);
                return;
            }

            KnockOutStored(target, move);
            CrumpleDecoy(target);
            var isNewCombo = target.ComboHits == 0;
            var isRepeated = !isNewCombo && side.HasLanded(move);
            side.RememberThrown(move, isNewCombo);
            Hurt(side, move, 0, 0, isRepeated, isLast: true, isByDecoy: true);
        }

        private void CrumpleDecoy(FighterState side)
        {
            var decoy = side.Decoy;
            if (decoy == null || !decoy.Stands) return;

            decoy.Crumple();
            _events.Add(new CombatEvent(CombatEventKind.DecoyCrumpled, side, decoy.Copies, 0));
        }

        private void CrumpleBoth()
        {
            CrumpleDecoy(Fighter);
            CrumpleDecoy(Opponent);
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

        /// <summary>For a finisher that ends on the far side. At the edge of the arena there is no room, and it ends where it began.</summary>
        private void GoBehind(FighterState side, int distance)
        {
            var target = side.Opponent;
            var place = side.Position.AtDistanceFrom(target.Position, -distance);
            if (_isDuel && !place.Within(_radius).Equals(place)) return;

            side.Position = place;
            side.Next = place;
            side.FaceOpponent();
            if (!target.IsDummy) target.FaceOpponent();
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
            else if (side.Frame == finisher.CrossFrame && finisher.Behind > 0)
            {
                GoBehind(side, finisher.Behind);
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
