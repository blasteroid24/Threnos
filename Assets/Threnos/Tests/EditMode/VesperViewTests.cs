using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Vesper's own clips for Still Water and Answer, his face and where a caught blow stops.</summary>
    public sealed class VesperViewTests
    {
        private const string Models = "Assets/Threnos/Models/Vesper";
        private const float Tick = 1f / 60f;

        /// <summary>A forearm that rolls farther than this in one tick is seen as a glitch.</summary>
        private const float MostRollPerTick = 90f;

        private static readonly string[] Shapes = { "Shut", "Brow", "Effort", "Mouth" };

        [Test]
        public void Answer_HasTheSameLength_FaintOrHeavy()
        {
            var answer = Move("Answer");
            Assert.That(answer.ClipFor(true), Is.Not.EqualTo(answer.ClipFor(false)));
            Assert.That(answer.ClipFor(true).length, Is.EqualTo(answer.ClipFor(false).length).Within(0.001f));
            Assert.That(answer.VictimFor(true).Clip, Is.Not.EqualTo(answer.VictimFor(false).Clip));
        }

        [Test]
        public void AMoveWithoutAHeavyClip_ShowsItsUsualOne()
        {
            var jab = Move("LeadJab");
            Assert.That(jab.ClipFor(true), Is.EqualTo(jab.Clip));
            Assert.That(jab.VictimFor(true).Clip, Is.EqualTo(jab.VictimFor(false).Clip));
            Assert.That(jab.Catch == null, Is.True);
        }

        [TestCase("StillWaterWait")]
        [TestCase("StillWaterCatch")]
        [TestCase("AnswerFaint")]
        [TestCase("AnswerFull")]
        [TestCase("WalkForward")]
        [TestCase("WalkBack")]
        [TestCase("SidestepLeft")]
        [TestCase("SidestepRight")]
        [TestCase("DashForward")]
        [TestCase("DashBack")]
        [TestCase("Guard")]
        [TestCase("BlockLight")]
        [TestCase("BlockHard")]
        [TestCase("FloorToll")]
        [TestCase("ShinKick")]
        [TestCase("StampKick")]
        [TestCase("CrescentMoon")]
        [TestCase("FloorSweep")]
        [TestCase("OpenHook")]
        [TestCase("FallingElbow")]
        [TestCase("RisingPalm")]
        [TestCase("StepPalm")]
        [TestCase("OpenJab")]
        public void Forearms_NeverRollAroundThemselves_InOneTick(string file)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath($"{Models}/Moves/{file}.fbx").OfType<AnimationClip>()
                .First(found => !found.name.StartsWith("__"));
            var body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/Vesper.fbx"));
            try
            {
                var bones = body.GetComponentsInChildren<Transform>();
                var rig = bones.Single(bone => bone.name == "Hips").parent.gameObject;
                foreach (var side in new[] { "L", "R" })
                {
                    var arm = bones.Single(bone => bone.name == $"LowerArm.{side}");
                    var hand = bones.Single(bone => bone.name == $"Hand.{side}");
                    clip.SampleAnimation(rig, 0f);
                    var (turn, way) = (arm.rotation, hand.position - arm.position);
                    for (var time = Tick; time < clip.length; time += Tick)
                    {
                        clip.SampleAnimation(rig, time);
                        var next = hand.position - arm.position;
                        var roll = Quaternion.Angle(Quaternion.FromToRotation(way, next) * turn, arm.rotation);
                        Assert.That(roll, Is.LessThan(MostRollPerTick), $"{arm.name} at {time:F3} s");
                        (turn, way) = (arm.rotation, next);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(body);
            }
        }

        /// <summary>One tick of combat shows one frame of the clip, so a foot that stands in the clip stands in the fight.</summary>
        [Test]
        public void Steps_AreAsLongAsCombatMovesHim()
        {
            var movement = FighterFile.Parse(
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/vesper-lune.json").text).Movement;
            var steps = AssetDatabase.LoadAssetAtPath<Footwork>($"{Models}/Moves/Footwork.asset");
            Assert.That(Ticks(steps.SidestepLeft), Is.EqualTo(movement.SidestepTicks).Within(0.01f));
            Assert.That(Ticks(steps.SidestepRight), Is.EqualTo(movement.SidestepTicks).Within(0.01f));
            Assert.That(Ticks(steps.DashForward), Is.EqualTo(movement.DashForwardTicks).Within(0.01f));
            Assert.That(Ticks(steps.DashBack), Is.EqualTo(movement.DashBackTicks).Within(0.01f));
            Assert.That(
                Ticks(steps.WalkForward) * movement.WalkForward * GroundSpace.MetersPerUnit,
                Is.EqualTo(steps.ForwardStride).Within(0.01f));
            Assert.That(
                Ticks(steps.WalkBack) * movement.WalkBack * GroundSpace.MetersPerUnit,
                Is.EqualTo(steps.BackStride).Within(0.01f));

            static float Ticks(AnimationClip clip) => clip.length / Tick;
        }

        /// <summary>His own strikes are made for their frames, so nothing is stretched and the limb arrives on the first active one.</summary>
        [TestCase("LeadJab")]
        [TestCase("HookPunch")]
        [TestCase("ShortElbow")]
        [TestCase("SideKick")]
        [TestCase("CrescentKick")]
        [TestCase("LowKick")]
        [TestCase("OpenPalm")]
        [TestCase("RisingFist")]
        [TestCase("LegSweep")]
        public void Strikes_AreAsLongAsTheirFrames(string file)
        {
            var strike = Move(file);
            var frames = FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/vesper-lune.json").text)
                .FindMove(strike.MoveId).Frames;
            Assert.That(strike.Clip.length / Tick, Is.EqualTo(frames.Total).Within(0.01f));
            Assert.That(strike.HitTime / Tick, Is.EqualTo(frames.FirstActiveFrame).Within(0.01f));
        }

        [Test]
        public void Everybody_PlantsTheirFeet_AndOnlyVesperAndOrielWhileWalking()
        {
            var planted = AssetDatabase.FindAssets("t:Footwork", new[] { "Assets/Threnos" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => AssetDatabase.LoadAssetAtPath<Footwork>(path).PlantsFeet).ToArray();
            const string Vesper = Models + "/Moves/Footwork.asset";
            const string Oriel = "Assets/Threnos/Models/Oriel/Moves/Footwork.asset";
            Assert.That(planted, Is.EquivalentTo(new[]
            {
                Vesper, Oriel, "Assets/Threnos/Models/Marrow/Footwork/Footwork.asset",
                "Assets/Threnos/Models/Isolde/Moves/Footwork.asset",
                "Assets/Threnos/Models/Bako/Moves/Footwork.asset",
                "Assets/Threnos/Models/Tamsin/Moves/Footwork.asset",
            }));
            Assert.That(
                planted.Where(path => !AssetDatabase.LoadAssetAtPath<Footwork>(path).WalksUnplanted),
                Is.EquivalentTo(new[] { Vesper, Oriel }));
        }

        [Test]
        public void Face_GoesFromKeyToKey_AndHoldsTheLast()
        {
            var track = JsonUtility.FromJson<FaceTrack>(
                "{\"_keys\":[{\"Frame\":4,\"Look\":{\"Shut\":1}},{\"Frame\":8,\"Look\":{\"Brow\":1}}]}");
            Assert.That((track.At(1f).Shut, track.At(4f).Shut), Is.EqualTo((1f, 1f)));
            Assert.That((track.At(6f).Shut, track.At(6f).Brow), Is.EqualTo((0.5f, 0.5f)));
            Assert.That((track.At(50f).Shut, track.At(50f).Brow), Is.EqualTo((0f, 1f)));
            Assert.That(default(FaceTrack).At(3f).Shut, Is.Zero);
        }

        [Test]
        public void Model_HasEveryFaceShape_AndKeepsTheBudget()
        {
            var skin = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/Vesper.fbx")
                .GetComponentInChildren<SkinnedMeshRenderer>();
            foreach (var shape in Shapes) Assert.That(skin.sharedMesh.GetBlendShapeIndex(shape), Is.Not.Negative, shape);
            Assert.That(skin.sharedMesh.triangles.Length / 3, Is.LessThanOrEqualTo(25000));
            Assert.That(skin.sharedMaterials, Has.Length.LessThanOrEqualTo(2));
        }

        /// <summary>Meters apart, and how far from the one who strikes the palm waits.</summary>
        [TestCase(0.5f, 0.25f)]
        [TestCase(0.8f, 0.3f)]
        [TestCase(1.4f, 0.85f)]
        public void ACaughtStrike_StopsAtThePalm(float distance, float stops) =>
            Assert.That(CatchPlayer.StrikeStopsAt(distance), Is.EqualTo(stops).Within(0.0001f));

        private static CapturedMove Move(string file) =>
            AssetDatabase.LoadAssetAtPath<CapturedMove>($"{Models}/Moves/{file}.asset");
    }
}
