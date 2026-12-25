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
        public void AStrikeOfPaper_ShowsItsHit_ExactlyOnTheHit([Values(6, 9, 10, 13, 14, 15)] int hitFrame)
        {
            Assert.That(PaperPath.StrikeStep(hitFrame, hitFrame), Is.EqualTo(hitFrame));
            var steps = Enumerable.Range(1, hitFrame + 10).Select(frame => PaperPath.StrikeStep(frame, hitFrame)).ToArray();
            Assert.That(steps, Is.Ordered);
            Assert.That(steps, Is.All.GreaterThanOrEqualTo(0));
            Assert.That(steps.Zip(steps.Skip(1), (one, next) => next - one), Is.All.LessThanOrEqualTo(PaperPath.StrikingStep));
        }

        [Test]
        public void ASwap_IsShutToALine_JustWhenItHappens()
        {
            var frames = _oriel.FindMove("swap").Frames;
            var at = frames.FirstActiveFrame;
            Assert.That(PaperPath.OpenInSwap(0f, at), Is.EqualTo(1f).Within(Near));
            Assert.That(PaperPath.OpenInSwap(at - 1, at), Is.LessThan(0.2f), "The last tick before it.");
            Assert.That(PaperPath.OpenInSwap(at, at), Is.LessThan(0.2f), "The first tick in the other place.");
            Assert.That(PaperPath.OpenInSwap(frames.Total, at), Is.EqualTo(1f).Within(Near));
        }

        [Test]
        public void InTheFinisher_SheIsGoneWhileTheCopiesStrike_AndWholeOnTheLastHit()
        {
            Assert.That(PaperPath.OpenInFinisher(_finisher, 1f), Is.EqualTo(1f).Within(Near));
            for (var i = 0; i < _finisher.Strikes; i++)
                Assert.That(PaperPath.IsGone(_finisher, _finisher.FirstStrike + i * _finisher.StrikeGap), Is.True, $"copy {i}");
            Assert.That(PaperPath.IsGone(_finisher, _finisher.CrossFrame), Is.True, "Nobody may see her change sides.");
            Assert.That(PaperPath.IsGone(_finisher, _finisher.BurstFrame), Is.False);
            Assert.That(PaperPath.OpenInFinisher(_finisher, _finisher.BurstFrame), Is.EqualTo(1f).Within(Near));
        }

        [Test]
        public void TwoFigures_AreEnoughForAllCopies()
        {
            var first = _finisher.FirstStrike;
            var gap = _finisher.StrikeGap;
            Assert.That(first - PaperPath.CopyLead, Is.GreaterThan(0));
            Assert.That(
                first + PaperPath.CopyStays + PaperPath.CrumpleTicks, Is.LessThanOrEqualTo(first + 2 * gap - PaperPath.CopyLead),
                "A figure must be a ball before it is needed again.");
            Assert.That(
                _finisher.LastStrike + PaperPath.CopyStays, Is.LessThan(_finisher.BurstFrame - PaperPath.LiftBeforeBurst + 10));
        }

        [Test]
        public void TheCopies_ComeFromBothSides()
        {
            var sides = Enumerable.Range(0, _finisher.Strikes).Select(PaperPath.SideOf).ToArray();
            Assert.That(sides, Is.Unique);
            for (var i = 1; i < sides.Length; i++)
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(sides[i - 1], sides[i])), Is.GreaterThan(90f), $"copy {i}");
        }

        [Test]
        public void ABall_FallsToTheFloor_AndStaysThere()
        {
            var push = new Vector3(0.02f, 0f, 0f);
            Assert.That(PaperPath.Falling(Vector3.up, push, 0f), Is.EqualTo(Vector3.up));
            var rest = PaperPath.Falling(Vector3.up, push, 60f);
            Assert.That(rest.y, Is.InRange(0.05f, 0.25f));
            Assert.That(rest.x, Is.InRange(0.05f, 0.25f));
            Assert.That(PaperPath.Falling(Vector3.up, push, 90f).y, Is.EqualTo(rest.y));
        }

        [Test]
        public void TheBalls_StartWhereTheyLie_AndEndInTheLastFigure([NUnit.Framework.Range(0, 4)] int sheet)
        {
            var from = new Vector3(0.8f, 0.15f, 0.4f);
            var to = new Vector3(-1f, 0f, 0f);
            Assert.That(
                Vector3.Distance(PaperPath.Gathering(from, to, sheet, 5, PaperPath.LiftBeforeBurst), from), Is.LessThan(Near));
            var end = PaperPath.Gathering(from, to, sheet, 5, PaperPath.GatherBeforeBurst);
            Assert.That(new Vector2(end.x - to.x, end.z - to.z).magnitude, Is.LessThan(Near));
            Assert.That(end.y, Is.InRange(0.8f, 1.2f), "At the height of a body.");
        }
    }
}
