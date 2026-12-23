using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Checks that every captured move plays without a jump.</summary>
    public sealed class CapturedMoveTests
    {
        private const string Models = "Assets/Threnos/Models";
        private const float LeastMove = 0.01f;
        private static readonly string[] Limbs = { "Hand.L", "Hand.R", "Foot.L", "Foot.R" };

        private static IEnumerable<TestCaseData> Moves() =>
            from fighter in new[] { ("Marrow", "marrow-quill"), ("Vesper", "vesper-lune") }
            from id in AssetDatabase.FindAssets("t:CapturedMove", new[] { $"{Models}/{fighter.Item1}/Moves" })
            select new TestCaseData(
                fighter.Item1, fighter.Item2, Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(id)));

        [TestCaseSource(nameof(Moves))]
        public void Strike_DoesNotJump_WhenItPullsBack(string fighter, string file, string move)
        {
            var captured = AssetDatabase.LoadAssetAtPath<CapturedMove>($"{Models}/{fighter}/Moves/{move}.asset");
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text;
            var frames = FighterFile.Parse(json).FindMove(captured.MoveId).Frames;
            var body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{fighter}/{fighter}.fbx"));
            try
            {
                var limbs = body.GetComponentsInChildren<Transform>().Where(t => Limbs.Contains(t.name)).ToArray();
                Assert.That(limbs, Has.Length.EqualTo(Limbs.Length));
                // Clips are made for the parent of the hips.
                var rig = body.GetComponentsInChildren<Transform>().Single(t => t.name == "Hips").parent.gameObject;

                // A pull-back marked too late starts with the arm already on its way: its first frame is the biggest.
                var lastActive = frames.Startup + frames.Active;
                var first = Moved(rig, limbs, captured, frames, lastActive + 1);
                var later = Enumerable.Range(lastActive + 2, frames.Recovery - 1)
                    .Max(frame => Moved(rig, limbs, captured, frames, frame));
                Assert.That(later, Is.GreaterThan(LeastMove), "The clip does not move the body.");
                Assert.That(first, Is.LessThanOrEqualTo(later));
            }
            finally
            {
                Object.DestroyImmediate(body);
            }
        }

        /// <summary>How far the fastest hand or foot goes on this combat frame.</summary>
        private static float Moved(
            GameObject rig, Transform[] limbs, CapturedMove captured, in MoveFrames frames, int frame)
        {
            captured.Clip.SampleAnimation(rig, captured.TimeAt(frames, frame - 1));
            var before = limbs.Select(limb => limb.position).ToArray();
            captured.Clip.SampleAnimation(rig, captured.TimeAt(frames, frame));
            return limbs.Select((limb, i) => Vector3.Distance(limb.position, before[i])).Max();
        }
    }
}
