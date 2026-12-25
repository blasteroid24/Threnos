using System;
using System.Collections.Generic;
using System.IO;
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
    /// <summary>When Oriel's paper can be heard. How it sounds is for ears.</summary>
    public sealed class PaperSoundsTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const string Audio = "Assets/Threnos/Audio";
        private const int Near = 950;

        private static readonly (string Field, string Sound)[] Single =
        {
            ("_bombFold", "bomb-fold"), ("_bombThrow", "bomb-throw"), ("_bombPull", "bomb-pull"), ("_bombBurst", "bomb-burst"),
            ("_bombLost", "bomb-lost"), ("_bladesFold", "blades-fold"), ("_gone", "gone"), ("_copiesOpen", "copies-open"),
            ("_packetCloses", "packet-close"), ("_packetBursts", "packet-burst"), ("_crash", "crash"),
        };

        private static readonly (string Field, string Sound, int Count)[] Several =
        {
            ("_bombStick", "bomb-stick", 2), ("_bombSwell", "bomb-swell", 3), ("_bladeFly", "blade-fly", 3), ("_bladeHit", "blade-hit", 3),
            ("_strikes", "strike", 5), ("_wrap", "wrap", 2), ("_packetCracks", "packet-crack", 3),
        };

        private Fight _fight;

        private FighterState Oriel => _fight.Fighter;

        [SetUp]
        public void SetUp()
        {
            _fight = Fight.Duel(Load("oriel-dace"), Load("marrow-quill"));
            WalkUp();
        }

        [Test]
        public void TheBlades_AreFolded_AndEachIsHeardBeforeItCuts() =>
            Assert.That(CuesAfter(FighterButtons.Special | FighterButtons.Down), Is.EqualTo(new[]
            {
                (1, PaperCue.BladesFold), (12, PaperCue.BladeFlies), (16, PaperCue.BladeFlies), (20, PaperCue.BladeFlies)
            }));

        [Test]
        public void TheBomb_FoldsBeforeItFlies_AndThePullIsHeardAtOnce()
        {
            Assert.That(CuesAfter(FighterButtons.Palm), Is.EqualTo(new[] { (2, PaperCue.BombFolds) }));
            _fight.Reset();
            WalkUp();
            Press(FighterButtons.Palm);
            while (Oriel.Action == FighterAction.Attack) _fight.Tick(default);
            Assert.That(CuesAfter(FighterButtons.Palm).First(), Is.EqualTo((1, PaperCue.BombPulled)));
        }

        [Test]
        public void TheFinisher_IsHeardStepByStep()
        {
            var cues = CuesAfter(FighterButtons.Special);
            int[] Of(PaperCue wanted) => cues.Where(cue => cue.Cue == wanted).Select(cue => cue.Frame).ToArray();
            Assert.That(Of(PaperCue.CopiesOpen), Is.EqualTo(new[] { 4 }));
            Assert.That(Of(PaperCue.SheetsWrap), Is.EqualTo(new[] { 29, 47, 65, 83, 101 }));
            Assert.That(Of(PaperCue.PacketCloses), Is.EqualTo(new[] { 108 }));
            Assert.That(Of(PaperCue.PacketCracks), Is.EqualTo(new[] { 131, 139, 147 }));
            Assert.That(Of(PaperCue.TargetCrashes), Is.EqualTo(new[] { 180 }));
        }

        /// <summary>They were made for what is seen, so neither may run into the next.</summary>
        [Test]
        public void WhatMustBeOver_IsOver()
        {
            float Ticks(string sound) => Clip(sound).length * CombatClock.TicksPerSecond;
            var release = Oriel.Data.FindMove("paper-bomb").Frames.FirstActiveFrame;
            Assert.That(Ticks("bomb-fold"), Is.LessThan(release - PaperSounds.BombFoldsFrame));
            for (var i = 1; i <= 3; i++) Assert.That(Ticks($"bomb-swell-{i}"), Is.LessThan(14), "The next swell or the burst must stand alone.");
            Assert.That(Ticks("bomb-pull"), Is.LessThanOrEqualTo(Oriel.Data.FindMove("burst").Frames.FirstActiveFrame));
        }

        [Test]
        public void OnlyPaper_LosesTheSoundOfALimb()
        {
            Assert.That(Oriel.Data.Moves.Where(PaperSounds.Covers).Select(move => move.Id), Is.EquivalentTo(new[] { "burst", "paper-blades" }));
            Assert.That(
                Oriel.Data.Moves.Where(PaperSounds.CoversSwing).Select(move => move.Id),
                Is.EquivalentTo(new[] { "paper-bomb", "burst", "paper-blades" }));
        }

        [TestCase("marrow-quill")]
        [TestCase("vesper-lune")]
        [TestCase("tamsin-rook")]
        [TestCase("isolde-kray")]
        [TestCase("bako-thorne")]
        public void NobodyElse_SoundsOfPaper(string fighter)
        {
            _fight = Fight.Duel(Load(fighter), Load(fighter));
            WalkUp();
            Assert.That(PaperSounds.HasPaper(_fight.Fighter.Data), Is.False);
            Assert.That(_fight.Fighter.Data.Moves.Where(move => PaperSounds.CoversSwing(move)), Is.Empty);
            foreach (var press in new[] { FighterButtons.Special, FighterButtons.Palm, FighterButtons.Special | FighterButtons.Down })
                Assert.That(CuesAfter(press), Is.Empty);
        }

        /// <summary>The whole component, with every sound in its place, through all her paper.</summary>
        [Test]
        public void EveryMove_CanBePlayed_AndCostsNoMemory()
        {
            var made = new GameObject("PaperSounds");
            try
            {
                var sounds = Wired(made);
                foreach (var press in new[]
                         { FighterButtons.Heavy, FighterButtons.Palm, FighterButtons.Special | FighterButtons.Down, FighterButtons.Special })
                {
                    _fight.FillPower();
                    Press(press);
                    for (var i = 0; i < 260; i++)
                    {
                        sounds.ShowTick(_fight);
                        _fight.Tick(default);
                    }
                }

                Assert.That(() => sounds.ShowTick(_fight), Is.Not.AllocatingGCMemory());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(made);
            }
        }

        [TestCase("Fight")]
        [TestCase("TrainingRoom")]
        public void EverySound_IsInTheScene_AndStopsWithTheOthers(string scene)
        {
            var opened = EditorSceneManager.OpenScene($"Assets/Threnos/Scenes/{scene}.unity", OpenSceneMode.Additive);
            try
            {
                var found = opened.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PaperSounds>(true)).ToArray();
                Assert.That(found, Has.Length.EqualTo(1));
                var wired = new SerializedObject(found[0]);
                foreach (var (field, sound) in Single)
                    Assert.That(wired.FindProperty(field).objectReferenceValue, Is.SameAs(Clip(sound)), field);
                foreach (var (field, sound, count) in Several)
                {
                    var list = wired.FindProperty(field);
                    Assert.That(list.arraySize, Is.EqualTo(count), field);
                    for (var i = 0; i < count; i++)
                        Assert.That(list.GetArrayElementAtIndex(i).objectReferenceValue, Is.SameAs(Clip($"{sound}-{i + 1}")), field);
                }

                var made = AssetDatabase.FindAssets("oriel- t:AudioClip", new[] { Audio })
                    .Select(guid => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)));
                Assert.That(made.Count(), Is.EqualTo(Single.Length + Several.Sum(several => several.Count)), "No sound is left over.");

                var common = new SerializedObject(
                    opened.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<FightSounds>(true)).Single());
                Assert.That(common.FindProperty("_paper").objectReferenceValue, Is.SameAs(found[0]));
                Assert.That(
                    wired.FindProperty("_source").objectReferenceValue,
                    Is.SameAs(common.FindProperty("_source").objectReferenceValue), "FightSounds.Hush stops only its own source.");
            }
            finally
            {
                EditorSceneManager.CloseScene(opened, true);
            }
        }

        private static PaperSounds Wired(GameObject made)
        {
            var sounds = made.AddComponent<PaperSounds>();
            var fields = new SerializedObject(sounds);
            fields.FindProperty("_source").objectReferenceValue = made.AddComponent<AudioSource>();
            foreach (var (field, sound) in Single) fields.FindProperty(field).objectReferenceValue = Clip(sound);
            foreach (var (field, sound, count) in Several)
            {
                var list = fields.FindProperty(field);
                list.arraySize = count;
                for (var i = 0; i < count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = Clip($"{sound}-{i + 1}");
            }

            fields.ApplyModifiedPropertiesWithoutUndo();
            return sounds;
        }

        private static FighterData Load(string id) => FighterFile.Parse(
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{id}.json").text);

        private static AudioClip Clip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Audio}/oriel-{name}.wav");
            Assert.That(clip, Is.Not.Null, name);
            return clip;
        }

        private void WalkUp()
        {
            for (var i = 0; i < 200 && _fight.Distance > Near; i++) _fight.Tick(new FighterInput(FighterButtons.Forward, None));
            for (var i = 0; i < 26; i++) _fight.Tick(default);
        }

        private void Press(FighterButtons press) => _fight.Tick(new FighterInput(press, press & FighterButtons.Attacks));

        /// <summary>Presses once with full power, and lists what can be heard until the move is over, with its frame.</summary>
        private List<(int Frame, PaperCue Cue)> CuesAfter(FighterButtons press)
        {
            _fight.FillPower();
            var cues = new List<(int, PaperCue)>();
            Press(press);
            for (var i = 0; i < 400; i++)
            {
                var cue = PaperSounds.CueOf(Oriel);
                if (_fight.HasAdvanced && cue != PaperCue.None) cues.Add((Oriel.Frame, cue));
                _fight.Tick(default);
            }

            return cues;
        }
    }
}
