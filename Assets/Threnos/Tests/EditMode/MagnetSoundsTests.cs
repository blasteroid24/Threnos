using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace Threnos.Tests
{
    /// <summary>When Isolde's plates and her electricity can be heard. How they sound is for ears.</summary>
    public sealed class MagnetSoundsTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const string Audio = "Assets/Threnos/Audio";

        private Fight _fight;

        [SetUp]
        public void SetUp() => _fight = Fight.Duel(Load("isolde-kray"), Load("marrow-quill"));

        [Test]
        public void ThePlates_Leave_AndComeHome_WhetherTheyMeetSomebodyOrNot([Values(2000, 5000)] int distance)
        {
            WalkTo(distance);
            Assert.That(
                CuesAfter(FighterButtons.Palm),
                Is.EqualTo(new[] { (8, MagnetCue.PlatesLeave), (25, MagnetCue.PlatesComeHome) }));
        }

        [Test]
        public void TheLeapAndTheRails_AreHeardWhenSheLeaves_AndTheCurrentWhenSheLands()
        {
            WalkTo(1300);
            Assert.That(CuesAfter(FighterButtons.Special | FighterButtons.Down), Is.EqualTo(new[] { (8, MagnetCue.Leap), (31, MagnetCue.Current), (46, MagnetCue.PlatesComeHome) }));
            WalkTo(1300);
            Assert.That(CuesAfter(FighterButtons.Special | FighterButtons.Forward), Is.EqualTo(new[] { (5, MagnetCue.DrawIn), (17, MagnetCue.Launch), (45, MagnetCue.PlatesComeHome) }));
        }

        [Test]
        public void Grounded_CirclesBeforeEachStrike_AndIsSilentUntilTheLightning()
        {
            WalkTo(1000);
            Assert.That(CuesAfter(FighterButtons.Special), Is.EqualTo(new[]
            {
                (12, MagnetCue.Circle), (36, MagnetCue.Circle), (60, MagnetCue.Circle), (84, MagnetCue.Circle),
                (163, MagnetCue.Lightning), (198, MagnetCue.PlatesComeHome)
            }));

            var finisher = _fight.Fighter.Data.Finisher;
            var rings = Clip("isolde-strike-4").length * CombatClock.TicksPerSecond;
            Assert.That(rings, Is.LessThan(finisher.Silence * 0.6f), "The silence must be heard.");
        }

        [Test]
        public void TheLightning_ComesOnTheTickTheyMeetTheFloor_AndIsHeardOnADummyToo()
        {
            WalkTo(1000);
            var frames = new List<(int, int)>();
            Play(FighterButtons.Special, () =>
            {
                if (MagnetSounds.CueOf(_fight.Fighter) == MagnetCue.Lightning) frames.Add((_fight.Fighter.Frame, _fight.Opponent.Frame));
            });
            Assert.That(frames, Is.EqualTo(new[] { (163, 7) }));

            _fight = Fight.Practice(Load("isolde-kray"));
            WalkTo(1000);
            Assert.That(CuesAfter(FighterButtons.Special), Has.Member((163, MagnetCue.Lightning)));
        }

        [TestCase(25, 0)]
        [TestCase(31, 1)]
        public void EachHitOfDeadDrop_HasItsOwnSound(int frame, int hit) =>
            Assert.That(MagnetSounds.HitOf(Isolde("dead-drop"), frame), Is.EqualTo(hit));

        [Test]
        public void ALanding_IsHeardOnce_AndHeavierAfterASlam()
        {
            WalkTo(900);
            var fell = LandingsAfter(FighterButtons.Heavy | FighterButtons.Forward);
            WalkTo(900);
            var slammed = LandingsAfter(FighterButtons.Heavy | FighterButtons.Forward, FighterButtons.Special | FighterButtons.Forward);
            WalkTo(900);
            var dropped = LandingsAfter(FighterButtons.Special | FighterButtons.Down);
            WalkTo(900);
            var grounded = LandingsAfter(FighterButtons.Special);
            Assert.That(new[] { fell.Count, slammed.Count, dropped.Count, grounded.Count }, Is.All.EqualTo(1));
            Assert.That(slammed[0], Is.GreaterThan(fell[0]));
            Assert.That(dropped[0], Is.EqualTo(fell[0]));
            Assert.That(grounded[0], Is.EqualTo(slammed[0]));
        }

        [Test]
        public void ATripOnTheFloor_IsNoLanding()
        {
            WalkTo(900);
            Assert.That(LandingsAfter(FighterButtons.Palm | FighterButtons.Down), Is.Empty);
        }

        [TestCase("marrow-quill")]
        [TestCase("vesper-lune")]
        [TestCase("tamsin-rook")]
        public void NobodyElse_SoundsOfMagnets(string fighter)
        {
            _fight = Fight.Duel(Load(fighter), Load(fighter));
            Assert.That(MagnetSounds.HasMagnets(_fight.Fighter.Data), Is.False);
            Assert.That(_fight.Fighter.Data.Moves.Where(MagnetSounds.Covers), Is.Empty);
            foreach (var press in new[] { FighterButtons.Special, FighterButtons.Palm, FighterButtons.Special | FighterButtons.Down })
            {
                WalkTo(1000);
                Assert.That(CuesAfter(press), Is.Empty);
                WalkTo(1000);
                Assert.That(LandingsAfter(press), Is.Empty);
            }
        }

        [Test]
        public void ItCosts_NoMemoryInAFight()
        {
            WalkTo(900);
            _fight.FillPower();
            _fight.Tick(new FighterInput(FighterButtons.Special, FighterButtons.Special));
            Assert.That(() =>
            {
                MagnetSounds.CueOf(_fight.Fighter);
                MagnetSounds.LandingOf(_fight.Opponent);
            }, Is.Not.AllocatingGCMemory());
        }

        [TestCase("Fight")]
        [TestCase("TrainingRoom")]
        public void EverySound_IsInTheScene_AndStopsWithTheOthers(string scene)
        {
            var opened = EditorSceneManager.OpenScene($"Assets/Threnos/Scenes/{scene}.unity", OpenSceneMode.Additive);
            try
            {
                var sounds = InScene<MagnetSounds>(opened);
                var used = new List<string>();
                var field = new SerializedObject(sounds).GetIterator();
                while (field.Next(true))
                {
                    if (field.propertyType != SerializedPropertyType.ObjectReference || !field.propertyPath.StartsWith("_")) continue;

                    Assert.That(field.objectReferenceValue, Is.Not.Null, field.propertyPath);
                    if (field.objectReferenceValue is AudioClip clip) used.Add(clip.name);
                }

                var made = AssetDatabase.FindAssets("isolde- t:AudioClip", new[] { Audio })
                    .Select(guid => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)));
                Assert.That(used, Is.EquivalentTo(made));

                var common = new SerializedObject(InScene<FightSounds>(opened));
                Assert.That(common.FindProperty("_magnets").objectReferenceValue, Is.SameAs(sounds));
                Assert.That(
                    new SerializedObject(sounds).FindProperty("_source").objectReferenceValue,
                    Is.SameAs(common.FindProperty("_source").objectReferenceValue), "FightSounds.Hush stops only its own source.");
            }
            finally
            {
                EditorSceneManager.CloseScene(opened, true);
            }
        }

        private static T InScene<T>(UnityEngine.SceneManagement.Scene scene) =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

        private static FighterData Load(string id) => FighterFile.Parse(
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{id}.json").text);

        private MoveData Isolde(string id) => _fight.Fighter.Data.Moves.Single(move => move.Id == id);

        private static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Audio}/{name}.wav");

        /// <summary>From a fresh start.</summary>
        private void WalkTo(int distance)
        {
            _fight.Reset();
            for (var i = 0; i < 200 && _fight.Distance > distance; i++) _fight.Tick(new FighterInput(FighterButtons.Forward, None));
            for (var i = 0; i < 200 && _fight.Distance < distance; i++) _fight.Tick(new FighterInput(FighterButtons.Back, None));
            for (var i = 0; i < 26; i++) _fight.Tick(default);
        }

        /// <summary>Presses once with full power, and lists what can be heard until the move is over, with its frame.</summary>
        private List<(int, MagnetCue)> CuesAfter(FighterButtons press)
        {
            var cues = new List<(int, MagnetCue)>();
            Play(press, () =>
            {
                var cue = MagnetSounds.CueOf(_fight.Fighter);
                if (cue != MagnetCue.None) cues.Add((_fight.Fighter.Frame, cue));
            });
            return cues;
        }

        /// <param name="next">Pressed as soon as the first move is over.</param>
        private List<float> LandingsAfter(FighterButtons press, FighterButtons next = None)
        {
            var landings = new List<float>();
            Play(press, () =>
            {
                var landing = MagnetSounds.LandingOf(_fight.Opponent);
                if (landing > 0f) landings.Add(landing);
            }, next);
            return landings;
        }

        private void Play(FighterButtons press, Action onEachStep, FighterButtons next = None)
        {
            _fight.FillPower();
            _fight.Tick(new FighterInput(press, press & FighterButtons.Attacks));
            for (var i = 0; i < 400; i++)
            {
                if (_fight.HasAdvanced) onEachStep();
                var isNow = next != None && _fight.Fighter.Action == FighterAction.Idle;
                _fight.Tick(isNow ? new FighterInput(next, next & FighterButtons.Attacks) : default);
                if (isNow) next = None;
            }
        }
    }
}
