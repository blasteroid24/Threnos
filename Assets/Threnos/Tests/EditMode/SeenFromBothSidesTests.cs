using NUnit.Framework;
using Threnos.Combat;

namespace Threnos.Tests
{
    /// <summary>Online, each player is the fighter on their own device. Both devices must still have one and the same match.</summary>
    public sealed class SeenFromBothSidesTests
    {
        private const int LongestMatch = 40000;

        [Test]
        public void TheSameMatch_SeenFromTheOtherSide_StaysTheSame_ForEveryPair()
        {
            var fighters = SixFighters.Load();
            var mind = SixFighters.LoadMind();
            var (here, there) = (new SavedMoment(), new SavedMoment());
            for (var pair = 0; pair < fighters.Length * fighters.Length; pair++)
            {
                var (one, two) = (fighters[pair % fighters.Length], fighters[pair / fighters.Length]);
                var first = new Match(one, two);
                var second = new Match(two, one, isSecond: true);
                var hands = pair % 2 == 0;
                IHands oneHands = hands ? new EchoHands(mind, pair, playsFighter: true) : new RandomHands(one, pair);
                IHands twoHands = hands ? new EchoHands(mind, pair + 100, playsFighter: false) : new RandomHands(two, pair + 100);
                var tick = 0;
                for (; first.Phase != MatchPhase.MatchOver && tick < LongestMatch; tick++)
                {
                    var (a, b) = (oneHands.Press(first), twoHands.Press(first));
                    first.Tick(a, b);
                    second.Tick(b, a);
                    first.Save(here);
                    second.Save(there);
                    if (here.ComputeChecksum() == there.ComputeChecksum()) continue;

                    Assert.Fail($"{one.Name} against {two.Name}, tick {tick}: {here.FirstDifference(there)}");
                }

                Assert.That(first.Phase, Is.EqualTo(MatchPhase.MatchOver), "It never ended.");
                Assert.That(second.Fight.Fighter.Data, Is.SameAs(two));
                Assert.That(second.FighterRounds, Is.EqualTo(first.OpponentRounds));
                Assert.That(second.OpponentRounds, Is.EqualTo(first.FighterRounds));
                Assert.That(second.Outcome, Is.EqualTo(Mirrored(first.Outcome)));
                Assert.That(second.RoundOutcome, Is.EqualTo(Mirrored(first.RoundOutcome)));
            }
        }

        private static MatchOutcome Mirrored(MatchOutcome outcome) => outcome switch
        {
            MatchOutcome.FighterWins => MatchOutcome.OpponentWins,
            MatchOutcome.OpponentWins => MatchOutcome.FighterWins,
            _ => outcome,
        };
    }
}
