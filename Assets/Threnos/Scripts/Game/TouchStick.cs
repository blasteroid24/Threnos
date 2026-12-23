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
        private const float LetGoBelow = 0.18f;

        /// <summary>Pressing the same way twice is a dash, so the second push has to be meant. A resting thumb wobbles less.</summary>
        private const float AgainFrom = 0.5f;
        private const float SidestepAt = 0.5f;
        private const float SidestepAgainBelow = 0.3f;

        /// <summary>
        /// Shares of the push. Down needs a steeper push than sideways, because a thumb that walks sideways droops, and
        /// that must not turn a knee into a low kick.
        /// </summary>
        private const float SidewaysShare = 0.38f;
        private const float DownShare = 0.57f;
        private const float UpShare = 0.71f;

        /// <summary>While a thumb holds down or sideways, the other one needs this much of the push. Otherwise a tremble adds it
        /// again and again.</summary>
        private const float SecondShare = 0.7f;

        /// <summary>A direction that is held stays until it is this much below its share, so a trembling thumb does not press
        /// it again and again. Rows of presses, which start specials, count each press.</summary>
        private const float ShareToSpare = 0.12f;

        private float _radius;
        private bool _sidestepUsed;
        private Vector2 _lastPush;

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
            _lastPush = Vector2.zero;
        }

        private void Aim(Vector2 direction, float strength)
        {
            var isHeld = Left || Right || Down;
            var isAgain = Vector2.Dot(direction, _lastPush) > 0f;
            var pushed = strength > (isHeld ? LetGoBelow : isAgain ? AgainFrom : DeadZone);
            var up = pushed && -direction.y > UpShare;
            var (left, right, down) = (Left, Right, Down);
            Left = pushed && !up && -direction.x > ShareFor(left, down, SidewaysShare);
            Right = pushed && !up && direction.x > ShareFor(right, down, SidewaysShare);
            Down = pushed && direction.y > ShareFor(down, left || right, DownShare);
            if (Left || Right || Down) _lastPush = direction;

            if (-direction.y * strength < SidestepAgainBelow) _sidestepUsed = false;
            if (!up || strength < SidestepAt || _sidestepUsed) return;

            _sidestepUsed = true;
            WasPushedUp = true;
        }

        private static float ShareFor(bool isHeld, bool otherIsHeld, float share) =>
            isHeld ? share - ShareToSpare : otherIsHeld ? SecondShare : share;
    }
}
