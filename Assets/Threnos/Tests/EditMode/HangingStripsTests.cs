using System.Collections.Generic;
using NUnit.Framework;
using Threnos.Game;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>One strip hanging in front of a leg, ticked by hand.</summary>
    public sealed class HangingStripsTests
    {
        private const float LinkLength = 0.3f;
        private const float LegRadius = 0.1f;

        private static readonly Vector3 Hip = Vector3.up;
        private static readonly Vector3[] Rest =
        {
            new(0f, 1f, 0.15f), new(0f, 1f - LinkLength, 0.15f), new(0f, 1f - 2f * LinkLength, 0.15f),
        };

        private readonly Vector3[] _outward = { Vector3.forward };
        private HangingStrips _strips;

        [SetUp]
        public void Hang() => _strips = new HangingStrips(Rest, new HangingStrips.Tuning
        {
            Drag = 0.95f, HoldShape = 0f, StayStraight = 0.05f,
        });

        [Test]
        public void WithNothingInTheWay_ItStaysAsItHangs()
        {
            Tick(120, Vector3.down, false);

            for (var i = 0; i < Rest.Length; i++)
                Assert.That(Vector3.Distance(_strips.PointOf(0, i), Rest[i]), Is.LessThan(0.001f));
        }

        [Test]
        public void AFastKick_LiftsItInOneTick_AndTheLegNeverComesThrough()
        {
            foreach (var kick in new[] { 0f, 40f, 80f, 100f, 100f, 60f, 20f, 0f })
            {
                var leg = Quaternion.AngleAxis(-kick, Vector3.right) * Vector3.down;
                _outward[0] = Quaternion.AngleAxis(-kick, Vector3.right) * Vector3.forward;
                Tick(1, leg);

                var body = LegAlong(leg);
                for (var i = 1; i < Rest.Length; i++)
                {
                    var away = _strips.PointOf(0, i) - body.Nearest(_strips.PointOf(0, i));
                    Assert.That(away.magnitude, Is.GreaterThan(LegRadius - 0.02f), $"point {i} at {kick} degrees");
                    Assert.That(Vector3.Dot(away, _outward[0]), Is.GreaterThan(0f), $"point {i} at {kick} degrees");
                }
            }
        }

        [Test]
        public void LinksKeepTheirLength_WhenALegPushesThem()
        {
            Tick(20, new Vector3(0f, -1f, 1f).normalized);

            for (var i = 1; i < Rest.Length; i++)
                Assert.That(Vector3.Distance(_strips.PointOf(0, i), _strips.PointOf(0, i - 1)),
                    Is.EqualTo(LinkLength).Within(0.0001f));
        }

        /// <summary>A push that became speed once kept the lantern circling forever.</summary>
        [Test]
        public void LeaningOnALeg_ItComesToRest()
        {
            var leg = new Vector3(0f, -1f, 1f).normalized;
            Tick(300, leg);
            var before = _strips.PointOf(0, 2);
            var most = 0f;
            for (var i = 0; i < 60; i++)
            {
                Tick(1, leg);
                most = Mathf.Max(most, Vector3.Distance(before, _strips.PointOf(0, 2)));
            }

            Assert.That(most, Is.LessThan(0.002f));
        }

        [Test]
        public void ItLiesOnTheFloor()
        {
            var bodies = new BodyCapsule[0];
            for (var i = 0; i < 120; i++) _strips.Tick(Rest, _outward, bodies, 0.6f);

            Assert.That(_strips.PointOf(0, 2).y, Is.GreaterThan(0.59f));
        }

        [Test]
        public void CarriedFully_ItMovesWithTheBody()
        {
            var jump = new Vector3(3f, 0f, 0f);
            _strips.Carry(Hip, Hip + jump, Quaternion.identity, 1f);

            Assert.That(Vector3.Distance(_strips.PointOf(0, 2), Rest[2] + jump), Is.LessThan(0.0001f));
        }

        private static BodyCapsule LegAlong(Vector3 leg) => new(Hip, Hip + leg * 0.9f, LegRadius, true);

        private void Tick(int count, Vector3 leg, bool hasLeg = true)
        {
            var body = new List<BodyCapsule>();
            if (hasLeg) body.Add(LegAlong(leg));
            for (var i = 0; i < count; i++) _strips.Tick(Rest, _outward, body.ToArray(), 0f);
        }
    }
}
