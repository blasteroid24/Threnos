using NUnit.Framework;
using Threnos.Game;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>A limb keeps its place and its speed when another clip starts.</summary>
    public sealed class CarryoverTests
    {
        private const float DegreesPerTick = 6f;
        private const int Ticks = 15;

        private GameObject _hips;
        private Transform _arm;
        private Carryover _carryover;

        [SetUp]
        public void SetUp()
        {
            _hips = new GameObject("Hips");
            _arm = new GameObject("Arm").transform;
            _arm.SetParent(_hips.transform);
            _carryover = new Carryover(_hips.transform, new[] { _hips.transform, _arm });
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_hips);

        [Test]
        public void ALimbThatSwings_GoesOnSwinging_AndThenComesBackToTheNewClip()
        {
            Swing();
            var before = Degrees;
            var first = ShowStill(1);
            Assert.That(first - before, Is.InRange(DegreesPerTick * 0.5f, DegreesPerTick), "It stops dead.");

            var last = first;
            for (var tick = 2; tick <= Ticks; tick++)
            {
                var now = ShowStill(tick);
                Assert.That(Mathf.Abs(now - last), Is.LessThan(DegreesPerTick * 1.5f), $"It jumps on tick {tick}.");
                last = now;
            }

            Assert.That(last, Is.Zero.Within(0.01f));
        }

        [Test]
        public void ALimbThatRests_LeavesSlowly()
        {
            for (var i = 0; i < 3; i++)
            {
                _arm.localRotation = Turned(30f);
                _carryover.Remember(Vector3.zero);
            }

            Change();
            Assert.That(ShowStill(1), Is.EqualTo(30f).Within(1f));
        }

        [Test]
        public void ASpeedTheNewClipHasItself_IsNotAddedTwice()
        {
            Swing();
            _carryover.Take(Vector3.zero);
            _arm.localRotation = Turned(-DegreesPerTick);
            _carryover.Measure();
            _arm.localRotation = Turned(0f);
            _carryover.MeasureSpeed();
            _carryover.Add(0f, 1, Ticks);
            Assert.That(Degrees, Is.Zero.Within(0.01f));
        }

        [Test]
        public void AfterAJumpToAnotherPlace_NothingIsKnownOfTheSpeed()
        {
            Swing();
            _carryover.Forget();
            _arm.localRotation = Turned(30f);
            _carryover.Remember(Vector3.zero);
            Change();
            Assert.That(ShowStill(1), Is.EqualTo(30f).Within(1f));
        }

        private float Degrees => Mathf.DeltaAngle(0f, _arm.localEulerAngles.y);

        private void Swing()
        {
            for (var tick = 0; tick < 5; tick++)
            {
                _arm.localRotation = Turned(tick * DegreesPerTick);
                _carryover.Remember(Vector3.zero);
            }
        }

        /// <summary>The new clip holds the arm still at 0 degrees.</summary>
        private void Change()
        {
            _carryover.Take(Vector3.zero);
            _arm.localRotation = Turned(0f);
            _carryover.Measure();
            _carryover.MeasureSpeed();
        }

        private float ShowStill(int tick)
        {
            if (tick == 1) Change();
            _arm.localRotation = Turned(0f);
            _carryover.Add(Mathf.SmoothStep(0f, 1f, 1f - tick / (float)Ticks), tick, Ticks);
            return Degrees;
        }

        private static Quaternion Turned(float degrees) => Quaternion.AngleAxis(degrees, Vector3.up);
    }
}
