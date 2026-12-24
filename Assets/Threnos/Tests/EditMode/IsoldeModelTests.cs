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
    /// <summary>Checks Isolde's prefab: its budget, and the floating plates in every clip a fighter has.</summary>
    public sealed class IsoldeModelTests
    {
        private const string Prefab = "Assets/Threnos/Prefabs/Isolde.prefab";
        private const string Clips = "Assets/Threnos/Models";
        private const int MostTriangles = 25_000;
        private const int MostMaterials = 2;
        private const int TicksPerSecond = 60;

        private GameObject _isolde;
        private MagnetPlates _plates;
        private Dictionary<string, Transform> _bones;

        [SetUp]
        public void PutIsoldeInAScene()
        {
            _isolde = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            _plates = _isolde.GetComponent<MagnetPlates>();
            _bones = _isolde.GetComponentInChildren<SkinnedMeshRenderer>().bones.ToDictionary(bone => bone.name);
            // Outside Play Mode nobody else calls it.
            typeof(MagnetPlates).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_plates, null);
        }

        [TearDown]
        public void Remove() => Object.DestroyImmediate(_isolde);

        [Test]
        public void Model_StaysInsideTheBudget()
        {
            var skin = _isolde.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = skin.sharedMesh;
            var indices = Enumerable.Range(0, mesh.subMeshCount).Sum(part => (int)mesh.GetIndexCount(part));

            Assert.That(indices / 3, Is.LessThanOrEqualTo(MostTriangles));
            Assert.That(skin.sharedMaterials, Has.Length.LessThanOrEqualTo(MostMaterials).And.All.Not.Null);
        }

        [Test]
        public void Standing_ThePlatesStayWhereTheyAre()
        {
            _plates.Tick();

            Assert.That(_plates.MostAside, Is.LessThan(0.01f));
        }

        [Test]
        public void ThePlates_StayOutOfTheirLeg_AndNear_InEveryClip()
        {
            // The leg is this thick without its boot and trousers, so a plate this far away does not touch it.
            const float Nearest = 0.05f;
            const float Farthest = 0.2f;

            EveryTick((clip, second) =>
            {
                Assert.That(_plates.MostAside, Is.LessThan(Farthest), $"{clip} at {second:F2} s");
                foreach (var side in new[] { "L", "R" })
                {
                    for (var plate = 0; plate < _plates.PerLeg; plate++)
                    {
                        for (var share = 0f; share < 1f; share += 0.1f)
                        {
                            var place = _plates.EdgeOf(side == "L", plate, share);
                            foreach (var (from, to) in new[] { ("UpperLeg.", "LowerLeg."), ("LowerLeg.", "Foot.") })
                                Assert.That(From(place, from + side, to + side), Is.GreaterThan(Nearest),
                                    $"plate {plate} {side}, {clip} at {second:F2} s");
                        }
                    }
                }
            });
        }

        [Test]
        public void GivingWay_AllocatesNothing()
        {
            _plates.Tick();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < TicksPerSecond; i++) _plates.Tick();

            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        private void EveryTick(Action<string, float> check)
        {
            var rig = _isolde.GetComponentInChildren<Animator>().gameObject;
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
                    _plates.Tick();
                    check(clip.name, second);
                }
            }
        }

        private float From(Vector3 place, string from, string to)
        {
            var part = new BodyCapsule(_bones[from].position, _bones[to].position, 0f);
            return Vector3.Distance(place, part.Nearest(place));
        }
    }
}
