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

        /// <summary>One tick of flight.</summary>
        internal void Fly(int arenaRadius)
        {
            _before = Flown;
            Flown += Move.FlySpeed;
            Place = _start.MovedAlong(Aim, Flown);
            if (Flown > Move.Hit.Box.Reach || default(GroundPosition).DistanceTo(Place) > arenaRadius + Move.FlySpeed) Stop();
        }

        /// <summary>Whether it met this side on the way it flew this tick, so that not even a fast one can skip somebody.</summary>
        internal bool Meets(FighterState side)
        {
            var box = Move.Hit.Box;
            var body = side.Data.Movement;
            var (ahead, aside) = _start.Locate(side.Position, Aim);
            var room = box.Width + body.HurtRadius;
            return aside <= room && ahead + room >= _before && ahead - room <= Flown &&
                box.Bottom < side.Height + body.Height && box.Top > side.Height;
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
