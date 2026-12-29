using NUnit.Framework;
using Threnos.Game;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>A leg that hangs straight down, seen from the knee, whose foot is a little behind or in front of it.</summary>
    public sealed class KneeBendTests
    {
        private static readonly Vector3 Hinge = Vector3.left;

        [TestCase(-40f)]
        [TestCase(-3f)]
        [TestCase(-0.01f)]
        [TestCase(0f)]
        [TestCase(0.01f)]
        [TestCase(3f)]
        public void TheFootAlwaysGoesBack_HoweverStraightTheLegIs(float forward)
        {
            foreach (var wanted in new[] { 175f, 150f, 90f })
            {
                var foot = KneeBend.Turn(Vector3.up, Foot(forward), Hinge, wanted) * Foot(forward);
                Assert.That(Vector3.Angle(Vector3.up, foot), Is.EqualTo(wanted).Within(0.1f));
                Assert.That(foot.z, Is.Negative);
            }
        }

        [Test]
        public void ABentKnee_KeepsTheWayItPoints()
        {
            // The clip turns the knee 20 degrees out, and the thigh does not know it.
            var clip = Quaternion.AngleAxis(20f, Vector3.up) * Foot(-60f);
            var foot = KneeBend.Turn(Vector3.up, clip, Hinge, 100f) * clip;
            Assert.That(Vector3.Angle(Vector3.ProjectOnPlane(foot, Vector3.up), Vector3.ProjectOnPlane(clip, Vector3.up)), Is.LessThan(4f));
            Assert.That(Vector3.Angle(Vector3.up, foot), Is.EqualTo(100f).Within(1f));
        }

        private static Vector3 Foot(float degreesForward) => Quaternion.AngleAxis(-degreesForward, Vector3.right) * Vector3.down;
    }
}
