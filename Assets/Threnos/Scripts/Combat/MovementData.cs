using System;

namespace Threnos.Combat
{
    /// <summary>How a fighter moves and how much room they take, in millimeters and ticks.</summary>
    public readonly struct MovementData
    {
        public MovementData(int bodyRadius, int walkForward, int walkBack, int sidestepTicks, int sidestepPerTick)
        {
            if (bodyRadius < 1) throw new ArgumentOutOfRangeException(nameof(bodyRadius));
            if (walkForward < 1) throw new ArgumentOutOfRangeException(nameof(walkForward));
            if (walkBack < 1) throw new ArgumentOutOfRangeException(nameof(walkBack));
            if (sidestepTicks < 1) throw new ArgumentOutOfRangeException(nameof(sidestepTicks));
            if (sidestepPerTick < 1) throw new ArgumentOutOfRangeException(nameof(sidestepPerTick));

            BodyRadius = bodyRadius;
            WalkForward = walkForward;
            WalkBack = walkBack;
            SidestepTicks = sidestepTicks;
            SidestepPerTick = sidestepPerTick;
        }

        public int BodyRadius { get; }
        public int WalkForward { get; }
        public int WalkBack { get; }
        public int SidestepTicks { get; }
        public int SidestepPerTick { get; }
    }
}
