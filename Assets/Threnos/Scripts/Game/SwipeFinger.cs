using UnityEngine;

namespace Threnos.Game
{
    /// <summary>One finger on a strip. As long as it has hardly moved it may still be a tap, and the strip does not move.</summary>
    internal sealed class SwipeFinger
    {
        /// <summary>In panel units, about 8 dp on the shortest phones.</summary>
        private const float Slack = 24f;

        private float _start;

        public Vector2 At { get; private set; }
        public bool IsPushing { get; private set; }

        public void Grab(Vector2 at)
        {
            At = at;
            _start = at.x;
            IsPushing = false;
        }

        /// <returns>How far to the right the strip goes along.</returns>
        public float Drag(Vector2 at)
        {
            var from = At.x;
            At = at;
            if (IsPushing) return at.x - from;
            if (Mathf.Abs(at.x - _start) < Slack) return 0f;

            // From here on, not from where it began, or the strip would jump.
            IsPushing = true;
            return 0f;
        }
    }
}
