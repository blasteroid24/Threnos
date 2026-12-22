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

        private Vector3 Spot(int frame)
        {
            var (angle, radius) = FinisherPath.At(_finisher, frame, StartRadius);
            return Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
        }
    }
}
