using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// How a hard hit moves the view: one push down and a soft swing back. Light hits leave it alone. Switching sides on every
    /// tick, or moving on every jab, does not read as weight in a fast fight, only as a screen that never stops buzzing.
    /// </summary>
    internal sealed class CameraJolt
    {
        /// <summary>Hits that freeze the fight for less than this do not move the view.</summary>
        public const int LightestHitStop = 8;

        /// <summary>From the lowest point to the highest one after it.</summary>
        public const int SwingTicks = 6;
        private const int HeaviestHitStop = 16;
        private const int LastTick = 16;
        private const float LeastMeters = 0.015f;
        private const float MostMeters = 0.055f;

        private float _size;
        private int _tick = LastTick;

        /// <summary>Meters up from where the view rests. Never more than a few centimeters.</summary>
        public float Height => -_size * Left * Mathf.Cos(Mathf.PI * _tick / SwingTicks);

        /// <summary>From 1 at the hit to 0.</summary>
        private float Left
        {
            get
            {
                var left = 1f - _tick / (float)LastTick;
                return left * left;
            }
        }

        /// <param name="hitStop">The freeze of the hit, which says how hard it was.</param>
        /// <param name="share">0 is nothing, 1 is all of it.</param>
        public void Hit(int hitStop, float share)
        {
            if (hitStop < LightestHitStop || share <= 0f) return;

            var size = share * Mathf.Lerp(
                LeastMeters, MostMeters, Mathf.InverseLerp(LightestHitStop, HeaviestHitStop, hitStop));
            if (size < _size * Left) return;

            _size = size;
            _tick = 0;
        }

        public void Tick()
        {
            if (_tick < LastTick) _tick++;
        }

        public void Stop() => _tick = LastTick;
    }
}
