using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Checks that the shots, the clips and the fight data of Vesper's finisher fit each other.</summary>
    public sealed class MoonfallTests
    {
        private const string Data = "Assets/Threnos/Data/vesper-lune.json";
        private const string Moves = "Assets/Threnos/Models/Vesper/Moves/";

        private static readonly int[] Cuts =
        {
            MoonfallShots.Low, MoonfallShots.Moon, MoonfallShots.FromBelow, MoonfallShots.Kick, MoonfallShots.Silence,
            MoonfallShots.Face, MoonfallShots.Fall, MoonfallShots.Burst,
        };

        private FinisherData _finisher;
        private MoonfallStage _stage;

        [SetUp]
        public void ReadTheFinisher()
        {
            _finisher = FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(Data).text).Finisher;
            _stage = new MoonfallStage(Vector3.zero, Vector3.forward, Vector3.right * 5f);
        }

        [Test]
        public void TheShots_EndWithTheFinisher_AndTheMoonBreaksWithTheBurst()
        {
            Assert.That(_finisher.BurstFrame, Is.EqualTo(MoonfallShots.Burst));
            Assert.That(_finisher.Total, Is.EqualTo(MoonfallShots.End));
        }

        [TestCase("MoonfallFinisher.fbx")]
        [TestCase("MoonfallVictim.fbx")]
        public void AClip_IsAsLongAsTheFinisher(string file)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(Moves + file).OfType<AnimationClip>()
                .Single(found => !found.name.StartsWith("__"));

            Assert.That(clip.length * CombatClock.TicksPerSecond, Is.EqualTo(_finisher.Total).Within(0.1f));
        }

        [Test]
        public void TheCamera_JumpsOnlyAtACut()
        {
            const float MostMetersPerTick = 0.5f;
            const float MostDegreesPerTick = 1.5f;
            for (var tick = 1; tick <= _finisher.Total; tick++)
            {
                if (Cuts.Contains(tick)) continue;

                var before = MoonfallShots.At(tick - 1, _stage);
                var now = MoonfallShots.At(tick, _stage);
                Assert.That(Vector3.Distance(before.Position, now.Position), Is.LessThan(MostMetersPerTick), $"Tick {tick}");
                Assert.That(Mathf.Abs(before.FieldOfView - now.FieldOfView), Is.LessThan(MostDegreesPerTick), $"Tick {tick}");
                Assert.That(Mathf.Abs(before.Share - now.Share), Is.LessThan(0.15f), $"Tick {tick}");
            }
        }

        [Test]
        public void TheView_StartsAndEndsAsTheViewOfTheFight()
        {
            Assert.That(MoonfallShots.At(0f, _stage).Share, Is.Zero);
            Assert.That(MoonfallShots.At(_finisher.BurstFrame, _stage).Share, Is.EqualTo(1f));
            Assert.That(MoonfallShots.At(_finisher.Total, _stage).Share, Is.Zero);
        }

        [Test]
        public void TheArena_IsGoneOnlyWhileTheyAreInTheSky()
        {
            for (var tick = 0; tick <= _finisher.Total; tick++)
                Assert.That(
                    MoonfallShots.At(tick, _stage).IsInSky, Is.EqualTo(tick is >= MoonfallShots.Moon and < MoonfallShots.Fall), $"Tick {tick}");
        }

        [Test]
        public void TheOtherSide_SeesAMirrorImage()
        {
            var mirrored = new MoonfallStage(Vector3.zero, Vector3.forward, Vector3.left * 5f);
            var place = new Vector3(1f, 2f, 3f);

            Assert.That(mirrored.Seen(place), Is.EqualTo(new Vector3(-1f, 2f, 3f)));
            Assert.That(mirrored.World(place), Is.EqualTo(_stage.World(place)));
        }

        [Test]
        public void TheFall_EndsOnTheFloor()
        {
            Assert.That(MoonfallShots.FallAt(MoonfallShots.Fall), Is.GreaterThan(MoonfallShots.Height));
            Assert.That(MoonfallShots.FallAt(MoonfallShots.Burst), Is.Zero.Within(0.001f));
        }

        [Test]
        public void TheCollar_GivesItsLightToTheMoon_AndTakesItBack()
        {
            Assert.That(Moonfall.CollarAt(0f), Is.EqualTo(1f));
            Assert.That(Moonfall.CollarAt(MoonfallShots.FromBelow), Is.Zero);
            Assert.That(Moonfall.CollarAt(MoonfallShots.Fall), Is.EqualTo(1f));
            Assert.That(Moonfall.CollarAt(_finisher.Total), Is.Zero);
        }
    }
}
