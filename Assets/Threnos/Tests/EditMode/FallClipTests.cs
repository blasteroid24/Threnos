using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>A body that stops dead on one tick, or jumps on one, looks like a dropped frame.</summary>
    public sealed class FallClipTests
    {
        private const string Reactions = "Assets/Threnos/Models/Marrow/Reactions/";
        private const string Model = "Assets/Threnos/Models/Marrow/Marrow.fbx";
        private const float Tick = 1f / 60f;

        /// <summary>Average meters per tick for each joint. Slower than this nobody sees a change.</summary>
        private const float Still = 0.01f;

        [TestCase("Fall", 0.667f)]
        [TestCase("SweepFall", 0.68f)]
        [TestCase("FallsFlat", 0.7333f)]
        [TestCase("FoldsOver", 0.7333f)]
        [TestCase("LegGone", 0.7333f)]
        public void Landing_NeitherStopsDead_NorJerks(string name, float landing)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath($"{Reactions}{name}.fbx").OfType<AnimationClip>()
                .First(found => !found.name.StartsWith("__preview"));
            var body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
            try
            {
                var joints = body.GetComponentsInChildren<Transform>()
                    .Where(joint => joint.name.Contains("Arm") || joint.name.Contains("Leg") || joint.name.StartsWith("Hand") ||
                        joint.name.StartsWith("Foot") || joint.name is "Hips" or "Chest" or "Head").ToArray();
                // Clips are made for the parent of the hips.
                var rig = joints.Single(joint => joint.name == "Hips").parent.gameObject;
                var speeds = new List<float>();
                Vector3[] before = null;
                for (var tick = -10; landing + tick * Tick <= clip.length; tick++)
                {
                    clip.SampleAnimation(rig, landing + tick * Tick);
                    var now = joints.Select(joint => joint.position).ToArray();
                    if (before != null) speeds.Add(now.Zip(before, Vector3.Distance).Average());
                    before = now;
                }

                Assert.That(speeds.Max(), Is.GreaterThan(Still), "The clip does not move the body.");
                for (var i = 1; i < speeds.Count; i++)
                {
                    var (last, speed) = (speeds[i - 1], speeds[i]);
                    var when = $"{i - 9} ticks after landing: {last:F4} then {speed:F4}";
                    if (last > Still) Assert.That(speed, Is.GreaterThan(last * 0.35f), "Stops dead " + when);
                    if (speed > Still) Assert.That(speed, Is.LessThan(Mathf.Max(last, Still) * 1.8f), "Jerks " + when);
                }
            }
            finally
            {
                Object.DestroyImmediate(body);
            }
        }
    }
}
