using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Threnos.Game;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Threnos.Tests
{
    /// <summary>Checks Oriel's prefab: its budget, and the stiff paper on her shoulders in every clip a fighter has.</summary>
    public sealed class OrielModelTests
    {
        private const string Prefab = "Assets/Threnos/Prefabs/Oriel.prefab";
        private const string Clips = "Assets/Threnos/Models";
        private const int MostTriangles = 25_000;
        private const int MostMaterials = 2;
        private const int TicksPerSecond = 60;
        private const float Follow = 0.4f;
        private const float Farthest = 0.06f;

        private GameObject _oriel;
        private PaperShoulders _paper;
        private Dictionary<string, Transform> _bones;

        [SetUp]
        public void PutOrielInAScene()
        {
            _oriel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            _paper = _oriel.GetComponent<PaperShoulders>();
            _bones = _oriel.GetComponentInChildren<SkinnedMeshRenderer>().bones.ToDictionary(bone => bone.name);
            // Outside Play Mode nobody else calls it.
            typeof(PaperShoulders).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_paper, null);
        }

        [TearDown]
        public void Remove() => Object.DestroyImmediate(_oriel);

        [Test]
        public void Model_StaysInsideTheBudget()
        {
            var skin = _oriel.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = skin.sharedMesh;
            var indices = Enumerable.Range(0, mesh.subMeshCount).Sum(part => (int)mesh.GetIndexCount(part));

            Assert.That(indices / 3, Is.LessThanOrEqualTo(MostTriangles));
            Assert.That(skin.sharedMaterials, Has.Length.LessThanOrEqualTo(MostMaterials).And.All.Not.Null);
        }

        [Test]
        public void ArmsOut_ThePaperStaysWhereItIs()
        {
            _paper.Tick();

            Assert.That(_paper.MostAside, Is.LessThan(0.001f));
        }

        [Test]
        public void APoint_TurnsPartOfTheWay_WithItsArm()
        {
            const float Drop = 60f;
            foreach (var (side, way) in new[] { ("L", 1f), ("R", -1f) })
            {
                var point = _bones["PaperShoulder." + side];
                var rest = point.rotation;
                var arm = _bones["UpperArm." + side];
                arm.rotation = Quaternion.AngleAxis(Drop * way, _oriel.transform.forward) * arm.rotation;
                _paper.Tick();

                Assert.That(Quaternion.Angle(rest, point.rotation), Is.EqualTo(Drop * Follow).Within(0.2f), side);
            }
        }

        [Test]
        public void AnArmThatOnlyRolls_LeavesThePointAlone()
        {
            var point = _bones["PaperShoulder.R"];
            var rest = point.rotation;
            var arm = _bones["UpperArm.R"];
            arm.rotation = Quaternion.AngleAxis(50f, _bones["LowerArm.R"].position - arm.position) * arm.rotation;
            _paper.Tick();

            Assert.That(Quaternion.Angle(rest, point.rotation), Is.LessThan(0.2f));
        }

        [Test]
        public void ThePaper_LeavesTheHead_AsFarAsItMay_InEveryClip()
        {
            // A piece that may go farther has to be clear of the head. One at its limit may still touch.
            const float Clear = 0.003f;
            var data = new SerializedObject(_paper);
            var head = List(data.FindProperty("_head")).Select(block => (
                Bone: (Transform)block.FindPropertyRelative("Bone").objectReferenceValue,
                From: block.FindPropertyRelative("From").vector3Value,
                To: block.FindPropertyRelative("To").vector3Value,
                Radius: block.FindPropertyRelative("Radius").floatValue)).ToArray();
            var pieces = new[] { "_left", "_right" }.SelectMany(side => new[] { "Point", "Sleeve" }.Select(piece => (
                Bone: (Transform)data.FindProperty($"{side}.{piece}").objectReferenceValue,
                Outline: List(data.FindProperty($"{side}.{piece}Outline")).Select(point => point.vector3Value).ToArray())))
                .ToArray();
            var homes = pieces.Select(piece => piece.Bone.localPosition).ToArray();
            var atLimit = 0;
            var all = 0;

            EveryTick((clip, second) =>
            {
                var body = head.Select(block => new BodyCapsule(
                    block.Bone.TransformPoint(block.From), block.Bone.TransformPoint(block.To), block.Radius)).ToArray();
                for (var i = 0; i < pieces.Length; i++)
                {
                    var bone = pieces[i].Bone;
                    var aside = Vector3.Distance(bone.position, bone.parent.TransformPoint(homes[i]));
                    Assert.That(aside, Is.LessThan(Farthest + 0.0001f), $"{bone.name}, {clip} at {second:F2} s");
                    all++;
                    if (aside > Farthest - 0.0001f)
                    {
                        atLimit++;
                        continue;
                    }

                    var deepest = pieces[i].Outline.Select(bone.TransformPoint)
                        .Max(point => body.Max(part => part.Radius - Vector3.Distance(point, part.Nearest(point))));
                    Assert.That(deepest, Is.LessThan(Clear), $"{bone.name}, {clip} at {second:F2} s");
                }
            });
            TestContext.WriteLine($"RESULT {atLimit} of {all} at the limit");
            Assert.That(atLimit, Is.LessThan(all / 50));
        }

        [Test]
        public void GivingWay_AllocatesNothing()
        {
            _paper.Tick();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < TicksPerSecond; i++) _paper.Tick();

            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        private void EveryTick(Action<string, float> check)
        {
            var rig = _oriel.GetComponentInChildren<Animator>().gameObject;
            var clips = AssetDatabase.FindAssets("t:AnimationClip", new[] { Clips })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<AnimationClip>()
                .Where(clip => !clip.name.StartsWith("__")).ToArray();
            Assert.That(clips, Is.Not.Empty);
            foreach (var clip in clips)
            {
                for (var second = 0f; second <= clip.length; second += 1f / TicksPerSecond)
                {
                    clip.SampleAnimation(rig, second);
                    _paper.Tick();
                    check(clip.name, second);
                }
            }
        }

        private static IEnumerable<SerializedProperty> List(SerializedProperty list) =>
            Enumerable.Range(0, list.arraySize).Select(list.GetArrayElementAtIndex);
    }
}
