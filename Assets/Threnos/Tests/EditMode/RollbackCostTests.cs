using System;
using System.Diagnostics;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Online;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Threnos.Tests
{
    /// <summary>Everything online play does on a tick, besides sending: it must not allocate memory. The time is only written down.</summary>
    public sealed class RollbackCostTests
    {
        private const int WarmUpTicks = 3000;
        private const int MeasuredTicks = 5000;
        private const int Delay = 8;

        private readonly FighterInput[] _firstPresses = new FighterInput[WarmUpTicks + MeasuredTicks];
        private readonly FighterInput[] _secondPresses = new FighterInput[WarmUpTicks + MeasuredTicks];
        private readonly long[] _times = new long[WarmUpTicks + MeasuredTicks];
        private readonly PressPacket[] _toFirst = new PressPacket[Delay];
        private readonly PressPacket[] _toSecond = new PressPacket[Delay];
        private RollbackSide _first;
        private RollbackSide _second;
        private int _corrected;

        [Test]
        public void ATickOnline_AllocatesNothing_AlsoWhenItGoesBack()
        {
            var bako = SixFighters.Load("bako-thorne");
            var oriel = SixFighters.Load("oriel-dace");
            _first = new RollbackSide(bako, oriel, playsFighter: true, inputDelay: 0);
            _second = new RollbackSide(bako, oriel, playsFighter: false, inputDelay: 0);
            var (one, two) = (new RandomPresses(bako, 1), new RandomPresses(oriel, 2));
            for (var i = 0; i < _firstPresses.Length; i++) (_firstPresses[i], _secondPresses[i]) = (one.Next(), two.Next());
            for (var i = 0; i < Delay; i++) (_toFirst[i], _toSecond[i]) = (new PressPacket(), new PressPacket());

            Play(0, WarmUpTicks);
            _corrected = 0;
            Assert.That(() => new object[1], Is.AllocatingGCMemory(), "This check notices nothing.");
            Assert.That(() => Play(WarmUpTicks, _firstPresses.Length), Is.Not.AllocatingGCMemory());

            Assert.That(_corrected, Is.GreaterThan(MeasuredTicks / 20), "It hardly ever went back.");
            Assert.That(_first.Agreement.LastEqualTick, Is.GreaterThan(WarmUpTicks), "They did not stay together.");
            Array.Sort(_times, WarmUpTicks, MeasuredTicks);
            TestContext.WriteLine(
                $"One tick of one side online: usually {Microseconds(_times[WarmUpTicks + MeasuredTicks / 2]):F1} us, " +
                $"99 of 100 within {Microseconds(_times[WarmUpTicks + MeasuredTicks * 99 / 100]):F1} us, " +
                $"at most {Microseconds(_times[_times.Length - 1]):F1} us. It went back {_corrected} times.");
        }

        private void Play(int from, int to)
        {
            for (var now = from; now < to; now++)
            {
                // What was written into the same place a whole round ago arrives now.
                var place = now % Delay;
                var start = Stopwatch.GetTimestamp();
                if (now >= Delay) _first.Receive(_toFirst[place]);
                _first.Advance(_firstPresses[now]);
                _times[now] = Stopwatch.GetTimestamp() - start;
                if (_first.TicksPlayedAgain > 0) _corrected++;

                if (now >= Delay) _second.Receive(_toSecond[place]);
                _second.Advance(_secondPresses[now]);
                _first.Write(_toSecond[place]);
                _second.Write(_toFirst[place]);
            }
        }

        private static double Microseconds(long time) => time * 1e6 / Stopwatch.Frequency;
    }
}
