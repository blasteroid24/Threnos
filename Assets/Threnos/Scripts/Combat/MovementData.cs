using System;

namespace Threnos.Combat
{
    /// <summary>How a fighter moves and how much room they take, in millimeters and ticks.</summary>
    public readonly struct MovementData
    {
        public MovementData(
            int bodyRadius, int hurtRadius, int height, int walkForward, int walkBack, int sidestepTicks,
            int sidestepPerTick, int dashForwardTicks, int dashForwardPerTick, int dashBackTicks, int dashBackPerTick)
        {
            if (bodyRadius < 1) throw new ArgumentOutOfRangeException(nameof(bodyRadius));
            if (hurtRadius < 1) throw new ArgumentOutOfRangeException(nameof(hurtRadius));
            if (height < 1) throw new ArgumentOutOfRangeException(nameof(height));
            if (walkForward < 1) throw new ArgumentOutOfRangeException(nameof(walkForward));
            if (walkBack < 1) throw new ArgumentOutOfRangeException(nameof(walkBack));
            if (sidestepTicks < 1) throw new ArgumentOutOfRangeException(nameof(sidestepTicks));
            if (sidestepPerTick < 1) throw new ArgumentOutOfRangeException(nameof(sidestepPerTick));
            if (dashForwardTicks < 1) throw new ArgumentOutOfRangeException(nameof(dashForwardTicks));
            if (dashForwardPerTick < 1) throw new ArgumentOutOfRangeException(nameof(dashForwardPerTick));
            if (dashBackTicks < 1) throw new ArgumentOutOfRangeException(nameof(dashBackTicks));
            if (dashBackPerTick < 1) throw new ArgumentOutOfRangeException(nameof(dashBackPerTick));

            BodyRadius = bodyRadius;
            HurtRadius = hurtRadius;
            Height = height;
            WalkForward = walkForward;
            WalkBack = walkBack;
            SidestepTicks = sidestepTicks;
            SidestepPerTick = sidestepPerTick;
            DashForwardTicks = dashForwardTicks;
            DashForwardPerTick = dashForwardPerTick;
            DashBackTicks = dashBackTicks;
            DashBackPerTick = dashBackPerTick;
        }

        /// <summary>A body that only stands there.</summary>
        private MovementData(int hurtRadius, int height)
        {
            this = default;
            BodyRadius = hurtRadius;
            HurtRadius = hurtRadius;
            Height = height;
        }

        /// <summary>The room a body and its guard need. Two bodies never come closer than both radii together.</summary>
        public int BodyRadius { get; }

        /// <summary>The part of the body that strikes can hit.</summary>
        public int HurtRadius { get; }

        public int Height { get; }
        public int WalkForward { get; }
        public int WalkBack { get; }
        public int SidestepTicks { get; }
        public int SidestepPerTick { get; }
        public int DashForwardTicks { get; }
        public int DashForwardPerTick { get; }
        public int DashBackTicks { get; }
        public int DashBackPerTick { get; }

        internal static MovementData Still(int hurtRadius, int height) => new MovementData(hurtRadius, height);
    }
}
