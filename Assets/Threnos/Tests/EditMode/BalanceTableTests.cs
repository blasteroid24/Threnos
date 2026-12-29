using System.IO;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Editor;

namespace Threnos.Tests
{
    /// <summary>The balance table can only judge the fighters if it is fair itself.</summary>
    public sealed class BalanceTableTests
    {
        [TestCase(50, 50, false, false)]
        [TestCase(56, 44, true, false)]
        [TestCase(44, 56, true, false)]
        [TestCase(70, 30, true, true)]
        [TestCase(30, 70, true, true)]
        [TestCase(500, 500, false, true)]
        [TestCase(550, 450, false, false)]
        [TestCase(600, 400, true, true)]
        public void APair_IsMarkedOutside45To55_AndKnowsWhetherThatIsChance(int first, int second, bool isMarked, bool isCertain)
        {
            var pair = Count(first, second, 0);
            Assert.That((pair.IsMarked, pair.IsCertain), Is.EqualTo((isMarked, isCertain)));
        }

        [Test]
        public void ADraw_IsHalfAWinForBoth()
        {
            var pair = Count(50, 30, 20);
            Assert.That((pair.Matches, pair.Draws, pair.Share), Is.EqualTo((100, 20, 60.0)));
        }

        [Test]
        public void TheMargin_IsTheUsual95Percent() => Assert.That(Count(1000, 1000, 0).Margin, Is.EqualTo(2.19).Within(0.01));

        [Test]
        public void AFighterAgainstThemselves_IsEven([Values("marrow-quill", "bako-thorne")] string file)
        {
            var pair = Play(file, file, 400);
            Assert.That(pair.Share, Is.EqualTo(50).Within(1.5 * pair.Margin));
        }

        [Test]
        public void TheSameMatches_EndTheSameWayEveryTime()
        {
            var once = Play("oriel-dace", "isolde-kray", 60);
            var again = Play("oriel-dace", "isolde-kray", 60);
            Assert.That(
                (again.FirstWins, again.SecondWins, again.Rounds, again.RoundsByTime),
                Is.EqualTo((once.FirstWins, once.SecondWins, once.Rounds, once.RoundsByTime)));
        }

        /// <summary>Somebody with a tenth of the health must lose from both places.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void AWeakFighter_IsSeenAsWeak(bool isFirst)
        {
            var mind = BalanceMenu.LoadMind("marrow-quill");
            var strong = BalanceMenu.LoadFighter("marrow-quill");
            var health = $"\"health\": {strong.Health}";
            var json = File.ReadAllText($"{BalanceMenu.Data}/marrow-quill.json");
            Assert.That(json, Does.Contain(health));
            var weak = Game.FighterFile.Parse(json.Replace(health, $"\"health\": {strong.Health / 10}"));
            var pair = BalanceTable.PlayPair(isFirst ? weak : strong, mind, isFirst ? strong : weak, mind, 40);
            Assert.That(isFirst ? pair.Share : 100 - pair.Share, Is.LessThan(10));
        }

        [Test]
        public void TheTable_HasEveryFighter_AndEveryPairOnce()
        {
            var files = BalanceMenu.FindFighters();
            var table = BalanceTable.Play(
                files.Select(BalanceMenu.LoadFighter).ToArray(), files.Select(BalanceMenu.LoadMind).ToArray(), 2);
            Assert.That(files, Is.EquivalentTo(SixFighters.Load().Select(fighter => fighter.Id)));
            Assert.That(table.Pairs.Count, Is.EqualTo(files.Length * (files.Length - 1) / 2));
            Assert.That(files.Average(table.MeanShare), Is.EqualTo(50).Within(0.001), "What one wins, another one loses.");
            var text = table.Write();
            foreach (var file in files) Assert.That(text, Does.Contain($"| {file} |"));
        }

        private static BalancePair Play(string first, string second, int matches) => BalanceTable.PlayPair(
            BalanceMenu.LoadFighter(first), BalanceMenu.LoadMind(first), BalanceMenu.LoadFighter(second), BalanceMenu.LoadMind(second), matches);

        private static BalancePair Count(int first, int second, int draws)
        {
            var pair = new BalancePair("one", "two");
            for (var i = 0; i < first; i++) pair.Count(MatchOutcome.FighterWins, 2, 0);
            for (var i = 0; i < second; i++) pair.Count(MatchOutcome.OpponentWins, 2, 0);
            for (var i = 0; i < draws; i++) pair.Count(MatchOutcome.Draw, 3, 3);
            return pair;
        }
    }
}
