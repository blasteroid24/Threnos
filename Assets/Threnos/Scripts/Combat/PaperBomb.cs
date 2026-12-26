using System;

namespace Threnos.Combat
{
    /// <summary>
    /// A folded packet of paper. It flies along the line its fighter aimed at, sticks to whoever it meets, guard or not, or comes to lie
    /// on the floor, and bursts there when its fuse is over or when its fighter pulls it open. Each fighter who throws one has one that
    /// is used again and again.
    /// </summary>
    public sealed class PaperBomb
    {
        /// <summary>How far in front of the fighter's center the hand lets go of it.</summary>
        public const int StartAhead = 500;

        private readonly BombData _data;
        private MoveData _thrownWith;
        private GroundPosition _start;

        internal PaperBomb(BombData data) => _data = data;

        public BombState State { get; private set; }
        public bool IsOut => State != BombState.Away;

        /// <summary>Where it is on the floor plan. Stays readable after the burst.</summary>
        public GroundPosition Place { get; private set; }

        /// <summary>The line it flies along.</summary>
        public GroundPosition Aim { get; private set; }

        /// <summary>How far it has flown, in millimeters.</summary>
        public int Flown { get; private set; }

        /// <summary>Ticks since it was thrown, stuck to somebody or came to lie.</summary>
        public int Clock { get; private set; }

        /// <summary>Ticks until it bursts by itself. 0 while it flies.</summary>
        public int FuseLeft { get; private set; }

        /// <summary>Ticks until the next one can be thrown.</summary>
        public int RestLeft { get; private set; }

        internal bool CanBeThrown => State == BombState.Away && RestLeft == 0;

        /// <summary>Whether it is about to burst by itself.</summary>
        internal bool Warns => State is BombState.Stuck or BombState.Lying && FuseLeft <= _data.Warning;

        /// <summary>Whether it bursts on this tick. It waits for whoever lies on the floor with it, so it is never wasted on them.</summary>
        internal bool IsDue(FighterState target) =>
            State is BombState.Stuck or BombState.Lying && FuseLeft == 0 && (State == BombState.Lying || target.CanBeHit);

        internal void Throw(MoveData move, GroundPosition from, GroundPosition aim)
        {
            _thrownWith = move;
            _start = from.MovedAlong(aim, StartAhead);
            Place = _start;
            Aim = aim;
            Flown = 0;
            Clock = 0;
            FuseLeft = 0;
            State = BombState.Flying;
        }

        /// <summary>One tick of rest, flight or fuse.</summary>
        internal void PassTime(FighterState target, int arenaRadius)
        {
            switch (State)
            {
                case BombState.Away:
                    if (RestLeft > 0) RestLeft--;
                    break;
                case BombState.Flying:
                    Clock++;
                    Fly(target, arenaRadius);
                    break;
                case BombState.Stuck:
                    Clock++;
                    Follow(target);
                    if (FuseLeft > 0 && target.CanBeHit) FuseLeft--;
                    break;
                case BombState.Lying:
                    Clock++;
                    if (FuseLeft > 0) FuseLeft--;
                    break;
            }
        }

        /// <summary>Its place, once everybody has moved.</summary>
        internal void Follow(FighterState target)
        {
            if (State == BombState.Stuck) Place = target.Position;
        }

        /// <summary>Its fighter pulls it open: it bursts on this tick, wherever it is.</summary>
        internal void PullOpen()
        {
            if (State == BombState.Flying) State = BombState.Lying;
            FuseLeft = 0;
        }

        internal bool Reaches(FighterState target, MoveData burst)
        {
            if (!target.CanBeHit) return false;
            if (State == BombState.Stuck) return true;

            var box = burst.Hit.Box;
            var body = target.Data.Movement;
            return Place.DistanceTo(target.Position) <= box.Reach + body.HurtRadius &&
                box.Bottom < target.OffTheFloor + body.Height && box.Top > target.OffTheFloor;
        }

        internal bool IsNear(FighterState target, MoveData burst, int caution) => State == BombState.Stuck ||
            Place.DistanceTo(target.Position) <= burst.Hit.Box.Reach + target.Data.Movement.HurtRadius + caution;

        /// <summary>It is gone, burst or not.</summary>
        internal void End()
        {
            State = BombState.Away;
            RestLeft = _data.Rest;
        }

        /// <summary>For a new round.</summary>
        internal void Forget()
        {
            State = BombState.Away;
            RestLeft = 0;
        }

        /// <param name="owner">Who throws it.</param>
        internal void SaveOrRestore(SavedMoment moment, FighterData owner)
        {
            _thrownWith = moment.Keep(_thrownWith, owner, nameof(_thrownWith));
            _start = moment.Keep(_start, nameof(_start));
            State = (BombState)moment.Keep((int)State, nameof(State));
            Place = moment.Keep(Place, nameof(Place));
            Aim = moment.Keep(Aim, nameof(Aim));
            Flown = moment.Keep(Flown, nameof(Flown));
            Clock = moment.Keep(Clock, nameof(Clock));
            FuseLeft = moment.Keep(FuseLeft, nameof(FuseLeft));
            RestLeft = moment.Keep(RestLeft, nameof(RestLeft));
        }

        private void Fly(FighterState target, int arenaRadius)
        {
            var before = Flown;
            var box = _thrownWith.Hit.Box;
            Flown = Math.Min(box.Reach, Flown + _thrownWith.FlySpeed);
            Place = _start.MovedAlong(Aim, Flown).Within(arenaRadius);
            if (target.CanBeHit && Meets(target, before, box))
            {
                State = BombState.Stuck;
                FuseLeft = _data.Fuse;
                Clock = 0;
                Place = target.Position;
            }
            else if (Flown == box.Reach || !_start.MovedAlong(Aim, Flown).Equals(Place))
            {
                State = BombState.Lying;
                FuseLeft = _data.FloorFuse;
                Clock = 0;
            }
        }

        /// <summary>Whether they stood on the way it flew this tick. Somebody nearer than the hand that throws it counts too.</summary>
        private bool Meets(FighterState target, int before, in HitBox box)
        {
            var body = target.Data.Movement;
            var (ahead, aside) = _start.Locate(target.Position, Aim);
            var room = box.Width + body.HurtRadius;
            return aside <= room && ahead - room <= Flown && ahead + room >= (before == 0 ? -StartAhead : before) &&
                box.Bottom < target.OffTheFloor + body.Height && box.Top > target.OffTheFloor;
        }
    }
}
