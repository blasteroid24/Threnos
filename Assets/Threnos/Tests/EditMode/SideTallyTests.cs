using NUnit.Framework;
using Threnos.Combat;

namespace Threnos.Tests
{
    /// <summary>The numbers on the page with the result.</summary>
    public sealed class SideTallyTests
    {
        private Match _match;

        [SetUp]
        public void SetUp()
        {
            _match = new Match(SixFighters.Load("marrow-quill"), SixFighters.Load("vesper-lune"));
            while (_match.Phase != MatchPhase.Fighting) _match.Tick(default, default);
        }

        [Test]
        public void ACombo_CountsItsHits_AndAGuardedHitCountsForWhoeverGuards()
        {
            WalkIn();
            Jab(guarded: false);
            Assert.That(Numbers(_match.FighterTally), Is.EqualTo((1, _match.Fight.Opponent.TotalDamage, 0)));
            Assert.That(Numbers(_match.OpponentTally), Is.EqualTo((0, 0, 0)));
            for (var i = 0; i < 60; i++) _match.Tick(default, default);

            WalkIn();
            Jab(guarded: true);
            Assert.That(_match.FighterTally.LongestCombo, Is.EqualTo(1), "A guarded hit is not part of a combo.");
            Assert.That(_match.FighterTally.Damage, Is.EqualTo(_match.Fight.Opponent.TotalDamage));
            Assert.That(_match.OpponentTally.HitsGuarded, Is.EqualTo(1));
        }

        /// <summary>Whatever hurts: strikes, marks, rocks, bombs and finishers. Both sides, over all rounds.</summary>
        [TestCase("marrow-quill", "oriel-dace")]
        [TestCase("bako-thorne", "isolde-kray")]
        [TestCase("vesper-lune", "tamsin-rook")]
        public void Damage_IsWhatTheOtherSideHasLost_OverAllRounds(string fighterFile, string opponentFile)
        {
            var (fighter, opponent) = (SixFighters.Load(fighterFile), SixFighters.Load(opponentFile));
            _match = new Match(fighter, opponent);
            var seenFromThere = new Match(opponent, fighter, isSecond: true);
            var (one, two) = (new RandomPresses(fighter, seed: 5), new RandomPresses(opponent, seed: 6));
            var (dealt, taken, longest) = (0, 0, 0);
            var (dealtNow, takenNow) = (0, 0);
            for (var tick = 0; tick < 20000 && _match.Phase != MatchPhase.MatchOver; tick++)
            {
                var (a, b) = (one.Next(), two.Next());
                _match.Tick(a, b);
                seenFromThere.Tick(b, a);
                if (_match.RoundBegins) (dealt, taken) = (dealt + dealtNow, taken + takenNow);
                (dealtNow, takenNow) = (_match.Fight.Opponent.TotalDamage, _match.Fight.Fighter.TotalDamage);
                longest = System.Math.Max(longest, _match.Fight.Opponent.ComboHits);
            }

            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.MatchOver));
            Assert.That(dealt + dealtNow, Is.Positive);
            Assert.That((_match.FighterTally.Damage, _match.OpponentTally.Damage), Is.EqualTo((dealt + dealtNow, taken + takenNow)));
            Assert.That(_match.FighterTally.LongestCombo, Is.EqualTo(longest));
            Assert.That(Numbers(seenFromThere.OpponentTally), Is.EqualTo(Numbers(_match.FighterTally)), "Both devices show the same.");
            Assert.That(Numbers(seenFromThere.FighterTally), Is.EqualTo(Numbers(_match.OpponentTally)));

            _match.Restart();
            Assert.That(Numbers(_match.FighterTally), Is.EqualTo((0, 0, 0)));
        }

        private static (int, int, int) Numbers(SideTally tally) => (tally.LongestCombo, tally.Damage, tally.HitsGuarded);

        private void WalkIn()
        {
            var forward = new FighterInput(FighterButtons.Forward, FighterButtons.None);
            while (_match.Fight.Distance > 800) _match.Tick(forward, default);
        }

        private void Jab(bool guarded)
        {
            var guard = new FighterInput(guarded ? FighterButtons.Back : FighterButtons.None, FighterButtons.None);
            _match.Tick(new FighterInput(FighterButtons.Light, FighterButtons.Light), guard);
            for (var i = 0; i < 20; i++) _match.Tick(default, guard);
        }
    }
}
