using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Picks which moment of which reaction a fighter shows on each combat tick after a hit.</summary>
    internal sealed class ReactionPlayer
    {
        private const float TickSeconds = 1f / CombatClock.TicksPerSecond;
        private const int EaseTicks = 2;
        private const int GuardEaseTicks = 4;

        /// <summary>From a strike that was held back into the fall past it.</summary>
        private const int ReleaseEaseTicks = 6;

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

        /// <summary>A beaten fighter first reels through the long freeze, then goes down. The spin starts upright, and is joined here.</summary>
        private const float SpinFrom = 0.25f;
        private const int KnockoutEaseTicks = 8;

        /// <summary>So long a beaten fighter still stands and has to go along with the push.</summary>
        private const int LastStepTicks = 12;
        private const float KnockoutSettleSpeed = 1.4f;

        /// <summary>A hit in the air is seen for at least this long before the body begins to come down.</summary>
        private const int LeastAirFlinch = 4;
        private const int AirEaseTicks = 6;
        private const float VictimSagSpeed = 0.3f;

        /// <summary>As long as the hands take to pull them in.</summary>
        private const int GripEaseTicks = 7;

        private readonly Reactions _reactions;
        private readonly bool _plantsFeet;
        private readonly AnimationClip _guard;
        private FighterAction _action;
        private int _lastFrame;
        private int _ticks;
        private float _time;
        private Reactions.Flinch _flinch;
        private bool _reels;
        private float _fallsFrom;
        private bool _staysDown;
        private bool _comesDown;
        private bool _hasLanded;

        /// <param name="plantsFeet">Whether standing feet stay on the floor, and step when a blow drives the body along.</param>
        /// <param name="guard">Optional. Takes a light blow on the guard when there is no clip for that. The shock of the blow does the rest.</param>
        public ReactionPlayer(Reactions reactions, bool plantsFeet = false, AnimationClip guard = null)
        {
            _reactions = reactions;
            _plantsFeet = plantsFeet;
            _guard = guard;
        }

        /// <summary>Whether another reaction began on the last tick.</summary>
        public bool HasBegun { get; private set; }

        public void Stop()
        {
            _action = FighterAction.Idle;
            HasBegun = false;
        }

        /// <param name="freeze">Ticks left in the freeze. On the tick of a hit that is how hard it was.</param>
        /// <param name="frame">The frame to show, which in slow motion can lie between two.</param>
        /// <param name="isLifted">Whether a finisher holds them off the floor, or did until it let go.</param>
        /// <param name="victim">Made for the finisher that holds them, one frame for each of its ticks. Can be null.</param>
        /// <param name="made">Made for the move that hit them, on their feet, thrown down or in the air. Without a clip the usual
        /// reactions do.</param>
        /// <param name="moment">What to show.</param>
        /// <returns>False when there is no clip for this, and a pose has to do.</returns>
        public bool TryTick(FighterState side, int freeze, float frame, bool isLifted, AnimationClip victim,
            in Reactions.Flinch made, out ClipMoment moment)
        {
            var starts = Begin(side, freeze, isLifted, made);
            moment = default;
            if (victim != null && side.Action is FighterAction.Caught or FighterAction.Down)
            {
                moment = AsVictim(side, frame, victim);
                return true;
            }

            if (side.Action == FighterAction.Caught)
                return isLifted && _reactions.HasAirHit && TryHang(side.Opponent, out moment);
            if (side.Action == FighterAction.Airborne || side.Action == FighterAction.Down && (side.FellFromAir || isLifted))
            {
                moment = side.Action == FighterAction.Airborne
                    ? InTheAir(side, frame, side.StunTicks - frame)
                    : AfterTheAir(side, frame, starts);
                return true;
            }

            if (_flinch.Clip == null)
            {
                if (_guard == null || side.Action != FighterAction.BlockStun) return false;

                _time = Mathf.Repeat(_ticks * TickSeconds, _guard.length);
                moment = new ClipMoment(_guard, _time, TickSeconds, GuardEaseTicks, starts, FeetOf(side));
                return true;
            }

            var before = _time;
            var clip = _flinch.Clip;
            // Whoever bends from the very first moment comes out of a strike and not out of a hit.
            var easeTicks = _flinch.Peak > 0f ? EaseTicks : ReleaseEaseTicks;
            if (_reels && frame > 0f)
            {
                _reels = false;
                _flinch = KnockoutBy(side.HitBy);
                _fallsFrom = _flinch.Clip == _reactions.Knockout.Clip ? SpinFrom : 0f;
                clip = _flinch.Clip;
                before = _fallsFrom;
                easeTicks = KnockoutEaseTicks;
                starts = true;
            }

            if (side.Action == FighterAction.Down && !_reels)
            {
                if (TryGetUp(side, EaseTicks, out moment)) return true;
                if (FallPath.IsThrownDown(side) && TryStayDown(side, frame, out moment)) return true;

                _time = FallTime(side, frame);
            }
            else
            {
                _time = FlinchTime(side);
            }

            moment = new ClipMoment(clip, _time, Mathf.Max(0f, _time - before), easeTicks, starts, FeetOf(side));
            return true;
        }

        /// <summary>In the freeze the feet hold. After it the push comes, and they have to go along.</summary>
        private FootRule FeetOf(FighterState side)
        {
            var stands = side.Action != FighterAction.Down ||
                !side.GetsUp && !FallPath.IsThrownDown(side) && !side.FellFromAir && side.Frame < LastStepTicks;
            if (!_plantsFeet || !stands) return FootRule.Free;
            return side.Frame == 0 ? FootRule.Holds : FootRule.Catches;
        }

        /// <summary>For somebody who is thrown by the hands of another, until they get up.</summary>
        public ClipMoment Carried(FighterState side, int freeze, CarriedBody body, float frame, float pace)
        {
            Begin(side, freeze, false, default);
            var seconds = body.Seconds(frame);
            var step = frame > 0f ? seconds - body.Seconds(Mathf.Max(0f, frame - pace)) : 0f;
            return new ClipMoment(body.Clip, Mathf.Min(body.Clip.length, seconds), step, GripEaseTicks, body.Starts);
        }

        /// <returns>Whether this is another reaction than on the last tick.</returns>
        private bool Begin(FighterState side, int freeze, bool isLifted, in Reactions.Flinch made)
        {
            var starts = side.Action != _action || side.Frame < _lastFrame;
            _action = side.Action;
            _lastFrame = side.Frame;
            if (starts)
            {
                _ticks = 0;
                _time = 0f;
                _flinch = isLifted ? _reactions.AirHit
                    : made.Clip != null && side.Action is FighterAction.HitStun or FighterAction.Airborne or FighterAction.Down ? made
                    : Pick(side, freeze);
                _reels = side.Action == FighterAction.Down && !side.GetsUp && !FallPath.IsThrownDown(side);
                _staysDown = false;
                _comesDown = false;
                _hasLanded = false;
            }

            _ticks++;
            HasBegun = starts;
            return starts;
        }

        private bool TryGetUp(FighterState side, int easeTicks, out ClipMoment moment)
        {
            var rise = FallPath.RiseAt(side.Frame, side.StunTicks);
            var clip = _reactions.GetUp;
            moment = new ClipMoment(clip, rise * clip.length, clip.length / FallPath.RiseTicks, easeTicks);
            return rise > 0f;
        }

        /// <summary>A fall ends where getting up begins. Whoever does not get up lies flat instead.</summary>
        private bool TryStayDown(FighterState side, float frame, out ClipMoment moment)
        {
            moment = default;
            var land = FallPath.LandTickOf(side);
            var flat = _reactions.StaysDown;
            if (side.GetsUp || flat.Clip == null || frame < land) return false;

            var starts = !_staysDown;
            _staysDown = true;
            var time = Mathf.Min(flat.Clip.length, flat.Peak + (frame - land) * TickSeconds);
            moment = new ClipMoment(flat.Clip, time, TickSeconds, AirEaseTicks, starts);
            return true;
        }

        /// <summary>First the hit, then the way down. That one always ends on the tick on which the floor comes.</summary>
        /// <param name="ticksLeft">Until the floor comes.</param>
        private ClipMoment InTheAir(FighterState side, float frame, float ticksLeft)
        {
            var before = _time;
            var fall = _reactions.AirFall;
            var fallTicks = fall.Peak / TickSeconds;
            if (_comesDown || ticksLeft <= fallTicks && frame >= LeastAirFlinch)
            {
                var starts = !_comesDown;
                _comesDown = true;
                _time = Mathf.Max(0f, fall.Peak - ticksLeft * TickSeconds);
                if (starts) before = _time - TickSeconds;
                return new ClipMoment(fall.Clip, _time, Mathf.Max(0f, _time - before), AirEaseTicks, starts);
            }

            var peak = _flinch.Peak;
            if (_ticks < SnapTicks) _time = peak * Mathf.Lerp(SnapFrom, 1f, _ticks / (float)SnapTicks);
            else if (frame <= 0f) _time = peak + (_ticks - SnapTicks) * TickSeconds * FreezeSpeed;
            else
            {
                // A clip that is too short for the flight is played slower, so nobody freezes in the air.
                var span = Mathf.Max(1f, frame + ticksLeft - fallTicks) * TickSeconds;
                var speed = Mathf.Min(1f, (_flinch.Clip.length - peak) / span);
                _time = Mathf.Max(_time, peak + frame * TickSeconds * speed);
            }

            return new ClipMoment(_flinch.Clip, _time, Mathf.Max(0f, _time - before), EaseTicks, _ticks == 1);
        }

        /// <summary>On the floor after a flight, or on the way there after a finisher let go.</summary>
        private ClipMoment AfterTheAir(FighterState side, float frame, bool starts)
        {
            var lands = FallPath.LandTickOf(side);
            if (frame < lands) return InTheAir(side, frame, lands - frame);
            if (TryGetUp(side, AirEaseTicks, out var moment) || TryStayDown(side, frame, out moment)) return moment;

            var land = _reactions.AirLand;
            var time = Mathf.Min(land.Clip.length, land.Peak + (frame - lands) * TickSeconds);
            // Without a clip of its own the landing is the rest of the fall, which goes on as if nothing had happened.
            var isNew = land.Clip != _reactions.AirFall.Clip && !_hasLanded;
            _hasLanded = true;
            return new ClipMoment(land.Clip, time, TickSeconds, starts || isNew ? EaseTicks : AirEaseTicks, isNew);
        }

        /// <summary>The clip knows the whole finisher and the way down, so it is only left for getting up.</summary>
        private ClipMoment AsVictim(FighterState side, float frame, AnimationClip victim)
        {
            var finisher = side.Opponent.Data.Finisher;
            var tick = (float)side.Opponent.Frame;
            if (side.Action == FighterAction.Down)
            {
                if (TryGetUp(side, AirEaseTicks, out var rises)) return rises;

                tick = finisher.BurstFrame + VictimFallAt(frame, FallPath.LandTickOf(side));
            }

            return new ClipMoment(victim, Mathf.Min(victim.length, tick * TickSeconds), TickSeconds, AirEaseTicks);
        }

        /// <summary>The beaten hang there longer. They sag a little meanwhile, or it would look like a pause.</summary>
        private static float VictimFallAt(float frame, int lands)
        {
            var waits = lands - FallPath.LandTick;
            // Whoever is ridden down has a clip that knows when.
            if (waits <= 0) return frame;
            if (frame >= lands) return frame - waits;

            var sagged = waits * VictimSagSpeed;
            return frame < waits
                ? frame * VictimSagSpeed
                : Mathf.Lerp(sagged, FallPath.LandTick, (frame - waits) / FallPath.LandTick);
        }

        /// <summary>Thrown about by every blow of the finisher, high above the floor.</summary>
        private bool TryHang(FighterState attacker, out ClipMoment moment)
        {
            moment = default;
            var finisher = attacker.Data.Finisher;
            var sinceFirst = attacker.Frame - finisher.FirstStrike;
            if (sinceFirst < 0) return false;

            var strike = Mathf.Min(sinceFirst / finisher.StrikeGap, finisher.Strikes - 1);
            var since = sinceFirst - strike * finisher.StrikeGap;
            var hit = _reactions.AirHit;
            var time = since < SnapTicks
                ? hit.Peak * Mathf.Lerp(SnapFrom, 1f, (since + 1f) / SnapTicks)
                : Mathf.Min(hit.Clip.length, hit.Peak + (since - SnapTicks) * TickSeconds);
            moment = new ClipMoment(hit.Clip, time, TickSeconds, AirEaseTicks, since == 0);
            return true;
        }

        private Reactions.Flinch Pick(FighterState side, int freeze)
        {
            if (side.Action == FighterAction.Airborne) return side.AirHits > 1 ? _reactions.AirHit : _reactions.Launched;
            if (side.Action == FighterAction.Down)
            {
                if (!side.GetsUp && !FallPath.IsThrownDown(side)) return _reactions.Stagger;
                return side.HitBy != null && HeightOf(side.HitBy) < LegHeight ? _reactions.SweepFall : _reactions.Fall;
            }

            if (side.Action == FighterAction.BlockStun)
                return freeze > HardFreeze ? _reactions.BlockHard : _reactions.BlockLight;
            if (side.Action != FighterAction.HitStun) return default;

            if (_reactions.Lifts(side.HitBy.Id)) return _reactions.Lifted;
            if (_reactions.Staggers(side.HitBy.Id)) return _reactions.Stagger;

            var height = HeightOf(side.HitBy);
            if (height < LegHeight) return _reactions.Leg;
            if (freeze >= StaggerFreeze) return _reactions.Stagger;
            if (height >= HeadHeight) return freeze >= HardFreeze ? _reactions.HeadHard : _reactions.Head;
            return freeze >= HardFreeze ? _reactions.BodyHard : _reactions.Body;
        }

        /// <summary>How the last blow of a round takes them down: by where it lands, and to the head also by how hard it is.</summary>
        private Reactions.Flinch KnockoutBy(MoveData move)
        {
            if (move == null) return _reactions.Knockout;

            var height = HeightOf(move);
            var own = height < LegHeight ? _reactions.KnockoutLegs
                : height < HeadHeight ? _reactions.KnockoutBody
                : move.Hit.HitStop < HardFreeze ? _reactions.KnockoutHead : default;
            return own.Clip != null ? own : _reactions.Knockout;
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
            var isThrown = side.GetsUp || FallPath.IsThrownDown(side);
            var from = isThrown ? ThrowSnapSeconds * Mathf.Min(1f, _ticks / (float)ThrowSnapTicks) : _fallsFrom;
            var speed = isThrown || _flinch.Clip != _reactions.Knockout.Clip ? 1f : KnockoutSettleSpeed;
            return frame < land
                ? Mathf.Lerp(from, _flinch.Peak, frame / land)
                : Mathf.Min(_flinch.Clip.length, _flinch.Peak + (frame - land) * TickSeconds * speed);
        }
    }
}
