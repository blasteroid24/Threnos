using System;
using System.Collections.Generic;

namespace Threnos.Combat
{
    /// <summary>
    /// One fighter against a dummy that never moves. Call <see cref="Tick"/> 60 times a second; the same inputs
    /// always give the same fight.
    /// </summary>
    public sealed class TrainingFight
    {
        public const int StartDistance = 1600;
        public const int FarthestDistance = 5000;
        public const int MarkBurstGap = 3;

        /// <summary>How far past the closest distance a pass-through move ends.</summary>
        private const int PassThroughRoom = 250;

        private readonly InputBuffer _buffer = new InputBuffer();
        private readonly List<CombatEvent> _events = new List<CombatEvent>(4);
        private readonly int _closestDistance;

        private MoveData _detonator;
        private int _marksBurst;
        private int _nextBurst;

        /// <param name="dummyRefills">For practice. In a match, empty health means the dummy lost.</param>
        public TrainingFight(FighterData fighter, bool dummyRefills = true)
        {
            if (fighter == null) throw new ArgumentNullException(nameof(fighter));

            Fighter = new FighterState(fighter);
            Dummy = new DummyState(new GroundPosition(0, 0), dummyRefills);
            _closestDistance = fighter.Movement.BodyRadius + DummyState.BodyRadius;
            Reset();
        }

        public FighterState Fighter { get; }
        public DummyState Dummy { get; }

        /// <summary>Ticks left in the freeze after a hit.</summary>
        public int HitStop { get; private set; }

        /// <summary>
        /// What happened on the last tick. The list is reused, so read it before the next tick. Read it by index:
        /// <c>foreach</c> over this interface allocates memory every tick.
        /// </summary>
        public IReadOnlyList<CombatEvent> Events => _events;

        public int Distance => Fighter.Position.DistanceTo(Dummy.Position);

        private bool IsFree => Fighter.Action != FighterAction.Attack && Fighter.Action != FighterAction.Sidestep;

        public void Reset()
        {
            _events.Clear();
            _buffer.Clear();
            _detonator = null;
            HitStop = 0;
            Dummy.Reset();
            Fighter.Reset(new GroundPosition(Dummy.Position.X - StartDistance, Dummy.Position.Z));
        }

        public void FillPower() => Fighter.AddPower(Fighter.Data.MaxPower);

        public void HurtFighter(int amount) => Fighter.LoseHealth(amount);

        public void ClearMarks()
        {
            _detonator = null;
            Dummy.ClearMarks();
        }

        internal void ForgetPresses() => _buffer.Clear();

        /// <summary>After a round: no more moves, and no marks left over unless they are being set off.</summary>
        internal void Settle()
        {
            _buffer.Clear();
            if (_detonator == null) Dummy.ClearMarks();
        }

        public void Tick(in FighterInput input)
        {
            _events.Clear();
            _buffer.Record(input);

            // The freeze stops the buffer's clock too, so a press during it is never lost.
            if (HitStop > 0)
            {
                HitStop--;
                return;
            }

            if (Fighter.Action == FighterAction.Finisher)
            {
                RunFinisher();
                return;
            }

            Fighter.ChargePower();
            Dummy.Tick();
            BurstMarks();
            Advance();
            if (IsFree) Obey(input);
            if (Fighter.Action == FighterAction.Attack) RunMove();
            _buffer.Age();
        }

        /// <summary>Moves the current action on by one frame, or ends it.</summary>
        private void Advance()
        {
            if (Fighter.Action == FighterAction.Sidestep)
            {
                Fighter.Frame++;
                if (Fighter.Frame > Fighter.Data.Movement.SidestepTicks) Fighter.Stand();
                else Circle();
            }
            else if (Fighter.Action == FighterAction.Attack)
            {
                Fighter.Frame++;
                switch (Fighter.Move.Frames.PhaseAt(Fighter.Frame))
                {
                    case MovePhase.Recovery:
                        TryFollowUp();
                        break;
                    case MovePhase.Finished:
                        Fighter.Stand();
                        break;
                }
            }
        }

        /// <summary>
        /// Recovery can be cut short by a follow-up from the move's own list, or, if the move hit, by a special.
        /// </summary>
        private void TryFollowUp()
        {
            if ((_buffer.Button & FighterButtons.Attacks) == 0) return;

            var next = Fighter.Data.FindFollowUp(Fighter.Move, _buffer.Button, _buffer.Direction);
            if (next == null && Fighter.HasHit && !Fighter.Move.IsSpecial)
            {
                next = Fighter.Data.FindStarter(_buffer.Button, _buffer.Direction);
                if (next != null && !next.IsSpecial) next = null;
            }

            if (next != null) TryStart(next);
        }

