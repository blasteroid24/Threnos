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
        private const int DashEaseTicks = 4;

        /// <summary>The other foot comes down half a loop later.</summary>
        private const float OtherFoot = 0.5f;

        private readonly Footwork _footwork;
        private AnimationClip _clip;
        private float _time;
        private int _frame;

        public FootworkPlayer(Footwork footwork)
        {
            _footwork = footwork;
        }

        /// <summary>What the feet did on the last tick.</summary>
        public Footfall Footfall { get; private set; }

        /// <summary>The first moment of the stance, which every attack settles into.</summary>
        public ClipMoment Settle()
        {
            _clip = null;
            _frame = 0;
            Footfall = Footfall.None;
            return new ClipMoment(_footwork.Stance, 0f, 0f, StepEaseTicks);
        }

        /// <param name="moved">Meters the fighter moved this tick.</param>
        public ClipMoment Tick(FighterState fighter, float moved)
        {
            Footfall = Footfall.None;
            switch (fighter.Action)
            {
                case FighterAction.Sidestep:
                    Land(
                        fighter, fighter.Data.Movement.SidestepTicks,
                        fighter.SidestepsLeft ? _footwork.SidestepLeftStep : _footwork.SidestepRightStep, Footfall.Step);
                    return Once(
                        fighter.SidestepsLeft ? _footwork.SidestepLeft : _footwork.SidestepRight, fighter.Frame,
                        fighter.Data.Movement.SidestepTicks, SidestepEaseTicks);
                case FighterAction.DashForward:
                    Land(fighter, fighter.Data.Movement.DashForwardTicks, _footwork.DashForwardLanding, Footfall.Landing);
                    return Once(
                        _footwork.DashForward, fighter.Frame, fighter.Data.Movement.DashForwardTicks, DashEaseTicks);
                case FighterAction.DashBack:
                    Land(fighter, fighter.Data.Movement.DashBackTicks, _footwork.DashBackLanding, Footfall.Landing);
                    return Once(_footwork.DashBack, fighter.Frame, fighter.Data.Movement.DashBackTicks, DashEaseTicks);
                case FighterAction.Guard:
                    return Loop(_footwork.Guard, TickSeconds, FootRule.Stands, GuardEaseTicks);
                // Pushing against the dummy goes nowhere, so the feet stay put.
                case FighterAction.WalkForward when moved > LeastMove:
                    return Walk(_footwork.WalkForward, moved / _footwork.ForwardStride, _footwork.ForwardStep);
                case FighterAction.WalkBack when moved > LeastMove:
                    return Walk(_footwork.WalkBack, moved / _footwork.BackStride, _footwork.BackStep);
                default:
                    return Loop(_footwork.Stance, TickSeconds, FootRule.Stands);
            }
        }

        /// <summary>The walk to the starting place. It is counted from its end, so it always ends with the front foot of the stance coming down.</summary>
        /// <param name="ticksLeft">See <see cref="EntrancePath"/>.</param>
        public ClipMoment Enter(int ticksLeft)
        {
            var clip = _footwork.Entrance;
            var loopsLeft = EntrancePath.MetersLeft(ticksLeft, _footwork.EntranceSpeed) / _footwork.EntranceStride;
            var before = EntrancePath.MetersLeft(ticksLeft + 1, _footwork.EntranceSpeed) / _footwork.EntranceStride;

            // The other foot comes down half a loop later.
            Footfall = Mathf.CeilToInt(before / OtherFoot) != Mathf.CeilToInt(loopsLeft / OtherFoot) ? Footfall.Step : Footfall.None;
            _clip = null;
            _frame = 0;
            return new ClipMoment(
                clip, clip.length * Mathf.Repeat(-loopsLeft, 1f), clip.length * (before - loopsLeft), StepEaseTicks, false, Planted(FootRule.Steps));
        }

        /// <summary>In slow motion the same frame is shown on two ticks, but the foot comes down only once.</summary>
        private void Land(FighterState fighter, int ticks, float share, Footfall footfall)
        {
            if (fighter.Frame != _frame && fighter.JustReached(Mathf.RoundToInt(ticks * share))) Footfall = footfall;
            _frame = fighter.Frame;
        }

        /// <param name="loops">How much of one loop the feet go on this tick.</param>
        private ClipMoment Walk(AnimationClip clip, float loops, float step)
        {
            var before = clip == _clip ? _time / clip.length : 0f;
            // Also true when the loop starts again on the way.
            if (Mathf.Repeat(step - before, 1f) < loops ||
                _footwork.HearsBothFeet && Mathf.Repeat(step + OtherFoot - before, 1f) < loops) Footfall = Footfall.Step;
            return Loop(clip, clip.length * loops, _footwork.WalksUnplanted ? FootRule.Free : FootRule.Steps);
        }

        private ClipMoment Once(AnimationClip clip, int frame, int ticks, int easeTicks)
        {
            _clip = null;
            var step = clip.length / ticks;
            return new ClipMoment(clip, step * frame, step, easeTicks, frame == 1, Planted(FootRule.Steps));
        }

        private ClipMoment Loop(AnimationClip clip, float seconds, FootRule feet, int easeTicks = StepEaseTicks)
        {
            _frame = 0;
            _time = clip == _clip ? Mathf.Repeat(_time + seconds, clip.length) : seconds;
            _clip = clip;
            return new ClipMoment(clip, _time, seconds, easeTicks, false, Planted(feet));
        }

        private FootRule Planted(FootRule feet) => _footwork.PlantsFeet ? feet : FootRule.Free;
    }
}
