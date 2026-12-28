using System;
using System.Linq;
using NUnit.Framework;
using Threnos.Game;

namespace Threnos.Tests
{
    public sealed class OpponentDrawTests
    {
        private const int Fighters = 6;
        private const int Matches = 6000;

        [Test]
        public void TheSameOne_NeverComesTwiceInARow_AndEverybodyComesAboutAsOften()
        {
            var draw = new OpponentDraw(Fighters, 1);
            var drawn = Enumerable.Range(0, Matches).Select(_ => draw.Next()).ToArray();
            Assert.That(Enumerable.Range(1, Matches - 1).Count(i => drawn[i] == drawn[i - 1]), Is.Zero);
            for (var fighter = 0; fighter < Fighters; fighter++)
                Assert.That(drawn.Count(one => one == fighter), Is.EqualTo(Matches / Fighters).Within(120), $"Fighter {fighter}");
        }

        [Test]
        public void TheFirstOne_CanBeAnybody() => Assert.That(
            Enumerable.Range(0, 200).Select(seed => new OpponentDraw(Fighters, seed).Next()).Distinct(),
            Is.EquivalentTo(Enumerable.Range(0, Fighters)));

        [Test]
        public void WithNobodyElse_ThereIsNoDraw() => Assert.Throws<ArgumentOutOfRangeException>(() => new OpponentDraw(1, 1));
    }
}
