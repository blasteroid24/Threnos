using NUnit.Framework;
using Threnos.Game;
using UnityEngine;
using static Threnos.Game.ImpactShock;

namespace Threnos.Tests
{
    /// <summary>A blow runs through a body from where it lands, and the body springs back. The body here looks along z.</summary>
    public sealed class ImpactShockTests
    {
        private const float Visible = 0.5f * Mathf.Deg2Rad;

        /// <summary>From behind the opponent's fist, so it drives the body back.</summary>
        private static readonly Vector3 Back = Vector3.back;
        private static readonly Vector3 Face = new Vector3(0f, 1.66f, 0.12f);
        private static readonly Vector3 Belly = new Vector3(0f, 1.12f, 0.14f);

        private static readonly Vector3[] Joints =
        {
            new Vector3(0f, 1.05f, 0f), new Vector3(0f, 1.25f, 0f), new Vector3(0f, 1.45f, 0f), new Vector3(0f, 1.55f, 0f),
            new Vector3(-0.18f, 1.42f, 0f), new Vector3(-0.25f, 1.18f, 0.1f),
            new Vector3(0.18f, 1.42f, 0f), new Vector3(0.25f, 1.18f, 0.1f),
        };

        private ImpactShock _shock;

        [SetUp]
        public void SetUp() => _shock = new ImpactShock();

        [Test]
        public void ItShowsOnTheTickAfterTheBlow_AndNotBefore()
        {
            _shock.Strike(Face, Back, 1f, Joints);
            Assert.That(Degrees(Part.Head), Is.Zero);
            _shock.Tick(1f, false);
            Assert.That(Degrees(Part.Head), Is.GreaterThan(1f));
        }

        [Test]
        public void ABlowToTheFace_ThrowsTheHeadBack_AndReachesTheTrunkLater()
        {
            _shock.Strike(Face, Back, 1f, Joints);
            var (head, spine) = (0, 0);
            for (var tick = 1; tick <= 12; tick++)
            {
                _shock.Tick(1f, false);
                if (head == 0 && _shock.TurnOf(Part.Head).magnitude > Visible) head = tick;
                if (spine == 0 && _shock.TurnOf(Part.Spine).magnitude > Visible) spine = tick;
                // Turning back around x goes below zero for somebody who looks along z.
                if (tick == 2) Assert.That(_shock.TurnOf(Part.Head).x, Is.LessThan(0f));
            }

            Assert.That(head, Is.EqualTo(1));
            Assert.That(spine, Is.GreaterThan(head + 1));
        }

        [Test]
        public void ABlowToTheBelly_FoldsTheChestOverIt()
        {
            _shock.Strike(Belly, Back, 1f, Joints);
            for (var tick = 0; tick < 3; tick++) _shock.Tick(1f, false);
            Assert.That(_shock.TurnOf(Part.Chest).x, Is.GreaterThan(Visible));
        }

        [TestCase(0.1f)]
        [TestCase(-0.1f)]
        public void ABlowToTheSideOfTheFace_TurnsTheHeadAway(float side)
        {
            _shock.Strike(Face + Vector3.right * side, Back, 1f, Joints);
            for (var tick = 0; tick < 2; tick++) _shock.Tick(1f, false);
            Assert.That(_shock.TurnOf(Part.Head).y * side, Is.GreaterThan(0f));
        }

        [Test]
        public void AHarderBlow_MovesTheBodyMore()
        {
            Assert.That(Most(1f, false), Is.GreaterThan(Most(0.35f, false) * 1.8f));
        }

        [Test]
        public void TheGreatestHits_GoOnShaking()
        {
            Assert.That(ShakesAfter(14, true), Is.GreaterThan(ShakesAfter(14, false) * 2f));
        }

        [Test]
        public void ItAlwaysComesToRest_AndNeverTurnsAJointTooFar()
        {
            for (var blow = 0; blow < 6; blow++)
            {
                _shock.Strike(Face, Back, 2f, Joints);
                for (var tick = 0; tick < 4; tick++)
                {
                    _shock.Tick(1f, false);
                    for (var i = 0; i < Parts; i++) Assert.That(Degrees((Part)i), Is.LessThanOrEqualTo(16.01f));
                    Assert.That(_shock.Shift.magnitude, Is.LessThanOrEqualTo(0.0451f));
                }
            }

            for (var tick = 0; tick < 90; tick++) _shock.Tick(1f, false);
            Assert.That(_shock.IsOn, Is.False);
            for (var i = 0; i < Parts; i++) Assert.That(_shock.TurnOf((Part)i), Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void TheFreezeSaysHowHardItWas()
        {
            Assert.That(FighterView.ForceOf(3, false), Is.EqualTo(0.35f).Within(1e-4f));
            Assert.That(FighterView.ForceOf(11, false), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(FighterView.ForceOf(24, false), Is.EqualTo(1.3f).Within(1e-4f));
            Assert.That(FighterView.ForceOf(11, true), Is.LessThan(FighterView.ForceOf(11, false)));
        }

        /// <summary>Lying on the back, with the head at -z. The head may not swing through the floor when it falls back.</summary>
        [Test]
        public void TheFloor_MakesTheHeadJump_AndItSettlesWithoutSinkingIn()
        {
            var lying = new Vector3[Parts];
            for (var i = 0; i < Parts; i++) lying[i] = new Vector3(Joints[i].x, 0.12f, 1f - Joints[i].y);
            var skull = lying[(int)Part.Head] + Vector3.back * 0.12f;
            _shock.Strike(new Vector3(skull.x, 0f, skull.z), Vector3.up, 0.5f, lying);
            var (highest, lowest) = (0f, 0f);
            for (var tick = 0; tick < 60; tick++)
            {
                _shock.Tick(1f, false);
                var lift = (Turning.By(_shock.TurnOf(Part.Head)) * (Vector3.back * 0.12f)).y;
                highest = Mathf.Max(highest, lift);
                lowest = Mathf.Min(lowest, lift);
            }

            Assert.That(highest, Is.GreaterThan(0.004f));
            Assert.That(lowest, Is.GreaterThan(-0.01f));
            Assert.That(_shock.IsOn, Is.False);
        }

        private float Degrees(Part part) => _shock.TurnOf(part).magnitude * Mathf.Rad2Deg;

        private float Most(float force, bool rings)
        {
            _shock.Forget();
            _shock.Strike(Face, Back, force, Joints);
            var most = 0f;
            for (var tick = 0; tick < 20; tick++)
            {
                _shock.Tick(1f, rings);
                most = Mathf.Max(most, Degrees(Part.Head));
            }

            return most;
        }

        private float ShakesAfter(int ticks, bool rings)
        {
            _shock.Forget();
            _shock.Strike(Face, Back, 1f, Joints);
            for (var tick = 0; tick < ticks; tick++) _shock.Tick(1f, rings);
            var most = 0f;
            for (var tick = 0; tick < 8; tick++)
            {
                _shock.Tick(1f, rings);
                most = Mathf.Max(most, Degrees(Part.Head));
            }

            return most;
        }
    }
}
