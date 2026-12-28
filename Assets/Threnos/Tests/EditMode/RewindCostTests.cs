using System;
using System.Diagnostics;
using NUnit.Framework;
using Threnos.Combat;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Threnos.Tests
{
    /// <summary>Going back happens in the middle of a rendered frame, so it must not allocate memory. The time it takes here is only written
    /// down: the Editor's numbers do not count, a phone's do.</summary>
    public sealed class RewindCostTests
    {
        private const int RewindTicks = 8;
        private const int WarmUpTicks = 2000;
        private const int MeasuredTicks = 5000;

        private readonly SavedMoment[] _saved = new SavedMoment[RewindTicks];
        private readonly FighterInput[] _first = new FighterInput[WarmUpTicks + MeasuredTicks];
        private readonly FighterInput[] _second = new FighterInput[WarmUpTicks + MeasuredTicks];
        private readonly long[] _times = new long[WarmUpTicks + MeasuredTicks];
        private Match _match;

        [TestCase(false, TestName = "GoingBackEightTicks_AllocatesNothing_BetweenTwoPeople")]
        [TestCase(true, TestName = "GoingBackEightTicks_AllocatesNothing_AgainstEcho")]
        public void GoingBackEightTicks_AllocatesNothing(bool againstEcho)
        {
            var bako = SixFighters.Load("bako-thorne");
            var oriel = SixFighters.Load("oriel-dace");
            _match = againstEcho
                ? new Match(bako, oriel, new OpponentMind(SixFighters.LoadMind(oriel.Id), seed: 1))
                : new Match(bako, oriel);
            var (first, second) = (new RandomPresses(bako, 1), new RandomPresses(oriel, 2));
            for (var i = 0; i < _first.Length; i++) (_first[i], _second[i]) = (first.Next(), second.Next());
            for (var i = 0; i < _saved.Length; i++) _saved[i] = new SavedMoment();

            Play(0, WarmUpTicks);
            Assert.That(() => new object[1], Is.AllocatingGCMemory(), "This check notices nothing.");
            Assert.That(() => Play(WarmUpTicks, _first.Length), Is.Not.AllocatingGCMemory());

            Array.Sort(_times, WarmUpTicks, MeasuredTicks);
            TestContext.WriteLine(
                $"Going back {RewindTicks} ticks and playing them again: usually {Microseconds(_times[WarmUpTicks + MeasuredTicks / 2]):F1} us, " +
                $"99 of 100 within {Microseconds(_times[WarmUpTicks + MeasuredTicks * 99 / 100]):F1} us, " +
                $"at most {Microseconds(_times[_times.Length - 1]):F1} us");
        }

        private void Play(int from, int to)
        {
            for (var tick = from; tick < to; tick++)
            {
                SaveAndTick(tick);
                if (tick < RewindTicks) continue;

                var start = Stopwatch.GetTimestamp();
                _match.Restore(_saved[(tick + 1) % RewindTicks]);
                for (var again = tick + 1 - RewindTicks; again <= tick; again++) SaveAndTick(again);
                _times[tick] = Stopwatch.GetTimestamp() - start;
            }
        }

        private void SaveAndTick(int tick)
        {
            _match.Save(_saved[tick % RewindTicks]);
            if (_match.Mind == null) _match.Tick(_first[tick], _second[tick]);
            else _match.Tick(_first[tick]);
        }

        private static double Microseconds(long time) => time * 1e6 / Stopwatch.Frequency;
    }
}