        private void Obey(in FighterInput input)
        {
            if ((_buffer.Button & FighterButtons.Sidesteps) != 0)
            {
                Fighter.StartSidestep(_buffer.Button == FighterButtons.SidestepLeft);
                _buffer.Clear();
                Circle();
                return;
            }

            if (_buffer.Button != FighterButtons.None)
            {
                var move = Fighter.Data.FindStarter(_buffer.Button, _buffer.Direction);
                if (move != null && TryStart(move)) return;
            }

            if (input.IsHeld(FighterButtons.Guard))
            {
                Fighter.Action = FighterAction.Guard;
            }
            else if (input.IsHeld(FighterButtons.Forward) && !input.IsHeld(FighterButtons.Back))
            {
                Fighter.Action = FighterAction.WalkForward;
                Step(Fighter.Data.Movement.WalkForward);
            }
            else if (input.IsHeld(FighterButtons.Back) && !input.IsHeld(FighterButtons.Forward))
            {
                Fighter.Action = FighterAction.WalkBack;
                Step(-Fighter.Data.Movement.WalkBack);
            }
            else
            {
                Fighter.Action = FighterAction.Idle;
            }
        }

        private bool TryStart(MoveData move)
        {
            _buffer.Clear();
            if (move.Cost > Fighter.Power)
            {
                _events.Add(new CombatEvent(CombatEventKind.SpecialRefused, move, 0));
                return false;
            }

            Fighter.SpendPower(move.Cost);
            Fighter.StartMove(move);
            _events.Add(new CombatEvent(CombatEventKind.MoveStarted, move, 1));
            return true;
        }

        private void RunMove()
        {
            var move = Fighter.Move;
            Step(move.AdvanceOnFrame(Fighter.Frame));

            if (Fighter.HasHit || move.Frames.PhaseAt(Fighter.Frame) != MovePhase.Active) return;
            if (!move.Hit.Box.Touches(Distance, DummyState.BodyRadius, DummyState.Height)) return;

            Fighter.HasHit = true;
            HitStop = move.Hit.HitStop;
            if (move.Effect == MoveEffect.Finisher)
            {
                Fighter.StartFinisher();
                _events.Add(new CombatEvent(CombatEventKind.FinisherStarted, move, move.Frames.FirstActiveFrame));
                return;
            }

            Fighter.AddPower(move.Hit.Power);
            Dummy.AddMarks(move.Hit.Marks);
            Dummy.TakeHit(move.Hit.Damage);
            _events.Add(new CombatEvent(CombatEventKind.HitLanded, move, Fighter.Frame, move.Hit.Damage));

            if (move.Effect == MoveEffect.PassThrough)
            {
                Fighter.Position =
                    Fighter.Position.AtDistanceFrom(Dummy.Position, -(_closestDistance + PassThroughRoom));
            }
            else if (move.Effect == MoveEffect.Detonate && Dummy.Marks > 0)
            {
                Dummy.HoldMarks();
                _detonator = move;
                _marksBurst = 0;
                _nextBurst = MarkBurstGap;
            }
        }

        private void BurstMarks()
        {
            if (_detonator == null) return;

            _nextBurst--;
            if (_nextBurst > 0) return;

            Dummy.RemoveMark();
            Dummy.TakeHit(_detonator.DamagePerMark);
            _events.Add(new CombatEvent(
                CombatEventKind.MarkBurst, _detonator, 0, _detonator.DamagePerMark, _marksBurst));
            _marksBurst++;
            _nextBurst = MarkBurstGap;
            if (Dummy.Marks == 0) _detonator = null;
        }

        private void RunFinisher()
        {
            _buffer.Clear();
            Fighter.Frame++;

            var move = Fighter.Move;
            var finisher = Fighter.Data.Finisher;
            var strike = finisher.StrikeAt(Fighter.Frame);
            if (strike >= 0)
            {
                Dummy.TakeHit(finisher.StrikeDamage);
                _events.Add(new CombatEvent(
                    CombatEventKind.FinisherStrike, move, Fighter.Frame, finisher.StrikeDamage, strike));
            }
            else if (Fighter.Frame == finisher.BurstFrame)
            {
                var rest = move.Hit.Damage - finisher.Strikes * finisher.StrikeDamage;
                Dummy.ClearMarks();
                Dummy.TakeHit(rest);
                _events.Add(new CombatEvent(CombatEventKind.FinisherBurst, move, Fighter.Frame, rest));
            }
            else if (Fighter.Frame > finisher.Total)
            {
                Fighter.Stand();
            }
        }

        private void Step(int towardDummy)
        {
            if (towardDummy == 0) return;

            var distance = Math.Clamp(Distance - towardDummy, _closestDistance, FarthestDistance);
            Fighter.Position = Fighter.Position.AtDistanceFrom(Dummy.Position, distance);
        }

        private void Circle()
        {
            var step = Fighter.Data.Movement.SidestepPerTick;
            Fighter.Position = Fighter.Position.CircledAround(Dummy.Position, Fighter.SidestepsLeft ? step : -step);
        }
    }
}
