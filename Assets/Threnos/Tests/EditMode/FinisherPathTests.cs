using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Checks that a finisher moves the fighter around the target without a jump.</summary>
    public sealed class FinisherPathTests
    {
        private const string Fighter = "Assets/Threnos/Data/marrow-quill.json";
        private const float StartRadius = 0.98f;

        private FinisherData _finisher;

        [SetUp]
        public void ReadTheFinisher()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(Fighter).text;
            _finisher = FighterFile.Parse(json).Finisher;
        }

        [Test]
        public void Fighter_NeverJumps()
        {
            const float MostMetersPerTick = 0.65f;

            var most = Enumerable.Range(1, _finisher.Total)
                .Max(frame => Vector3.Distance(Spot(frame), Spot(frame - 1)));

            Assert.That(most, Is.LessThan(MostMetersPerTick));
        }

        [Test]
        public void Fighter_StandsStill_WhenAStrikeLands()
        {
            for (var strike = 0; strike < _finisher.Strikes; strike++)
            {
                var hit = _finisher.FirstStrike + strike * _finisher.StrikeGap;
                Assert.That(Vector3.Distance(Spot(hit), Spot(hit - 4)), Is.LessThan(0.001f), $"before strike {strike}");
                Assert.That(Vector3.Distance(Spot(hit), Spot(hit + 3)), Is.LessThan(0.001f), $"after strike {strike}");
            }
        }

        [Test]
        public void Fighter_EndsWhereItBegan() =>
            Assert.That(Vector3.Distance(Spot(_finisher.Total), Spot(0)), Is.LessThan(0.001f));

        [Test]
        public void EveryStrike_HasADash()
        {
            var starts = Enumerable.Range(1, _finisher.Total)
                .Select(frame => FinisherPath.DashStartingAt(_finisher, frame))
                .Where(dash => dash >= 0);

            Assert.That(starts, Is.EqualTo(Enumerable.Range(0, _finisher.Strikes)));
        }

        /// <summary>Strikes far apart are tolls. That fighter steps up to the target and never goes around it.</summary>
        [Test]
        public void SlowStrikes_AreStruckFromTheFront()
        {
            _finisher = FighterFile.Parse(
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/vesper-lune.json").text).Finisher;
            var frames = Enumerable.Range(1, _finisher.Total).ToArray();
            Assert.That(frames.Select(frame => FinisherPath.At(_finisher, frame, StartRadius).Angle), Is.All.Zero);
            Assert.That(frames.Select(frame => FinisherPath.DashStartingAt(_finisher, frame)), Is.All.EqualTo(-1));
            Assert.That(frames.Select(frame => FinisherPath.DashProgress(_finisher, frame)), Is.All.Zero);
            Assert.That(frames.Max(frame => Vector3.Distance(Spot(frame), Spot(frame - 1))), Is.LessThan(0.03f));
            Assert.That(Spot(_finisher.FirstStrike).z, Is.LessThan(StartRadius));
            Assert.That(Spot(_finisher.BurstFrame), Is.EqualTo(Spot(_finisher.FirstStrike)));
            Fighter_EndsWhereItBegan();
        }

        /// <summary>A chain needs room to swing.</summary>
        [Test]
        public void WhoStrikesFromAfar_StepsBackAndReturns()
        {
            const float StandOff = 1.55f;
            _finisher = FighterFile.Parse(
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/tamsin-rook.json").text).Finisher;
            float Radius(int frame) => FinisherPath.At(_finisher, frame, StartRadius, StandOff).Radius;
            Assert.That(Radius(0), Is.EqualTo(StartRadius));
            Assert.That(Radius(_finisher.FirstStrike), Is.EqualTo(StandOff).Within(0.001f));
            Assert.That(Radius(_finisher.BurstFrame), Is.EqualTo(StandOff).Within(0.001f));
            Assert.That(Radius(_finisher.Total), Is.EqualTo(StartRadius).Within(0.001f));
        }

        [Test]
        public void WhoHoldsOnAfterTheBurst_StepsBackLater()
        {
            const float StandOff = 0.86f;
            const int HoldsOn = 106;
            _finisher = FighterFile.Parse(
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/vesper-lune.json").text).Finisher;
            float Radius(int frame) => FinisherPath.At(_finisher, frame, StartRadius, StandOff, HoldsOn).Radius;
            Assert.That(Radius(_finisher.BurstFrame + HoldsOn), Is.EqualTo(StandOff).Within(0.001f));
            Assert.That(Radius(_finisher.Total), Is.EqualTo(StartRadius).Within(0.001f));
        }

        private Vector3 Spot(int frame)
        {
            var (angle, radius) = FinisherPath.At(_finisher, frame, StartRadius);
            return Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
        }
    }
}
