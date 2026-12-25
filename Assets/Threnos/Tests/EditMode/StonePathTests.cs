using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Where Bako's rocks and the stones of his arch are on each frame, and how the light in the floor fades.</summary>
    public sealed class StonePathTests
    {
        private FighterData _bako;
        private MoveData _stones;
        private MoveData _boulder;
        private FinisherData _finisher;

        [SetUp]
        public void Load()
        {
            _bako = FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/bako-thorne.json").text);
            _stones = _bako.FindMove("two-stones");
            _boulder = _bako.FindMove("boulder");
            _finisher = _bako.Finisher;
        }

        [Test]
        public void TwoStones_AreHeldFromTheStamp_UntilEachIsThrown()
        {
            Assert.That(StonePath.IsHeld(_stones, 0, 8), Is.False);
            Assert.That(StonePath.IsHeld(_stones, 0, 9), Is.True);
            Assert.That(StonePath.IsHeld(_stones, 0, 20), Is.True);
            Assert.That(StonePath.IsHeld(_stones, 0, 21), Is.False);
            Assert.That(StonePath.IsHeld(_stones, 1, 36), Is.True);
            Assert.That(StonePath.IsHeld(_stones, 1, 37), Is.False);
            Assert.That(StonePath.IsHeld(_stones, 2, 15), Is.False, "There are only two.");
        }

        [Test]
        public void TheBoulder_IsHeldFromFrameNine_AndThrownOnThirtyThree()
        {
            Assert.That(StonePath.IsHeld(_boulder, 0, 8), Is.False);
            Assert.That(StonePath.IsHeld(_boulder, 0, 9), Is.True);
            Assert.That(StonePath.IsHeld(_boulder, 0, 32), Is.True);
            Assert.That(StonePath.IsHeld(_boulder, 0, 33), Is.False);
            Assert.That(StonePath.IsBig(_boulder), Is.True);
            Assert.That(StonePath.IsBig(_stones), Is.False);
        }

        [Test]
        public void EveryRock_ComesOutOfTheFloor_AndNeverJumpsFromOnePlaceToAnother()
        {
            const float Farthest = 0.4f;
            Assert.That(StonePath.Stone(0, 9f, 21).y, Is.LessThan(0f));
            Assert.That(StonePath.Stone(1, 9f, 37).y, Is.LessThan(0f));
            Assert.That(StonePath.Boulder(9f).y, Is.LessThan(0f));
            Assert.That(StonePath.Boulder(32f).y, Is.GreaterThan(2f), "Over his head.");
            for (var frame = 9; frame < 21; frame++)
                Assert.That(Vector3.Distance(StonePath.Stone(0, frame, 21), StonePath.Stone(0, frame + 1, 21)), Is.LessThan(Farthest));
            for (var frame = 9; frame < 37; frame++)
                Assert.That(Vector3.Distance(StonePath.Stone(1, frame, 37), StonePath.Stone(1, frame + 1, 37)), Is.LessThan(Farthest));
            for (var frame = 9; frame < 33; frame++)
                Assert.That(Vector3.Distance(StonePath.Boulder(frame), StonePath.Boulder(frame + 1)), Is.LessThan(Farthest));
        }

        [Test]
        public void TheBoulder_FollowsTheHands_UnlessTheyAreSomewhereElse()
        {
            var path = StonePath.Boulder(30f);
            var hands = path + new Vector3(0.1f, -0.3f, 0f);
            Assert.That(StonePath.InHands(hands, 0.41f, path).x, Is.EqualTo(hands.x).Within(0.001f));
            Assert.That(StonePath.InHands(new Vector3(0f, 1f, 1.5f), 0.41f, path), Is.EqualTo(path));
        }

        [Test]
        public void AFlyingRock_IsOnItsLine_AfterNinetyCentimeters()
        {
            Assert.That(StonePath.Beside(0f), Is.EqualTo(1f));
            Assert.That(StonePath.Beside(900f), Is.Zero);
        }

        [Test]
        public void TheStonesOfTheArch_TakeTurns_AndStandWhenTheirBlowLands()
        {
            var blows = new[] { 24, 48, 72, 96 };
            for (var i = 0; i < blows.Length; i++)
            {
                var rises = blows[i] - (i < 2 ? 6 : 13);
                var last = ArchPath.StonesOf(i) - 1;
                Assert.That(ArchPath.SideOf(i), Is.EqualTo(i % 2 == 0 ? 1 : -1));
                Assert.That(ArchPath.StonesOf(i), Is.EqualTo(i < 2 ? 1 : 3));
                Assert.That(ArchPath.RisesOn(_finisher, i), Is.EqualTo(rises));
                Assert.That(ArchPath.IsThere(_finisher, i, 0, rises - 1), Is.False);
                Assert.That(ArchPath.IsThere(_finisher, i, last, blows[i]), Is.True);
                Assert.That(ArchPath.StoneAt(_finisher, i, 0, rises).Height, Is.LessThan(-0.4f), "All of it is still in the floor.");
            }

            Assert.That(ArchPath.StoneAt(_finisher, 0, 0, 40f).Height, Is.EqualTo(0.5f).Within(0.001f), "The pillar stands on the floor.");
        }

        /// <summary>No stone lies on another: each fills its own part of the circle.</summary>
        [Test]
        public void TheWedges_MeetFaceToFace_OnceTheArchStands([Values(2, 3)] int strike)
        {
            for (var stone = 0; stone < ArchPath.Wedges; stone++)
            {
                var (outward, height, aside, angle) = ArchPath.StoneAt(_finisher, strike, stone, 120f);
                Assert.That(angle, Is.EqualTo(12.5f + 25f * stone).Within(0.01f));
                Assert.That(aside, Is.EqualTo(0f).Within(0.001f));
                Assert.That(new Vector2(outward, height - 1f).magnitude, Is.EqualTo(0.98f).Within(0.001f));
                Assert.That(Mathf.Atan2(height - 1f, outward) * Mathf.Rad2Deg, Is.EqualTo(angle).Within(0.01f));
            }

            Assert.That(3 * 25f + ArchPath.HalfKeystoneAngle, Is.EqualTo(90f), "The keystone fills what is left.");
        }

        [Test]
        public void TheKeystone_ClosesTheArchOnTheBurst_AndThenItFalls()
        {
            Assert.That(_finisher.BurstFrame, Is.EqualTo(156));
            Assert.That(ArchPath.IsKeystoneThere(_finisher, 140), Is.False);
            Assert.That(ArchPath.IsKeystoneThere(_finisher, 141), Is.True);
            Assert.That(ArchPath.IsKeystoneThere(_finisher, 158), Is.True);
            Assert.That(ArchPath.IsKeystoneThere(_finisher, 159), Is.False);
            Assert.That(ArchPath.KeystoneHeight(_finisher, 141), Is.GreaterThan(4f), "It comes from above the picture.");
            Assert.That(ArchPath.KeystoneHeight(_finisher, 156), Is.EqualTo(2.05f).Within(0.001f));

            Assert.That(ArchPath.FallsOn(_finisher, 2), Is.EqualTo(159));
            Assert.That(ArchPath.FallsOn(_finisher, 3), Is.EqualTo(162));
            Assert.That(ArchPath.FallsOn(_finisher, 0), Is.EqualTo(163));
            Assert.That(ArchPath.FallsOn(_finisher, 1), Is.EqualTo(171));
        }

        /// <summary>Light that blinks fast is bad for some eyes.</summary>
        [Test]
        public void TheLightInTheFloor_RisesOnce_AndIsGoneWithinHalfASecond()
        {
            var isFading = false;
            for (var age = 1; age <= 30; age++)
            {
                var change = FloorCracks.LightAt(age) - FloorCracks.LightAt(age - 1);
                if (change < 0f) isFading = true;
                if (isFading) Assert.That(change, Is.LessThanOrEqualTo(0f), $"Tick {age}");
            }

            Assert.That(isFading, Is.True);
            Assert.That(FloorCracks.LightAt(30f), Is.Zero);
            Assert.That(FloorCracks.LightAt(80f), Is.Zero);
        }
    }
}
