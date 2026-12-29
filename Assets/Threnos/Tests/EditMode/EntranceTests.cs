using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>How both walk to their places before the first round.</summary>
    public sealed class EntranceTests
    {
        private const float StartPlace = Fight.DuelStartDistance * 0.5f * GroundSpace.MetersPerUnit;

        /// <summary>Meters from the middle. Farther out something stands in the way in at least one arena.</summary>
        private const float FarthestStart = 4.7f;

        private static IEnumerable<Footwork> Everybody => AssetDatabase.FindAssets("t:Footwork", new[] { "Assets/Threnos/Models" })
            .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Footwork>);

        [Test]
        public void TheWay_OnlyGetsShorter_AndIsOverInTimeForTheStance()
        {
            var before = float.MaxValue;
            for (var left = Match.EntranceTicks; left > EntrancePath.StanceTicks; left--)
            {
                var meters = EntrancePath.MetersLeft(left, 1.5f);
                Assert.That(meters, Is.InRange(0.00001f, before - 0.00001f), $"{left} ticks before the end");
                before = meters;
            }

            for (var left = EntrancePath.StanceTicks; left >= 0; left--) Assert.That(EntrancePath.MetersLeft(left, 1.5f), Is.Zero);
        }

        [Test]
        public void TheCamera_StartsFarAway_NeverGoesBack_AndArrivesBeforeTheRound()
        {
            Assert.That(EntrancePath.WideShare(Match.EntranceTicks), Is.EqualTo(1f));
            var before = 1f;
            for (var left = Match.EntranceTicks; left >= 0; left--)
            {
                var share = EntrancePath.WideShare(left);
                Assert.That(share, Is.InRange(0f, before));
                Assert.That(before - share, Is.LessThan(0.03f), "It never jumps.");
                before = share;
            }

            Assert.That(before, Is.Zero);
        }

        [Test]
        public void EverybodyHasAWalk_AndStartsWithinTheArena()
        {
            Assert.That(Everybody.Count(), Is.EqualTo(6));
            foreach (var footwork in Everybody)
            {
                var path = AssetDatabase.GetAssetPath(footwork);
                Assert.That(footwork.Entrance != null, Is.True, path);
                Assert.That(footwork.Entrance.isLooping, Is.True, path);
                Assert.That(
                    StartPlace + EntrancePath.MetersLeft(Match.EntranceTicks, footwork.EntranceSpeed), Is.InRange(3.3f, FarthestStart), path);
            }

            Assert.That(Everybody.Select(footwork => footwork.Entrance).Distinct().Count(), Is.EqualTo(6), "Nobody walks like somebody else.");
        }

        /// <summary>Two steps a loop, the last one on the tick they arrive.</summary>
        [Test]
        public void EveryStep_IsHeardOnce_AndTheLastOneEndsTheWay()
        {
            foreach (var footwork in Everybody)
            {
                var feet = new FootworkPlayer(footwork);
                var steps = new List<int>();
                for (var left = Match.EntranceTicks - 1; left >= EntrancePath.StanceTicks; left--)
                {
                    var moment = feet.Enter(left);
                    Assert.That(moment.Time, Is.InRange(0f, footwork.Entrance.length));
                    if (feet.Footfall == Footfall.Step) steps.Add(left);
                }

                var loops = EntrancePath.MetersLeft(Match.EntranceTicks, footwork.EntranceSpeed) / footwork.EntranceStride;
                Assert.That(steps, Has.Count.EqualTo(Mathf.CeilToInt(2f * loops)), footwork.name);
                Assert.That(steps[^1], Is.EqualTo(EntrancePath.StanceTicks));
            }
        }
    }
}
