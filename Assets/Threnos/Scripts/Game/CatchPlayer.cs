using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// What a fighter shows after catching a blow. In combat the move is over on that very tick, so this goes on by itself
    /// until the fighter does something else.
    /// </summary>
    internal sealed class CatchPlayer
    {
        private const float TickSeconds = 1f / CombatClock.TicksPerSecond;

        /// <summary>The hand is at the blow at once: the freeze hides how it got there.</summary>
        private const int EaseTicks = 2;

        /// <summary>How long the palm goes along with the blow after the freeze.</summary>
        private const float LetGoTicks = 6f;

        /// <summary>Meters from the fighter to the open palm.</summary>
        private const float PalmReach = 0.55f;
        private const float LeastPalmReach = 0.25f;

        /// <summary>Meters a strike keeps of its own length, however close the two stand.</summary>
        private const float LeastStrike = 0.3f;

        private AnimationClip _clip;
        private float _ticks;
        private bool _starts;

        public bool IsOn => _clip != null;

        /// <summary>Ticks since the blow was caught.</summary>
        public float Ticks => _ticks;

        /// <summary>1 while the palm holds the blow, then down to 0.</summary>
        public float Grip { get; private set; }

        /// <summary>How far from the one who strikes a caught fist or foot stops, in meters.</summary>
        /// <param name="distance">Between the two fighters, in meters.</param>
        public static float StrikeStopsAt(float distance) =>
            distance - Mathf.Clamp(distance - LeastStrike, LeastPalmReach, PalmReach);

        public void Start(AnimationClip clip)
        {
            _clip = clip;
            _ticks = 0f;
            _starts = true;
            Grip = 1f;
        }

        public void Stop()
        {
            _clip = null;
            Grip = 0f;
        }

        /// <param name="moved">Whether the fighter walked on this tick.</param>
        /// <param name="ticks">Less than 1 in slow motion.</param>
        /// <returns>False when there is nothing of it left to show.</returns>
        public bool TryTick(FighterState side, bool isFrozen, bool moved, float ticks, out ClipMoment moment)
        {
            moment = default;
            if (_clip == null) return false;

            var starts = _starts;
            if (!starts) _ticks += ticks;
            _starts = false;
            if (side.Action != FighterAction.Idle || moved || _ticks * TickSeconds >= _clip.length)
            {
                Stop();
                return false;
            }

            if (!isFrozen) Grip = Mathf.MoveTowards(Grip, 0f, ticks / LetGoTicks);
            moment = new ClipMoment(_clip, _ticks * TickSeconds, starts ? 0f : ticks * TickSeconds, EaseTicks, starts);
            return true;
        }
    }
}
