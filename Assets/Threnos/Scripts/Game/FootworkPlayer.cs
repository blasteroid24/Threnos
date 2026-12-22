using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Picks which moment of which footwork clip a fighter shows on each combat tick.</summary>
    internal sealed class FootworkPlayer
    {
        private const float TickSeconds = 1f / CombatClock.TicksPerSecond;
        private const float LeastMove = 0.0001f;
        private const int StepEaseTicks = 14;
        private const int GuardEaseTicks = 8;
        private const int SidestepEaseTicks = 8;

        private readonly Footwork _footwork;
        private AnimationClip _clip;
        private float _time;

        public FootworkPlayer(Footwork footwork)
        {
            _footwork = footwork;
        }

        /// <summary>The first moment of the stance, which every attack settles into.</summary>
        public ClipMoment Settle()
        {
            _clip = null;
            return new ClipMoment(_footwork.Stance, 0f, 0f, StepEaseTicks);
        }

        /// <param name="moved">Meters the fighter moved this tick.</param>
        public ClipMoment Tick(FighterState fighter, float moved)
        {
            switch (fighter.Action)
            {
                case FighterAction.Sidestep:
                    _clip = null;
                    var clip = fighter.SidestepsLeft ? _footwork.SidestepLeft : _footwork.SidestepRight;
                    var step = clip.length / fighter.Data.Movement.SidestepTicks;
                    return new ClipMoment(clip, step * fighter.Frame, step, SidestepEaseTicks);
                case FighterAction.Guard:
                    return Loop(_footwork.Guard, TickSeconds, GuardEaseTicks);
                // Pushing against the dummy goes nowhere, so the feet stay put.
                case FighterAction.WalkForward when moved > LeastMove:
                    return Loop(_footwork.WalkForward, _footwork.WalkForward.length * moved / _footwork.ForwardStride);
                case FighterAction.WalkBack when moved > LeastMove:
                    return Loop(_footwork.WalkBack, _footwork.WalkBack.length * moved / _footwork.BackStride);
                default:
                    return Loop(_footwork.Stance, TickSeconds);
            }
        }

        private ClipMoment Loop(AnimationClip clip, float seconds, int easeTicks = StepEaseTicks)
        {
            _time = clip == _clip ? Mathf.Repeat(_time + seconds, clip.length) : seconds;
            _clip = clip;
            return new ClipMoment(clip, _time, seconds, easeTicks);
        }
    }
}
