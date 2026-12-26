using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Threnos.Tests
{
    /// <summary>The Last Arch shows two bodies between standing stones, and neither may lean over a stone or into it.</summary>
    public sealed class LastArchTests
    {
        private const string Prefabs = "Assets/Threnos/Prefabs/";
        private const float LeastGap = 0.05f;

        /// <summary>Meters from Bako to the opponent when the grab connects, chest to chest.</summary>
        private const float StartsAt = 0.88f;
        private const float LeastStanding = 0.6f;
        private const float MostLying = 0.35f;

        private CapturedFinisher _clips;
        private FinisherData _finisher;
        private GameObject _shown;
        private MarrowBody _body;

        [SetUp]
        public void Load()
        {
            _clips = AssetDatabase.LoadAssetAtPath<CapturedFinisher>("Assets/Threnos/Models/Bako/Moves/Finisher.asset");
            _finisher = FighterFile.Parse(
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/bako-thorne.json").text).Finisher;
        }

        [TearDown]
        public void Remove()
        {
            if (_shown == null) return;

            Call(_body, "OnDestroy");
            Object.DestroyImmediate(_shown);
        }

        [Test]
        public void BothClips_AreAsLongAsTheFinisher()
        {
            Assert.That(_clips.Whole.length * CombatClock.TicksPerSecond, Is.EqualTo(_finisher.Total).Within(0.6f));
            Assert.That(_clips.Victim, Is.Not.Null, "The opponent answers every blow.");
            Assert.That(_clips.Victim.length * CombatClock.TicksPerSecond, Is.EqualTo(_finisher.Total).Within(0.6f));
        }

        [Test]
        public void HisHeadAndArms_KeepClearOfEveryStone_OnEveryTick()
        {
            Show("Bako", _clips.Whole);
            var part = Vertices(bone => IsHead(bone) || IsArm(bone));
            for (var tick = ArchPath.RisesOn(_finisher, 0); tick <= _finisher.BurstFrame; tick++)
            {
                var radius = FinisherPath.At(_finisher, tick, StartsAt, _clips.StandOff, _clips.StepBackAfter).Radius;

                _shown.transform.SetPositionAndRotation(Vector3.back * radius, Quaternion.identity);
                AssertClear(_clips.Whole, tick, part);
            }
        }

        [TestCase("Vesper")]
        [TestCase("Marrow")]
        [TestCase("Tamsin")]
        [TestCase("Bako")]
        [TestCase("Isolde")]
        [TestCase("Oriel")]
        public void TheirHead_KeepsClearOfTheStones_UntilTheKeystoneHits(string fighter)
        {
            Assert.That(_clips.Victim, Is.Not.Null);
            Show(fighter, _clips.Victim);
            _shown.transform.rotation = Quaternion.LookRotation(Vector3.back);
            var part = Vertices(IsHead);
            for (var tick = ArchPath.RisesOn(_finisher, 0); tick <= _finisher.BurstFrame; tick++)
                AssertClear(_clips.Victim, tick, part);
        }

        [Test]
        public void TheOpponent_StandsUntilTheKeystone_AndLiesWhenCombatPutsThemOnTheFloor()
        {
            Assert.That(_clips.Victim, Is.Not.Null);
            Show("Marrow", _clips.Victim);
            for (var tick = 0; tick <= _finisher.BurstFrame; tick += 4)
                Assert.That(HipsAt(tick), Is.GreaterThan(LeastStanding), $"tick {tick}");
            Assert.That(HipsAt(_finisher.BurstFrame + FallPath.LandTick), Is.LessThan(MostLying));
        }

        private float HipsAt(int tick)
        {
            Pose(_clips.Victim, tick);
            return _body.JointOf(BodyJoint.Hips).position.y;
        }

        private void AssertClear(AnimationClip clip, int tick, List<(SkinnedMeshRenderer Skin, int[] Points)> parts)
        {
            Pose(clip, tick);
            var stones = StonesAt(tick);
            foreach (var (skin, points) in parts)
            {
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                var places = mesh.vertices;
                Object.DestroyImmediate(mesh);
                var toWorld = skin.transform.localToWorldMatrix;
                foreach (var (name, pose, half) in stones)
                {
                    var least = points.Min(point => GapTo(pose, half, toWorld.MultiplyPoint3x4(places[point])));
                    Assert.That(least, Is.GreaterThan(LeastGap), $"{skin.name} and {name} on tick {tick}");
                }
            }
        }

        /// <summary>Each stone as the block it was carved from, which is a little bigger than itself.</summary>
        private List<(string Name, Pose Pose, Vector3 Half)> StonesAt(int tick)
        {
            const float outer = ArchPath.Radius + ArchPath.Thickness / 2f;
            var wedge = 2f * outer * Mathf.Tan(ArchPath.WedgeAngle / 2f * Mathf.Deg2Rad);
            var stones = new List<(string, Pose, Vector3)>();
            for (var strike = 0; strike < _finisher.Strikes; strike++)
            for (var stone = 0; stone < ArchPath.StonesOf(strike); stone++)
            {
                if (!ArchPath.IsThere(_finisher, strike, stone, tick)) continue;

                var size = strike < ArchPath.Sides
                    ? new Vector3(ArchPath.Thickness, ArchPath.PillarHeight, ArchPath.Depth)
                    : new Vector3(wedge, ArchPath.Thickness, ArchPath.Depth);
                stones.Add((
                    $"stone {stone + 1} of blow {strike + 1}",
                    ArchPath.PoseAt(_finisher, strike, stone, tick, Vector3.zero, Vector3.forward), size / 2f));
            }

            return stones;
        }

        /// <returns>Meters from the block, or 0 inside it.</returns>
        private static float GapTo(in Pose pose, Vector3 half, Vector3 place)
        {
            var from = Quaternion.Inverse(pose.rotation) * (place - pose.position);
            return new Vector3(
                Mathf.Max(0f, Mathf.Abs(from.x) - half.x), Mathf.Max(0f, Mathf.Abs(from.y) - half.y),
                Mathf.Max(0f, Mathf.Abs(from.z) - half.z)).magnitude;
        }

        private void Show(string fighter, AnimationClip clip)
        {
            _shown = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + fighter + ".prefab"));
            _body = _shown.GetComponentInChildren<MarrowBody>();
            // Outside Play Mode nobody else calls it.
            Call(_body, "Awake");
            foreach (var part in _shown.GetComponentsInChildren<LooseParts>()) Call(part, "Awake");
            foreach (var part in _shown.GetComponentsInChildren<StoneArm>()) Call(part, "Awake");
            _body.Prepare(new[] { clip });
        }

        private void Pose(AnimationClip clip, int tick) => _body.Apply(
            default, new ClipMoment(clip, tick / (float)CombatClock.TicksPerSecond, 0f, 0), float.MaxValue);

        private List<(SkinnedMeshRenderer, int[])> Vertices(Func<string, bool> belongs) =>
            _shown.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Select(skin =>
                {
                    var bones = skin.bones.Select(bone => belongs(bone.name)).ToArray();
                    var weights = skin.sharedMesh.boneWeights;
                    return (skin, Enumerable.Range(0, weights.Length).Where(i => bones[weights[i].boneIndex0]).ToArray());
                })
                .Where(part => part.Item2.Length > 0).ToList();

        private static bool IsHead(string bone) => bone is "Head" or "Neck";

        private static bool IsArm(string bone) =>
            bone.StartsWith("UpperArm") || bone.StartsWith("LowerArm") || bone.StartsWith("Hand") || bone.StartsWith("Thumb") ||
            bone.StartsWith("Index") || bone.StartsWith("Middle") || bone.StartsWith("Ring") || bone.StartsWith("Little");

        private static void Call(MonoBehaviour part, string method) =>
            part.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(part, null);
    }
}
