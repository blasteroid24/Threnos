using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>The walk of every fighter fits its stride, or their feet slide. The game plays it by the meters they go.</summary>
    public sealed class WalkClipTests
    {
        private const float Tick = 1f / CombatClock.TicksPerSecond;

        /// <summary>Meters. A foot this near to its lowest place stands.</summary>
        private const float Low = 0.004f;

        /// <summary>Meters in one tick. Nobody sees less.</summary>
        private const float MostSlide = 0.01f;

        [TestCase("Marrow", "Footwork")]
        [TestCase("Vesper", "Moves")]
        [TestCase("Tamsin", "Moves")]
        [TestCase("Isolde", "Moves")]
        [TestCase("Bako", "Moves")]
        [TestCase("Oriel", "Moves")]
        public void AStandingFoot_GoesWithTheFloor(string who, string folder)
        {
            var steps = AssetDatabase.LoadAssetAtPath<Footwork>($"Assets/Threnos/Models/{who}/{folder}/Footwork.asset");
            var body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Threnos/Models/{who}/{who}.fbx"));
            try
            {
                Check(body, steps.WalkForward, -steps.ForwardStride);
                Check(body, steps.WalkBack, steps.BackStride);
            }
            finally
            {
                Object.DestroyImmediate(body);
            }
        }

        private static void Check(GameObject body, AnimationClip clip, float stride)
        {
            var bones = body.GetComponentsInChildren<Transform>();
            var rig = bones.Single(bone => bone.name == "Hips").parent.gameObject;
            var ticks = Mathf.RoundToInt(clip.length / Tick);
            foreach (var side in new[] { "L", "R" })
            {
                var toes = bones.Single(bone => bone.name == $"Toes.{side}");
                var places = Enumerable.Range(0, ticks + 1).Select(tick =>
                {
                    clip.SampleAnimation(rig, tick * Tick);
                    return body.transform.InverseTransformPoint(toes.position);
                }).ToArray();
                var floor = places.Min(place => place.y);
                var stands = 0;
                for (var i = 1; i < places.Length; i++)
                {
                    if (places[i].y > floor + Low || places[i - 1].y > floor + Low) continue;

                    stands++;
                    Assert.That(
                        places[i].z - places[i - 1].z, Is.EqualTo(stride / ticks).Within(MostSlide), $"{clip.name}, {side}, tick {i}");
                }

                Assert.That(stands, Is.GreaterThan(ticks / 4), $"{clip.name}, {side}: it hardly ever stands");
            }
        }
    }
}
