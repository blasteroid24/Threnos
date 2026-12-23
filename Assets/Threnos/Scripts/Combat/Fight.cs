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

        /// <summary>How far past the closest distance a pass-through move ends.</summary>
        private const int PassThroughRoom = 250;

        /// <summary>A slide covers this share of what is left each tick, so it starts fast and dies out.</summary>
        private const int SlideShare = 4;

        private readonly List<CombatEvent> _events = new List<CombatEvent>(8);
        private readonly int _closestDistance;
        private readonly int _radius;
        private readonly bool _isDuel;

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

        /// <summary>
        /// What happened on the last tick. The list is reused, so read it before the next tick. Read it by index:
        /// <c>foreach</c> over this interface allocates memory every tick.
        /// </summary>
        public IReadOnlyList<CombatEvent> Events => _events;

        public int Distance => Fighter.Position.DistanceTo(Opponent.Position);

        /// <summary>Whether either side's finisher is running.</summary>
        public bool IsInFinisher =>
            Fighter.Action == FighterAction.Finisher || Opponent.Action == FighterAction.Finisher;

        /// <summary>Whether either side is in the middle of a move.</summary>
        public bool IsInMove => Fighter.Action == FighterAction.Attack || Opponent.Action == FighterAction.Attack;

        /// <summary>Endless, against a dummy that never moves and cannot lose.</summary>
        public static Fight Practice(FighterData fighter) => new Fight(fighter, FighterData.Dummy, isDuel: false);

        /// <summary>Two real fighters. Empty health means defeat.</summary>
        public static Fight Duel(FighterData fighter, FighterData opponent) =>
            new Fight(fighter, opponent, isDuel: true);

        public void Reset()
        {
            _events.Clear();
            HitStop = 0;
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

        internal void ForgetPresses()
        {
            Fighter.Buffer.ClearAll();
            Opponent.Buffer.ClearAll();
        }

        /// <summary>After a round: no more moves, and no marks left over unless they are being set off.</summary>
        internal void Settle()
        {
            ForgetPresses();
            if (Fighter.Detonator == null) Fighter.ClearMarks();
            if (Opponent.Detonator == null) Opponent.ClearMarks();
        }

        public void Tick(in FighterInput fighter) => Tick(fighter, default);

        public void Tick(in FighterInput fighter, in FighterInput opponent)
        {
            _events.Clear();
            Fighter.Buffer.Record(fighter);
            Opponent.Buffer.Record(opponent);

            // The freeze stops the buffers' clocks too, so a press during it is never lost.
            if (HitStop > 0)
            {
                HitStop--;
                return;
            }

            if (IsInFinisher)
            {
                RunFinisher(Fighter.Action == FighterAction.Finisher ? Fighter : Opponent);
                return;
            }

            Fighter.PassTime();
            Opponent.PassTime();
            BurstMarks(Fighter);
            BurstMarks(Opponent);
            Advance(Fighter);
            Advance(Opponent);

            // Looked at before either side acts, so neither one sees more than the other.
            var fighterInDanger = IsInDanger(Fighter);
            var opponentInDanger = IsInDanger(Opponent);
            if (Fighter.IsFree) Obey(Fighter, fighter, fighterInDanger);
            if (Opponent.IsFree) Obey(Opponent, opponent, opponentInDanger);
            StepIn(Fighter);
            StepIn(Opponent);
            Slide();
            MoveBoth();
            Strike();
            Fighter.Buffer.Age();
            Opponent.Buffer.Age();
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
                case FighterAction.Attack:
                    side.Frame++;
                    switch (side.Move.Frames.PhaseAt(side.Frame))
                    {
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
                case FighterAction.Down:
                    side.Frame++;
                    if (side.GetsUp && side.Frame > side.StunTicks) side.Stand();
                    break;
            }
        }

        /// <summary>
        /// Recovery can be cut short by a follow-up from the move's own list, or, if the move hit, by a special. A strike that
        /// is itself part of a special's row of presses does not have to hit, or that row would fail out of reach.
        /// </summary>
        private void TryFollowUp(FighterState side)
        {
            var buffer = side.Buffer;
            if ((buffer.Button & FighterButtons.Attacks) == 0) return;

            if (buffer.Command != null && !side.Move.IsSpecial &&
                (side.HasHit || buffer.Command.CommandPasses(side.Move)) && TryCommand(side)) return;

            var next = side.Data.FindFollowUp(side.Move, buffer.Button, buffer.Direction);
            if (next == null && side.HasHit && !side.Move.IsSpecial)
            {
                next = side.Data.FindStarter(buffer.Button, buffer.Direction);
                if (next != null && !next.IsSpecial) next = null;
            }

            if (next != null) TryStart(side, next);
        }

        /// <summary>Whether a strike is on its way that could reach this side.</summary>
        private bool IsInDanger(FighterState side)
        {
            var other = side.Opponent;
            return other.Action == FighterAction.Attack && !other.HasHit &&
                other.Move.Frames.PhaseAt(other.Frame) is MovePhase.Startup or MovePhase.Active &&
                Distance <= other.Move.Hit.Box.Reach + other.Move.Advance + side.Data.Movement.HurtRadius;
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

            if (buffer.Button != FighterButtons.None)
            {
                if (buffer.Command != null && TryCommand(side)) return;

                var move = side.Data.FindStarter(buffer.Button, buffer.Direction);
                if (move != null && TryStart(side, move)) return;
            }

            if (input.IsHeld(FighterButtons.Forward) && !input.IsHeld(FighterButtons.Back))
            {
                side.Action = FighterAction.WalkForward;
                Walk(side, Math.Max(_closestDistance, Distance - side.Data.Movement.WalkForward));
                side.ClosesIn = true;
            }
            else if (input.IsHeld(FighterButtons.Back) && !input.IsHeld(FighterButtons.Forward))
            {
                side.Action = inDanger ? FighterAction.Guard : FighterAction.WalkBack;
                if (!inDanger) Walk(side, Distance + side.Data.Movement.WalkBack);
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
            side.Buffer.Clear();
            if (move.Cost > side.Power)
            {
                _events.Add(new CombatEvent(CombatEventKind.SpecialRefused, side, move, 0));
                return false;
            }

            side.SpendPower(move.Cost);
            side.StartMove(move);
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

        /// <summary>An attack carries its fighter along the line it started on.</summary>
        private static void StepIn(FighterState side)
        {
            if (side.Action != FighterAction.Attack) return;

            var step = side.Move.AdvanceOnFrame(side.Frame);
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

        /// <returns>How much of the slide the edge of the arena stopped.</returns>
        private int Slide(FighterState side)
        {
            if (side.PushLeft == 0) return 0;

            var step = (side.PushLeft + SlideShare - 1) / SlideShare;
            side.PushLeft -= step;
            var from = side.Opponent.Position;
            var before = side.Next.DistanceTo(from);
            side.Next = side.Next.AtDistanceFrom(from, before + step).Within(_radius);
            // Rounding can cost a millimeter, which is not the edge.
            var lost = before + step - side.Next.DistanceTo(from);
            return lost > 1 ? lost : 0;
        }

        /// <summary>Takes both sides to where they decided to go, inside the arena and never into each other.</summary>
        private void MoveBoth()
        {
            Fighter.Next = Fighter.Next.Within(_radius);
            if (!Opponent.IsDummy) Opponent.Next = Opponent.Next.Within(_radius);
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
            var clash = false;
            if (fighterMove != null && opponentMove != null)
            {
                // A finisher beats a normal strike. Two finishers stop each other.
                var fighterEnds = fighterMove.Effect == MoveEffect.Finisher;
                var opponentEnds = opponentMove.Effect == MoveEffect.Finisher;
                clash = fighterEnds && opponentEnds;
                if (fighterEnds && !opponentEnds) opponentMove = null;
                if (opponentEnds && !fighterEnds) fighterMove = null;
            }

            var isTrade = fighterMove != null && opponentMove != null;
            var fighterFrame = Fighter.Frame;
            var opponentFrame = Opponent.Frame;
            if (fighterMove != null) Land(Fighter, fighterMove, fighterFrame, isTrade, clash);
            if (opponentMove != null) Land(Opponent, opponentMove, opponentFrame, isTrade, clash);
        }

        private static bool Connects(FighterState side)
        {
            if (side.Action != FighterAction.Attack || side.HasHit) return false;
            if (side.Move.Frames.PhaseAt(side.Frame) != MovePhase.Active || !side.Opponent.CanBeHit) return false;

            var body = side.Opponent.Data.Movement;
            var (ahead, aside) = side.Position.Locate(side.Opponent.Position, side.Aim);
            return side.Move.Hit.Box.Touches(ahead, aside, body.HurtRadius, body.Height);
        }

        private void Land(FighterState side, MoveData move, int frame, bool isTrade, bool clash)
        {
            var target = side.Opponent;
            var hit = move.Hit;
            HitStop = Math.Max(HitStop, hit.HitStop);
            side.HasHit = true;

            if (target.IsBlocking || clash)
            {
                side.AddPower(hit.Power / 2);
                var through = target.TakeBlockedHit(hit.BlockDamage);
                target.StartReaction(FighterAction.BlockStun, move, hit.BlockStun);
                target.PushLeft = hit.PushBack / 2;
                _events.Add(new CombatEvent(CombatEventKind.HitBlocked, side, move, frame, through));
                return;
            }

            if (move.Effect == MoveEffect.Finisher)
            {
                side.StartFinisher();
                if (!target.IsDummy) target.StartReaction(FighterAction.Caught, move, 0);
                _events.Add(new CombatEvent(CombatEventKind.FinisherStarted, side, move, frame));
                return;
            }

            side.AddPower(hit.Power);
            target.AddMarks(hit.Marks);
            target.TakeHit(hit.Damage);
            _events.Add(new CombatEvent(CombatEventKind.HitLanded, side, move, frame, hit.Damage));
            if (!target.IsDummy)
            {
                target.StartReaction(FighterAction.HitStun, move, hit.HitStun);
                FallIfBeaten(target, move);
                target.PushLeft = hit.PushBack;
            }

            if (move.Effect == MoveEffect.PassThrough && !isTrade) PassThrough(side);
            else if (move.Effect == MoveEffect.Detonate && target.Marks > 0) target.SetOffMarks(move, MarkBurstGap);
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
            if (_isDuel && side.Health == 0 && side.Action != FighterAction.Down && !IsInFinisher)
                side.FallDown(hitBy, getUpAfter: 0);
        }

        /// <param name="side">The one who carries the marks.</param>
        private void BurstMarks(FighterState side)
        {
            var detonator = side.Detonator;
            if (detonator == null) return;

            side.NextBurst--;
            if (side.NextBurst > 0) return;

            side.TakeHit(detonator.DamagePerMark);
            _events.Add(new CombatEvent(
                CombatEventKind.MarkBurst, side.Opponent, detonator, 0, detonator.DamagePerMark, side.MarksBurst));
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
            if (strike >= 0)
            {
                target.TakeHit(finisher.StrikeDamage);
                _events.Add(new CombatEvent(
                    CombatEventKind.FinisherStrike, side, move, side.Frame, finisher.StrikeDamage, strike));
            }
            else if (side.Frame == finisher.BurstFrame)
            {
                var rest = move.Hit.Damage - finisher.Strikes * finisher.StrikeDamage;
                target.ClearMarks();
                target.TakeHit(rest);
                _events.Add(new CombatEvent(CombatEventKind.FinisherBurst, side, move, side.Frame, rest));
                if (target.IsDummy) return;

                // Both can act again on the same tick, unless this was the end.
                target.FallDown(move, target.Health > 0 ? finisher.Ending : 0);
                target.PushLeft = move.Hit.PushBack;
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
