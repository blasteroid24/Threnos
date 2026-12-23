using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Picks which moment of which reaction a fighter shows on each combat tick after a hit.</summary>
    internal sealed class ReactionPlayer
    {
        private const float TickSeconds = 1f / CombatClock.TicksPerSecond;
        private const int EaseTicks = 2;

        /// <summary>The body whips from upright to fully bent in this many ticks, inside the freeze.</summary>
        private const int SnapTicks = 3;
        private const float SnapFrom = 0.35f;

        /// <summary>In the freeze after the snap the body still sinks a little, or it would look like a pause.</summary>
        private const float FreezeSpeed = 0.15f;

        /// <summary>In millimeters.</summary>
        private const int HeadHeight = 1250;
        private const int LegHeight = 700;

        private const int HardFreeze = 5;
        private const int StaggerFreeze = 12;
        private const int ThrowSnapTicks = 5;
        private const float ThrowSnapSeconds = 0.13f;

        /// <summary>A beaten fighter first reels through the long freeze, then spins and drops.</summary>
        private const float KnockoutFrom = 0.25f;
        private const int KnockoutEaseTicks = 8;
        private const float KnockoutSettleSpeed = 1.4f;

        private readonly Reactions _reactions;
        private FighterAction _action;
        private int _lastFrame;
        private int _ticks;
        private float _time;
        private Reactions.Flinch _flinch;
        private bool _reels;

        public ReactionPlayer(Reactions reactions)
        {
            _reactions = reactions;
        }

        public void Stop() => _action = FighterAction.Idle;

        /// <param name="freeze">Ticks left in the freeze. On the tick of a hit that is how hard it was.</param>
        /// <param name="frame">The frame to show, which in slow motion can lie between two.</param>
        /// <param name="moment">What to show.</param>
        /// <returns>False when there is no clip for this, and a pose has to do.</returns>
        public bool TryTick(FighterState side, int freeze, float frame, out ClipMoment moment)
        {
            var starts = side.Action != _action || side.Frame < _lastFrame;
            _action = side.Action;
            _lastFrame = side.Frame;
            if (starts)
            {
                _ticks = 0;
                _time = 0f;
                _flinch = Pick(side, freeze);
                _reels = side.Action == FighterAction.Down && !side.GetsUp;
            }

            _ticks++;
            moment = default;
            if (_flinch.Clip == null) return false;

            var before = _time;
            var clip = _flinch.Clip;
            var easeTicks = EaseTicks;
            if (_reels && frame > 0f)
            {
                _reels = false;
                _flinch = _reactions.Knockout;
                clip = _flinch.Clip;
                before = KnockoutFrom;
                easeTicks = KnockoutEaseTicks;
                starts = true;
            }

            if (side.Action == FighterAction.Down && !_reels)
            {
                var rise = FallPath.RiseAt(side.Frame, side.StunTicks);
                if (rise > 0f)
                {
                    var step = _reactions.GetUp.length / FallPath.RiseTicks;
                    moment = new ClipMoment(_reactions.GetUp, rise * _reactions.GetUp.length, step, EaseTicks);
                    return true;
                }

                _time = FallTime(side, frame);
            }
            else
            {
                _time = FlinchTime(side);
            }

            moment = new ClipMoment(clip, _time, Mathf.Max(0f, _time - before), easeTicks, starts);
            return true;
        }

        private Reactions.Flinch Pick(FighterState side, int freeze)
        {
            if (side.Action == FighterAction.Down)
            {
                if (!side.GetsUp) return _reactions.Stagger;
                return side.HitBy != null && HeightOf(side.HitBy) < LegHeight ? _reactions.SweepFall : _reactions.Fall;
            }

            if (side.Action == FighterAction.BlockStun) return freeze > HardFreeze ? _reactions.BlockHard : default;
            if (side.Action != FighterAction.HitStun) return default;

            if (_reactions.Lifts(side.HitBy.Id)) return _reactions.Lifted;
            if (_reactions.Staggers(side.HitBy.Id)) return _reactions.Stagger;

            var height = HeightOf(side.HitBy);
            if (height < LegHeight) return _reactions.Leg;
            if (freeze >= StaggerFreeze) return _reactions.Stagger;
            if (height >= HeadHeight) return freeze >= HardFreeze ? _reactions.HeadHard : _reactions.Head;
            return freeze >= HardFreeze ? _reactions.BodyHard : _reactions.Body;
        }

        private static int HeightOf(MoveData move) => (move.Hit.Box.Bottom + move.Hit.Box.Top) / 2;

        /// <summary>Bends at once, waits out the freeze and is upright again when the fighter can act.</summary>
        private float FlinchTime(FighterState side)
        {
            var peak = _flinch.Peak;
            if (_ticks < SnapTicks) return peak * Mathf.Lerp(SnapFrom, 1f, _ticks / (float)SnapTicks);
            if (side.Frame == 0) return peak + (_ticks - SnapTicks) * TickSeconds * FreezeSpeed;

            var passed = side.Frame / (float)side.StunTicks;
            return Mathf.Max(_time, Mathf.Lerp(peak, _flinch.Clip.length, passed));
        }

        /// <summary>Meets the floor on the tick the sound and the wave wait for.</summary>
        private float FallTime(FighterState side, float frame)
        {
            var land = FallPath.LandTickOf(side);
            var from = side.GetsUp ? ThrowSnapSeconds * Mathf.Min(1f, _ticks / (float)ThrowSnapTicks) : KnockoutFrom;
            var speed = side.GetsUp ? 1f : KnockoutSettleSpeed;
            return frame <= land
                ? Mathf.Lerp(from, _flinch.Peak, frame / land)
                : Mathf.Min(_flinch.Clip.length, _flinch.Peak + (frame - land) * TickSeconds * speed);
        }
    }
}
