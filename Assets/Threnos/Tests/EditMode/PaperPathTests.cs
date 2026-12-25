using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>When Oriel's paper opens, shuts and moves, measured against the frames of combat.</summary>
    public sealed class PaperPathTests
    {
        private const float Near = 0.001f;

        private FighterData _oriel;
        private FinisherData _finisher;

        [SetUp]
        public void Load()
        {
            _oriel = FighterFile.Parse(
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/oriel-dace.json").text);
            _finisher = _oriel.Finisher;
        }

        [Test]
        public void ABomb_SwellsThreeTimes_AndThenHasAMomentLeft()
        {
            var fight = Fight.Duel(_oriel, _oriel);
            while (fight.Distance > 1500) fight.Tick(new FighterInput(FighterButtons.Forward, FighterButtons.None));
            for (var i = 0; i < 30; i++) fight.Tick(default);
            fight.Tick(new FighterInput(FighterButtons.Palm, FighterButtons.Palm));
            var bomb = fight.Fighter.Bomb;
            for (var i = 0; bomb.State != BombState.Stuck; i++)
            {
                Assert.That(i, Is.LessThan(60));
                Assert.That(PaperPath.SwellsOf(bomb, _oriel.Bomb), Is.Zero);
                fight.Tick(default);
            }

            var at = new int[PaperPath.Swells];
            for (var tick = 1; bomb.IsOut; tick++)
            {
                fight.Tick(default);
                var swells = PaperPath.SwellsOf(bomb, _oriel.Bomb);
                if (swells > 0 && at[swells - 1] == 0) at[swells - 1] = tick;
            }

            Assert.That(at, Is.EqualTo(new[] { 14, 27, 40 }));
            Assert.That(PaperPath.SwellsOf(bomb, _oriel.Bomb), Is.Zero);
        }

        [Test]
        public void InTheFinisher_SheIsGoneWhileTheCopiesStrike_AndWholeBeforeSheLeaps()
        {
            Assert.That(PaperPath.OpenInFinisher(_finisher, 1f), Is.EqualTo(1f).Within(Near));
            for (var i = 0; i < _finisher.Strikes; i++)
                Assert.That(PaperPath.IsGone(_finisher, _finisher.FirstStrike + i * _finisher.StrikeGap), Is.True, $"copy {i}");
            var leaps = _finisher.BurstFrame - PaperPath.LeapsAt;
            Assert.That(PaperPath.IsGone(_finisher, leaps), Is.False);
            Assert.That(PaperPath.OpenInFinisher(_finisher, leaps), Is.EqualTo(1f).Within(Near));
            Assert.That(PaperPath.OpenInFinisher(_finisher, _finisher.Total), Is.EqualTo(1f).Within(Near));
        }

        [Test]
        public void EveryCopy_IsOpenAndInItsPlace_BeforeItStrikes([NUnit.Framework.Range(0, 4)] int copy)
        {
            var hit = _finisher.FirstStrike + copy * _finisher.StrikeGap;
            Assert.That(PaperPath.CopyOpens(copy, PaperPath.ShutsFrame), Is.Zero, "Not before she begins to fold.");
            Assert.That(PaperPath.CopyArrives(copy, hit), Is.EqualTo(1f).Within(Near));
            Assert.That(PaperPath.CopyOpens(copy, hit), Is.EqualTo(1f).Within(Near));
        }

        [Test]
        public void ThePacket_ClosesAfterTheLastCopy_AndHidesNobodyBeforeItIsNearlyShut()
        {
            Assert.That(_finisher.BurstFrame - PaperPath.ClosesFrom, Is.GreaterThan(_finisher.LastStrike + PaperPath.CopyStays));
            Assert.That(PaperPath.HoldsTarget(_finisher, _finisher.BurstFrame - PaperPath.ClosesFrom), Is.False);
            Assert.That(PaperPath.HoldsTarget(_finisher, _finisher.BurstFrame - 1), Is.True);
            Assert.That(PaperPath.HoldsTarget(_finisher, _finisher.BurstFrame), Is.False, "They are seen again on the tick of the burst.");
            for (var i = 0; i < PaperPath.CrackCount; i++)
                Assert.That(PaperPath.CrackFrame(_finisher, i), Is.InRange(_finisher.BurstFrame - PaperPath.ClosedBy, _finisher.BurstFrame - 1));
        }

        [Test]
        public void TheCopies_ComeFromBothSides()
        {
            var sides = Enumerable.Range(0, _finisher.Strikes).Select(PaperPath.SideOf).ToArray();
            Assert.That(sides, Is.Unique);
            for (var i = 1; i < sides.Length; i++)
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(sides[i - 1], sides[i])), Is.GreaterThan(90f), $"copy {i}");
        }
    }
}
