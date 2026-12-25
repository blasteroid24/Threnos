using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Combat starts and stops a fighter within one tick, which no body with weight can do. This lets the hips stay back a
    /// little when the feet set off, and run on a little when they stop: a weight on a spring that is pulled along.
    /// </summary>
    internal sealed class BodyWeight
    {
        /// <summary>How fast the spring answers, for each tick. The hips are farthest behind after about five.</summary>
        private const float Pull = 0.2f;

        /// <summary>In meters. The feet stay on the floor, so the legs have to reach.</summary>
        private const float MostShift = 0.09f;

        private Vector3 _speed;
        private Vector3 _bodySpeed;
        private bool _isMoving;

        /// <summary>Meters in the world from where combat has the body.</summary>
        public Vector3 Shift { get; private set; }

        public void Forget()
        {
            Shift = Vector3.zero;
            _speed = Vector3.zero;
            _isMoving = false;
        }

        /// <param name="moved">Meters combat moved the body on this tick.</param>
        public void Tick(Vector3 moved)
        {
            // Whoever comes out of a strike brings no speed along that the clip does not show already.
            if (_isMoving) _speed -= moved - _bodySpeed;
            _isMoving = true;
            _bodySpeed = moved;
            // It comes to rest as fast as it can without swinging back.
            _speed += -Pull * Pull * Shift - 2f * Pull * _speed;
            Shift = Vector3.ClampMagnitude(Shift + _speed, MostShift);
        }
    }
}
