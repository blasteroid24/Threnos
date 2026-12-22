using UnityEngine;

namespace Threnos.Game
{
    /// <summary>One round button on the phone's screen.</summary>
    internal sealed class TouchButton
    {
        private Vector2 _center;
        private float _radius;
        private int _fingers;

        public bool IsHeld => _fingers > 0;

        /// <summary>True for one rendered frame after each new touch, even if the finger is already up again.</summary>
        public bool WasPressed { get; private set; }

        public void Place(Vector2 center, float radius)
        {
            _center = center;
            _radius = radius;
        }

        /// <returns>0 at the center, 1 on the edge, more outside.</returns>
        public float DistanceFrom(Vector2 point) =>
            _radius > 0f ? (point - _center).magnitude / _radius : float.PositiveInfinity;

        public void Press()
        {
            _fingers++;
            WasPressed = true;
        }

        public void Release() => _fingers--;

        public void StartFrame() => WasPressed = false;
    }
}
