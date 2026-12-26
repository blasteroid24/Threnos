using System;

namespace Threnos.Combat
{
    /// <summary>
    /// A rock on its way across the arena, along the line its fighter aimed at when the move started. It meets one target, blocked or
    /// not, and is gone at the edge of the arena. Each fighter has a few of them that are used again and again.
    /// </summary>
    public sealed class FlyingRock
    {
        /// <summary>How far in front of the fighter's center it starts.</summary>
        public const int StartAhead = 600;

        /// <summary>Whoever holds back guards this many ticks before it arrives.</summary>
        private const int CautionTicks = 8;

        /// <summary>Extra space beside its way, for someone who wants to guard in time.</summary>
        private const int CautionAside = 250;

        private GroundPosition _start;
        private int _before;

        public bool IsFlying { get; private set; }

        /// <summary>The move that threw it. Stays readable after it is gone.</summary>
        public MoveData Move { get; private set; }

        /// <summary>Which rock of its move it is, counted from 0.</summary>
        public int Index { get; private set; }

        public GroundPosition Aim { get; private set; }
        public GroundPosition Place { get; private set; }

        /// <summary>How far it has flown, in millimeters.</summary>
        public int Flown { get; private set; }

        internal void Throw(MoveData move, int index, GroundPosition from, GroundPosition aim)
        {
            Move = move;
            Index = index;
            Aim = aim;
            _start = from.MovedAlong(aim, StartAhead);
            Place = _start;
            Flown = 0;
            _before = 0;
            IsFlying = true;
        }

        internal void Stop() => IsFlying = false;

        /// <param name="owner">Who throws it.</param>
        internal void SaveOrRestore(SavedMoment moment, FighterData owner)
        {
            IsFlying = moment.Keep(IsFlying, nameof(IsFlying));
            Move = moment.Keep(Move, owner, nameof(Move));
            Index = moment.Keep(Index, nameof(Index));
            Aim = moment.Keep(Aim, nameof(Aim));
            Place = moment.Keep(Place, nameof(Place));
            Flown = moment.Keep(Flown, nameof(Flown));
            _start = moment.Keep(_start, nameof(_start));
            _before = moment.Keep(_before, nameof(_before));
        }

        /// <summary>One tick of flight.</summary>
        internal void Fly(int arenaRadius)
        {
            _before = Flown;
            Flown += Move.FlySpeed;
            Place = _start.MovedAlong(Aim, Flown);
            if (Flown > Move.Hit.Box.Reach || default(GroundPosition).DistanceTo(Place) > arenaRadius + Move.FlySpeed) Stop();
        }

        /// <summary>Whether it met this side on the way it flew this tick, so that not even a fast one can skip somebody.</summary>
        internal bool Meets(FighterState side) =>
            IsOnTheWay(side.Position, side.Data.Movement.HurtRadius, side.Data.Movement.Height, side.OffTheFloor, _before, Flown);

        /// <summary>Whether it goes through something on the floor on its next tick.</summary>
        internal bool WillMeet(GroundPosition place, int radius, int height) =>
            IsOnTheWay(place, radius, height, 0, Flown, Flown + Move.FlySpeed);

        private bool IsOnTheWay(GroundPosition place, int radius, int height, int bottom, int from, int to)
        {
            var box = Move.Hit.Box;
            var (ahead, aside) = _start.Locate(place, Aim);
            var room = box.Width + radius;
            return aside <= room && ahead + room >= from && ahead - room <= to &&
                box.Bottom < bottom + height && box.Top > bottom;
        }

        internal bool IsNear(FighterState side)
        {
            if (!IsFlying) return false;

            var (ahead, aside) = _start.Locate(side.Position, Aim);
            var room = Move.Hit.Box.Width + side.Data.Movement.HurtRadius;
            var left = ahead - Flown;
            return left >= -room && left <= room + CautionTicks * Move.FlySpeed && aside <= room + CautionAside;
        }
    }
}
