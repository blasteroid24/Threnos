using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>The little film before the first round: three shots, the walk to the places and a gesture there.</summary>
    public sealed class OpeningSceneTests
    {
        private const float StartPlace = Fight.DuelStartDistance * 0.5f * GroundSpace.MetersPerUnit;
        private const float Speed = 1.5f;

        /// <summary>Meters from the middle. Farther out something stands in the way in at least one arena.</summary>
        private const float FarthestStart = 4.71f;

        /// <summary>Meters from the middle, the closest walls that a camera meets in any arena.</summary>
        private const float ClosestWalls = 7.5f;

        private static readonly Vector3 Own = Vector3.left * StartPlace;
        private static readonly Vector3 Other = Vector3.right * StartPlace;

        private static IEnumerable<Footwork> Everybody => AssetDatabase.FindAssets("t:Footwork", new[] { "Assets/Threnos/Models" })
            .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Footwork>);

        [Test]
        public void TheShots_FollowEachOther_TheOwnFighterFirst()
        {
            Assert.That(OpeningScene.Ticks, Is.EqualTo(334));
            Assert.That(OpeningScene.PartAt(334), Is.EqualTo(OpeningScene.Part.OwnShot));
            Assert.That(OpeningScene.PartAt(235), Is.EqualTo(OpeningScene.Part.OwnShot));
            Assert.That(OpeningScene.PartAt(234), Is.EqualTo(OpeningScene.Part.OtherShot));
            Assert.That(OpeningScene.PartAt(153), Is.EqualTo(OpeningScene.Part.OtherShot));
            Assert.That(OpeningScene.PartAt(152), Is.EqualTo(OpeningScene.Part.Together));
            Assert.That(OpeningScene.PartAt(1), Is.EqualTo(OpeningScene.Part.Together));
            Assert.That(OpeningScene.PartAt(0), Is.EqualTo(OpeningScene.Part.None));
            Assert.That((OpeningScene.Shows(true, 300), OpeningScene.Shows(false, 300)), Is.EqualTo((true, false)));
            Assert.That((OpeningScene.Shows(true, 200), OpeningScene.Shows(false, 200)), Is.EqualTo((false, true)));
            Assert.That((OpeningScene.Shows(true, 100), OpeningScene.Shows(false, 100)), Is.EqualTo((true, true)));
        }

        [Test]
        public void TheWay_OnlyGetsShorterWithinAShot_AndEndsAtThePlace()
        {
            for (var left = OpeningScene.Ticks - 1; left >= 0; left--)
            {
                if (OpeningScene.PartAt(left) != OpeningScene.PartAt(left + 1)) continue;

                var passed = OpeningScene.MetersLeft(left + 1, Speed) - OpeningScene.MetersLeft(left, Speed);
                Assert.That(passed, Is.InRange(0f, Speed / 60f + 0.0001f), $"{left} ticks before the end");
            }

            Assert.That(OpeningScene.MetersLeft(152, Speed), Is.EqualTo(OpeningScene.LastMeters).Within(0.001f));
            Assert.That(OpeningScene.MetersLeft(1, Speed), Is.Zero);
            Assert.That(OpeningScene.MetersLeft(0, Speed), Is.Zero);
        }

        [Test]
        public void TheCamera_GlidesWithinAShot_StaysInsideTheWalls_AndEndsInTheUsualView()
        {
            foreach (var footwork in Everybody)
            {
                FinisherShot before = default;
                for (var left = OpeningScene.Ticks; left > 0; left--)
                {
                    var meters = OpeningScene.MetersLeft(left, footwork.EntranceSpeed);
                    var shot = OpeningScene.ShotAt(left, Own, Other, meters, meters, 1.75f, 1.75f);
                    Assert.That(new Vector2(shot.Position.x, shot.Position.z).magnitude, Is.LessThan(ClosestWalls));
                    Assert.That(shot.Position.y, Is.GreaterThan(0.3f));
                    if (left < OpeningScene.Ticks && OpeningScene.PartAt(left) == OpeningScene.PartAt(left + 1))
                    {
                        Assert.That(Vector3.Distance(shot.Position, before.Position), Is.LessThan(0.06f), $"{footwork.name}, {left} ticks before the end");
                        Assert.That(before.Share - shot.Share, Is.InRange(0f, 0.03f));
                    }

                    before = shot;
                }

                Assert.That(before.Share, Is.Zero, "The fight starts without a jolt.");
            }

            Assert.That(OpeningScene.ShotAt(0, Own, Other, 0f, 0f, 1.6f, 1.6f).Share, Is.Zero);
        }

        /// <summary>The way they look decides on which side the camera is, also for the player who sees the fight mirrored.</summary>
        [Test]
        public void TheCloseShots_AreInFrontOfTheOneTheyShow_AtTheHeightOfTheirFace()
        {
            foreach (var face in new[] { 1.55f, 1.6f, 1.85f })
            {
                var last = OpeningScene.ShotAt(235, Own, Other, 1.1f, 1.1f, face, face);
                var walker = Own + Vector3.left * 1.1f;
                Assert.That(last.Position.x, Is.GreaterThan(walker.x + 1f));
                Assert.That(last.Target.y, Is.InRange(face - 0.4f, face));
                Assert.That(last.Share, Is.EqualTo(1f));

                last = OpeningScene.ShotAt(153, Own, Other, 1.1f, 1.1f, face, face);
                walker = Other + Vector3.right * 1.1f;
                Assert.That(last.Position.x, Is.LessThan(walker.x - 1f));
                Assert.That(last.Target.y, Is.InRange(face - 0.4f, face));
            }
        }

        [Test]
        public void EverybodyHasTheirOwnWalkAndGesture_AndIsReadyWhenTheRoundStarts()
        {
            Assert.That(Everybody.Count(), Is.EqualTo(6));
            foreach (var footwork in Everybody)
            {
                var path = AssetDatabase.GetAssetPath(footwork);
                Assert.That(footwork.Entrance != null && footwork.Entrance.isLooping, Is.True, path);
                Assert.That(footwork.Gesture != null && !footwork.Gesture.isLooping, Is.True, path);
                Assert.That(StartPlace + OpeningScene.CloseShotMeters, Is.LessThanOrEqualTo(FarthestStart), path);
                foreach (var end in new[] { 235, 153 })
                    Assert.That(OpeningScene.MetersLeft(end, footwork.EntranceSpeed), Is.GreaterThan(0.5f), $"{path}: they walk until the cut.");

                var ticks = Mathf.CeilToInt(footwork.Gesture.length * CombatClock.TicksPerSecond);
                Assert.That(OpeningScene.GestureTick(1, footwork.EntranceSpeed), Is.GreaterThanOrEqualTo(ticks), $"{path}: they stand before they may fight.");
                Assert.That(footwork.GestureStrike, Is.InRange(1, ticks - 20), path);
            }

            Assert.That(Everybody.Select(footwork => footwork.Entrance).Distinct().Count(), Is.EqualTo(6), "Nobody walks like somebody else.");
            Assert.That(Everybody.Select(footwork => footwork.Gesture).Distinct().Count(), Is.EqualTo(6));
        }

        /// <summary>Two steps a loop. The last one falls on the tick they arrive, and the gesture starts there.</summary>
        [Test]
        public void EveryStep_IsHeardOnce_NoneAtACut_AndTheGestureFollowsTheLastOne()
        {
            foreach (var footwork in Everybody)
            {
                var feet = new FootworkPlayer(footwork);
                var steps = new List<int>();
                var gestures = 0;
                for (var left = OpeningScene.Ticks - 1; left > 0 && feet.TryOpen(left, out var moment); left--)
                {
                    Assert.That(moment.Time, Is.InRange(0f, moment.Clip.length));
                    if (moment.Clip == footwork.Gesture) gestures++;
                    if (feet.Footfall != Footfall.Step) continue;

                    steps.Add(left);
                    Assert.That(OpeningScene.PartAt(left), Is.EqualTo(OpeningScene.PartAt(left + 1)), $"{footwork.name} steps in a cut");
                }

                var stepLength = footwork.EntranceStride / 2f;
                var together = steps.Where(left => OpeningScene.PartAt(left) == OpeningScene.Part.Together).ToArray();
                Assert.That(together, Has.Length.EqualTo(Mathf.CeilToInt(OpeningScene.LastMeters / stepLength)), footwork.name);
                Assert.That(OpeningScene.GestureTick(together[^1], footwork.EntranceSpeed), Is.Zero, footwork.name);
                Assert.That(gestures, Is.EqualTo(Mathf.CeilToInt(footwork.Gesture.length * CombatClock.TicksPerSecond)).Within(1), footwork.name);
            }
        }

        [Test]
        public void EverybodyHasASoundForTheirGesture()
        {
            var sounds = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Threnos/Prefabs" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                .Select(prefab => prefab.GetComponentInChildren<FighterSounds>(true)).Where(found => found != null).ToArray();
            Assert.That(sounds.Length, Is.GreaterThanOrEqualTo(6));
            foreach (var found in sounds)
            {
                var clips = new SerializedObject(found).FindProperty("_gesture");
                Assert.That(clips.arraySize, Is.GreaterThan(0), found.name);
                for (var i = 0; i < clips.arraySize; i++) Assert.That(clips.GetArrayElementAtIndex(i).objectReferenceValue != null, Is.True, found.name);
            }
        }
    }
}
