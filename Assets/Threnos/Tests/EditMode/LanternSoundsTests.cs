using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>When Tamsin's lantern can be heard. How it sounds is for ears.</summary>
    public sealed class LanternSoundsTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const string Audio = "Assets/Threnos/Audio/tamsin-";

        private Fight _fight;

        [SetUp]
        public void SetUp() => _fight = Fight.Duel(Load("tamsin-rook"), Load("marrow-quill"));

        [Test]
        public void ACastThatMisses_LeavesTheHand_AndComesHome()
        {
            StepOutOfReach();
            Assert.That(
                CuesAfter(FighterButtons.Palm),
                Is.EqualTo(new[] { (16, LanternCue.Cast), (27, LanternCue.ComesHome) }));
        }

        [Test]
        public void ACastThatHits_DoesNotSoundOfAMiss() =>
            Assert.That(CuesAfter(FighterButtons.Palm), Is.EqualTo(new[] { (16, LanternCue.Cast) }));

        [Test]
        public void TheLash_TheFireAndTheHaul_AreHeardOnTheWayToTheirHit()
        {
            Assert.That(CuesAfter(FighterButtons.Palm | FighterButtons.Down), Is.EqualTo(new[] { (6, LanternCue.Lash) }));
            Assert.That(CuesAfter(FighterButtons.Special | FighterButtons.Down), Is.EqualTo(new[] { (11, LanternCue.Breath) }));
            Assert.That(CuesAfter(FighterButtons.Special | FighterButtons.Forward), Is.EqualTo(new[] { (11, LanternCue.Cast) }));
        }

        [Test]
        public void EveryLampHome_SwingsFourTimes_WindsTheChain_AndIsSilentUntilTheFlamesFly()
        {
            while (_fight.Distance > 1000) _fight.Tick(new FighterInput(FighterButtons.Forward, None));
            var cues = CuesAfter(FighterButtons.Special);
            Assert.That(cues, Is.EqualTo(new[]
            {
                (6, LanternCue.Swing),
                (15, LanternCue.Swing), (39, LanternCue.Swing), (63, LanternCue.Swing), (87, LanternCue.Swing),
                (104, LanternCue.Wind), (147, LanternCue.Rush)
            }));
        }

        [TestCase("marrow-quill")]
        [TestCase("vesper-lune")]
        public void NobodyElse_SoundsOfALantern(string fighter)
        {
            _fight = Fight.Duel(Load(fighter), Load(fighter));
            Assert.That(_fight.Fighter.Data.Moves.Where(move => LanternSounds.Covers(_fight.Fighter, move)), Is.Empty);
            while (_fight.Distance > 1000) _fight.Tick(new FighterInput(FighterButtons.Forward, None));
            Assert.That(CuesAfter(FighterButtons.Special), Is.Empty);
        }

        /// <summary>These were made to end on a certain tick.</summary>
        [Test]
        public void TheRush_LastsAsLongAsTheFlamesFly() =>
            Assert.That(Clip("rush").length * CombatClock.TicksPerSecond, Is.EqualTo(LanternFire.RushTicks).Within(1f));

        [TestCase("Fight")]
        [TestCase("TrainingRoom")]
        public void EverySound_IsInTheScene(string scene)
        {
            var opened = EditorSceneManager.OpenScene($"Assets/Threnos/Scenes/{scene}.unity", OpenSceneMode.Additive);
            try
            {
                var sounds = opened.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<LanternSounds>(true)).Single();
                var used = new List<string>();
                var field = new SerializedObject(sounds).GetIterator();
                while (field.Next(true))
                {
                    if (field.propertyType != SerializedPropertyType.ObjectReference || !field.propertyPath.StartsWith("_")) continue;

                    Assert.That(field.objectReferenceValue, Is.Not.Null, field.propertyPath);
                    if (field.objectReferenceValue is AudioClip clip) used.Add(clip.name);
                }

                var made = AssetDatabase.FindAssets("tamsin- t:AudioClip", new[] { "Assets/Threnos/Audio" })
                    .Select(guid => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)));
                Assert.That(used, Is.EquivalentTo(made));
            }
            finally
            {
                EditorSceneManager.CloseScene(opened, true);
            }
        }

        private static FighterData Load(string id) => FighterFile.Parse(
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{id}.json").text);

        private static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Audio}{name}.wav");

        private void StepOutOfReach()
        {
            for (var i = 0; i < 60; i++) _fight.Tick(new FighterInput(FighterButtons.Back, None));
        }

        /// <summary>Presses once with full power, and lists what can be heard until the move is over, with its frame.</summary>
        private List<(int, LanternCue)> CuesAfter(FighterButtons buttons)
        {
            _fight.FillPower();
            _fight.Tick(new FighterInput(buttons, buttons & FighterButtons.Attacks));
            var cues = new List<(int, LanternCue)>();
            do
            {
                var cue = LanternSounds.CueOf(_fight.Fighter);
                if (_fight.HasAdvanced && cue != LanternCue.None) cues.Add((_fight.Fighter.Frame, cue));
                _fight.Tick(new FighterInput(None, None));
            }
            while (_fight.Fighter.Action is FighterAction.Attack or FighterAction.Finisher);

            for (var i = 0; i < 90; i++) _fight.Tick(new FighterInput(None, None));
            return cues;
        }
    }
}
