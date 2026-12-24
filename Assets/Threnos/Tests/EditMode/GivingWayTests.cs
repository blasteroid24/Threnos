using NUnit.Framework;
using Threnos.Game;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>A small plate beside a leg that stands on the floor.</summary>
    public sealed class GivingWayTests
    {
        private const float LegRadius = 0.1f;
        private const float Tolerance = 0.001f;

        private static readonly BodyCapsule[] Leg = { new(Vector3.zero, Vector3.up, LegRadius) };

        [Test]
        public void OutsideTheLeg_ItIsNotMoved() =>
            Assert.That(GivingWay.WayOut(PlateAt(0.15f, 0.5f), Vector3.zero, Leg, 0f), Is.EqualTo(Vector3.zero));

        [Test]
        public void InsideTheLeg_ItSlidesToTheSurface_TheShortWay()
        {
            var moved = GivingWay.WayOut(PlateAt(0.06f, 0.5f), Vector3.zero, Leg, 0f);

            Assert.That(moved.x, Is.EqualTo(0.04f).Within(Tolerance));
            Assert.That(moved.y, Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void BetweenTwoLegs_ItEndsOutsideBoth()
        {
            var legs = new[] { Leg[0], new BodyCapsule(new Vector3(0.18f, 0f, 0.05f), new Vector3(0.18f, 1f, 0.05f), LegRadius) };
            var plate = PlateAt(0.09f, 0.5f);
            var moved = GivingWay.WayOut(plate, Vector3.zero, legs, 0f);

            foreach (var leg in legs)
                foreach (var point in plate)
                    Assert.That(Vector3.Distance(point + moved, leg.Nearest(point + moved)), Is.GreaterThan(LegRadius - Tolerance));
        }

        [Test]
        public void UnderTheFloor_ItRises()
        {
            var moved = GivingWay.WayOut(PlateAt(0.3f, -0.05f), Vector3.zero, Leg, 0.01f);

            Assert.That(PlateAt(0.3f, -0.05f)[0].y + moved.y, Is.EqualTo(0.01f).Within(Tolerance));
        }

        /// <summary>Its lowest point first.</summary>
        private static Vector3[] PlateAt(float side, float height) => new[]
        {
            new Vector3(side, height, 0f), new Vector3(side, height + 0.1f, 0f), new Vector3(side + 0.02f, height + 0.05f, 0f),
        };
    }
}
