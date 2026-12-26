using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Marrow's finisher is one clip for each of the two bodies, so both have to fit the ticks of combat.</summary>
    public sealed class MarrowFinisherTests
    {
        private const string Models = "Assets/Threnos/Models/";
        private const float LeastStanding = 0.7f;
        private const float MostLying = 0.35f;

        private GameObject _marrow;
        private FighterBody _body;
        private CapturedFinisher _clips;
        private FinisherData _finisher;

        [SetUp]
        public void SetUp()
        {
            _marrow = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Threnos/Prefabs/Marrow.prefab"));
            _body = _marrow.GetComponentInChildren<FighterBody>();
            _clips = AssetDatabase.LoadAssetAtPath<CapturedFinisher>(Models + "Marrow/Moves/Finisher.asset");
            _finisher = FighterFile.Parse(
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/marrow-quill.json").text).Finisher;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_marrow);

        [Test]
        public void TheWholeClip_IsAsLongAsTheFinisher() =>
            Assert.That(_clips.Whole.length * CombatClock.TicksPerSecond, Is.EqualTo(_finisher.Total).Within(0.6f));

        [Test]
        public void TheHands_AreFistsForTheJab_AndOpenForThePalmsAndTheListening()
        {
            Assert.That(_clips.OpenHandsAt(_finisher.FirstStrike), Is.EqualTo(0f).Within(0.01f));
            Assert.That(_clips.OpenHandsAt(_finisher.LastStrike), Is.EqualTo(1f).Within(0.01f));
            Assert.That(_clips.OpenHandsAt(_finisher.BurstFrame), Is.EqualTo(1f).Within(0.01f));
            Assert.That(_clips.OpenHandsAt(_finisher.Total), Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void WithoutACurve_TheHandsStayClosed()
        {
            var vesper = AssetDatabase.LoadAssetAtPath<CapturedFinisher>(Models + "Vesper/Moves/Finisher.asset");
            Assert.That(vesper.OpenHandsAt(100f), Is.EqualTo(0f));
        }

        [Test]
        public void TheVictim_StandsUntilTheBurst_AndLiesWhenCombatPutsThemOnTheFloor()
        {
            for (var tick = 0; tick <= _finisher.BurstFrame; tick += 4)
                Assert.That(HipsAt(tick), Is.GreaterThan(LeastStanding), $"tick {tick}");
            Assert.That(HipsAt(_finisher.BurstFrame + FallPath.LandTick), Is.LessThan(MostLying));
        }

        private float HipsAt(int tick)
        {
            var rig = _marrow.GetComponentInChildren<Animator>().gameObject;
            _clips.Victim.SampleAnimation(rig, tick / (float)CombatClock.TicksPerSecond);
            return _body.JointOf(BodyJoint.Hips).position.y;
        }
    }
}
