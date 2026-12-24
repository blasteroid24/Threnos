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
    /// <summary>Checks Bako's prefab: its budget, the wider shoulders and the stone that follows the right arm.</summary>
    public sealed class BakoModelTests
    {
        private const string Prefab = "Assets/Threnos/Prefabs/Bako.prefab";
        private const string Clips = "Assets/Threnos/Models/Marrow";
        private const int MostTriangles = 25_000;
        private const int MostMaterials = 2;
        private const int TicksPerSecond = 60;
        private static readonly string[] Arms = { "UpperArm.L", "UpperArm.R" };

        private GameObject _bako;
        private MarrowBody _body;
        private StoneArm _stone;
        private Dictionary<string, Transform> _bones;

        [SetUp]
        public void PutBakoInAScene()
        {
            _bako = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            _body = _bako.GetComponent<MarrowBody>();
            _stone = _bako.GetComponent<StoneArm>();
            _bones = _bako.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(skin => skin.bones).Distinct()
                .ToDictionary(bone => bone.name);
            // Outside Play Mode nobody else calls it.
            Wake(_body);
            Wake(_stone);
        }

        [TearDown]
        public void Remove()
        {
            typeof(MarrowBody).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_body, null);
            Object.DestroyImmediate(_bako);
        }

        [Test]
        public void Model_StaysInsideTheBudget()
        {
            var skins = _bako.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var triangles = skins.Select(skin => skin.sharedMesh)
                .Sum(mesh => Enumerable.Range(0, mesh.subMeshCount).Sum(part => (int)mesh.GetIndexCount(part))) / 3;
            var materials = skins.SelectMany(skin => skin.sharedMaterials).Distinct().ToArray();

            Assert.That(triangles, Is.LessThanOrEqualTo(MostTriangles));
            Assert.That(materials, Has.Length.LessThanOrEqualTo(MostMaterials).And.All.Not.Null);
        }

        [Test]
        public void TheBareHand_IsHidden_WhileTheStoneHandIsOn()
        {
            var parts = _bako.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(skin => skin.name);

            Assert.That(parts["StoneHand"].gameObject.activeSelf, Is.True);
            Assert.That(parts["Hand_R"].gameObject.activeSelf, Is.False);
        }

        [Test]
        public void TheArms_StayFartherOut_InEveryClip()
        {
            var rest = Arms.Select(arm => _bones[arm].localPosition).ToArray();
            var clips = AssetDatabase.FindAssets("t:AnimationClip", new[] { Clips })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<AnimationClip>()
                .Where(clip => !clip.name.StartsWith("__")).ToArray();
            Assert.That(clips, Is.Not.Empty);
            _body.Prepare(clips);

            foreach (var clip in clips)
            {
                for (var second = 0f; second <= clip.length; second += 0.1f)
                {
                    _body.Apply(default, new ClipMoment(clip, second, 0f, 0), float.MaxValue);
                    for (var i = 0; i < Arms.Length; i++)
                        Assert.That(Vector3.Distance(_bones[Arms[i]].localPosition, rest[i]), Is.LessThan(0.0001f),
                            $"{Arms[i]}, {clip.name} at {second:F2} s");
                }
            }
        }

        [Test]
        public void TheShoulderBlocks_FollowTheArm_MoreTheCloserTheySit()
        {
            const float Lift = 40f;
            var rest = Enumerable.Range(1, 5).Select(i => _bones["Fan" + i].rotation).ToArray();
            var arm = _bones["UpperArm.R"];
            arm.rotation = Quaternion.AngleAxis(Lift, _bako.transform.forward) * arm.rotation;
            _stone.Tick();

            var turned = rest.Select((turn, i) => Quaternion.Angle(turn, _bones["Fan" + (i + 1)].rotation)).ToArray();
            Assert.That(turned, Is.Ordered.Ascending);
            Assert.That(turned[0], Is.EqualTo(Lift * 0.05f).Within(0.2f));
            Assert.That(turned[4], Is.EqualTo(Lift * 0.64f).Within(0.2f));
        }

        [Test]
        public void AnArmThatOnlyRolls_LeavesTheShoulderAlone()
        {
            var block = _bones["Fan5"];
            var rest = block.rotation;
            var arm = _bones["UpperArm.R"];
            arm.rotation = Quaternion.AngleAxis(50f, _bones["LowerArm.R"].position - arm.position) * arm.rotation;
            _stone.Tick();

            Assert.That(Quaternion.Angle(rest, block.rotation), Is.LessThan(0.2f));
        }

        [Test]
        public void Following_AllocatesNothing()
        {
            _stone.Tick();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < TicksPerSecond; i++) _stone.Tick();

            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        private static void Wake(MonoBehaviour part) =>
            part.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(part, null);
    }
}
