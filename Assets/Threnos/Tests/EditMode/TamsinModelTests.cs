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
    /// <summary>Checks Tamsin's prefab: its budget, and the coat and lantern in every clip a fighter has.</summary>
    public sealed class TamsinModelTests
    {
        private const string Prefab = "Assets/Threnos/Prefabs/Tamsin.prefab";
        private const string Clips = "Assets/Threnos/Models";
        private const int MostTriangles = 25_000;
        private const int MostMaterials = 2;
        private const int TicksPerSecond = 60;

        private GameObject _tamsin;
        private CoatAndLantern _hanging;
        private Dictionary<string, Transform> _bones;

        [SetUp]
        public void PutTamsinInAScene()
        {
            _tamsin = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            _hanging = _tamsin.GetComponent<CoatAndLantern>();
            _bones = _tamsin.GetComponentInChildren<SkinnedMeshRenderer>().bones.ToDictionary(bone => bone.name);
            // Outside Play Mode nobody else calls it.
            typeof(CoatAndLantern).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(_hanging, null);
        }

        [TearDown]
        public void Remove() => Object.DestroyImmediate(_tamsin);

        [Test]
        public void Model_StaysInsideTheBudget()
        {
            var skin = _tamsin.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = skin.sharedMesh;
            var indices = Enumerable.Range(0, mesh.subMeshCount).Sum(part => (int)mesh.GetIndexCount(part));

            Assert.That(indices / 3, Is.LessThanOrEqualTo(MostTriangles));
            Assert.That(skin.sharedMaterials, Has.Length.LessThanOrEqualTo(MostMaterials).And.All.Not.Null);
        }

        [Test]
        public void TheCoat_StaysOutOfTheLeg_InEveryClip()
        {
            // The coat lies this far from the bone, less a little that nobody can see.
            const float Nearest = 0.098f - 0.025f;

            EveryTick((clip, second) =>
            {
                for (var strip = 1; strip <= 5; strip++)
                {
                    var bend = _bones["TailTip" + strip].position;
                    Assert.That(FromTheLeftThigh(bend), Is.GreaterThan(Nearest), $"strip {strip}, {clip} at {second:F2} s");
                }
            });
        }

        [Test]
        public void TheLantern_StaysOnItsStrap_AndAboveTheFloor_InEveryClip()
        {
            const float StrapLength = 0.161f;

            EveryTick((clip, second) =>
            {
                var top = _bones["Lantern"].position;
                Assert.That(Vector3.Distance(top, _bones["LanternStrap"].position),
                    Is.EqualTo(StrapLength).Within(0.002f), $"{clip} at {second:F2} s");
                Assert.That(top.y, Is.GreaterThan(0f), $"{clip} at {second:F2} s");
            });
        }

        [Test]
        public void Swinging_AllocatesNothing()
        {
            _hanging.Tick();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < TicksPerSecond; i++) _hanging.Tick();

            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        private void EveryTick(Action<string, float> check)
        {
            var rig = _tamsin.GetComponentInChildren<Animator>().gameObject;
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
                    _hanging.Tick();
                    check(clip.name, second);
                }
            }
        }

        private float FromTheLeftThigh(Vector3 point)
        {
            var thigh = new BodyCapsule(_bones["UpperLeg.L"].position, _bones["LowerLeg.L"].position, 0f);
            return Vector3.Distance(point, thigh.Nearest(point));
        }
    }
}
