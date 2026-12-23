using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Picks which moment of which clip a fighter shows on each tick of a finisher.</summary>
    internal sealed class FinisherPlayer
    {
        public const int WindUpTicks = 7;

        private const int StrikeEaseTicks = 5;
        private const int EndingEaseTicks = 8;
        private const int TurnAwayTicks = 36;
        private const int TurnBackTicks = 36;
        private const int FadeOutTicks = 9;
        private const int NoPart = -1;

        private readonly CapturedFinisher _clips;
        private int _part = NoPart;

        public FinisherPlayer(CapturedFinisher clips)
        {
            _clips = clips;
        }

        public void Stop() => _part = NoPart;

        /// <param name="opening">The move that connected. It stays out until the first dash.</param>
        /// <param name="rest">What the finisher settles into.</param>
        /// <param name="surface">Meters from the fighter to the target.</param>
        public CapturedFrame Tick(
            CapturedMove opening, FinisherData finisher, int frame, in ClipMoment rest, float surface)
        {
            var toFirst = frame + FinisherPath.DashLeadTicks - finisher.FirstStrike;
            var endingFrame = frame - finisher.LastStrike - finisher.StrikeGap;
            var part = toFirst < 0 ? 0
                : endingFrame > 0 ? finisher.Strikes + 1
                : 1 + Mathf.Min(toFirst / finisher.StrikeGap, finisher.Strikes - 1);
            // The opening is still on screen from the move itself, so it does not start again.
            var starts = part != _part && part > 0;
            _part = part;

            if (part == 0)
            {
                var held = opening.TimeAroundHit(frame, WindUpTicks, finisher.FirstStrike);
                return StrikeFrame(opening, held, 0f, rest, false, surface);
            }

            if (part <= finisher.Strikes)
            {
                var strike = _clips.StrikeAt(part - 1);
                var fromHit = frame - finisher.FirstStrike - (part - 1) * finisher.StrikeGap;
                var hold = finisher.StrikeGap - FinisherPath.DashLeadTicks;
                var time = strike.TimeAroundHit(fromHit, WindUpTicks, hold);
                var before = strike.TimeAroundHit(fromHit - 1, WindUpTicks, hold);
                return StrikeFrame(strike, time, time - before, rest, starts, surface);
            }

            var ticks = finisher.Total - finisher.LastStrike - finisher.StrikeGap;
            var burst = finisher.Silence - finisher.StrikeGap;
            var now = EndingTime(endingFrame, ticks, burst);
            return new CapturedFrame(
                new ClipMoment(_clips.Ending, now, now - EndingTime(endingFrame - 1, ticks, burst), EndingEaseTicks),
                rest, starts, Mathf.SmoothStep(0f, 1f, (ticks - endingFrame) / (float)FadeOutTicks), 0f, surface);
        }

        private static CapturedFrame StrikeFrame(
            CapturedMove strike, float time, float step, in ClipMoment rest, bool starts, float surface) =>
            new CapturedFrame(
                new ClipMoment(strike.Clip, time, step, StrikeEaseTicks), rest, starts, 1f,
                Mathf.Min(strike.Reach - surface, strike.MostStepBack), surface);

        /// <summary>Turns away, stays, then turns back by playing the turn the other way. Or one last blow, which lands on
        /// the frame of the burst.</summary>
        private float EndingTime(int frame, int ticks, int burst)
        {
            var length = _clips.Ending.length;
            if (_clips.EndsWithBlow)
                return frame <= burst
                    ? _clips.RestTime * Mathf.Max(0, frame) / burst
                    : Mathf.Lerp(_clips.RestTime, length, (frame - burst) / (float)(ticks - burst));

            if (frame <= TurnAwayTicks)
                return _clips.RestTime * Mathf.SmoothStep(0f, 1f, frame / (float)TurnAwayTicks);

            var back = ticks - TurnBackTicks;
            if (frame <= back)
                return Mathf.Lerp(_clips.RestTime, length, (frame - TurnAwayTicks) / (float)(back - TurnAwayTicks));

            return length * Mathf.SmoothStep(1f, 0f, (frame - back) / (float)TurnBackTicks);
        }
    }
}
