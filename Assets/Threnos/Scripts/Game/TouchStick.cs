using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The stick for the left thumb. It appears where the thumb lands and follows it, so nobody has to look for it.
    /// Points are in panel units, where Y grows downward.
    /// </summary>
    internal sealed class TouchStick
    {
        /// <summary>Shares of the stick's radius.</summary>
        private const float DeadZone = 0.3f;
        private const float SidestepAt = 0.5f;
        private const float SidestepAgainBelow = 0.3f;

        /// <summary>
        /// Shares of the push. Down needs a steeper push than sideways, because a thumb that walks sideways droops, and
        /// that must not turn a knee into a low kick.
        /// </summary>
        private const float SidewaysShare = 0.38f;
        private const float DownShare = 0.57f;
        private const float UpShare = 0.71f;

        private float _radius;
        private bool _sidestepUsed;

        /// <summary>Where the stick rests while nobody touches it.</summary>
        public Vector2 Home { get; private set; }
        public Vector2 Center { get; private set; }
        public Vector2 Knob { get; private set; }

        public bool Left { get; private set; }
        public bool Right { get; private set; }
        public bool Down { get; private set; }

        /// <summary>True for one rendered frame. The stick must come back down before the next sidestep.</summary>
        public bool WasPushedUp { get; private set; }

        public void Place(Vector2 home, float radius)
        {
            Home = home;
            _radius = radius;
        }

        public void StartFrame() => WasPushedUp = false;

        public void Press(Vector2 at)
        {
            Center = at;
            Knob = at;
        }

        public void Move(Vector2 at)
        {
            Knob = at;
            var push = at - Center;
            var length = push.magnitude;

            // The stick is dragged along, so turning around never needs a long way back.
            if (length > _radius)
            {
                Center = at - push * (_radius / length);
                length = _radius;
            }

            Aim(push.normalized, length / _radius);
        }

        public void Release()
        {
            Aim(Vector2.zero, 0f);
            _sidestepUsed = false;
        }

        private void Aim(Vector2 direction, float strength)
        {
            var pushed = strength > DeadZone;
            var up = pushed && -direction.y > UpShare;
            Left = pushed && !up && direction.x < -SidewaysShare;
            Right = pushed && !up && direction.x > SidewaysShare;
            Down = pushed && direction.y > DownShare;

            if (-direction.y * strength < SidestepAgainBelow) _sidestepUsed = false;
            if (!up || strength < SidestepAt || _sidestepUsed) return;

            _sidestepUsed = true;
            WasPushedUp = true;
        }
    }
}
