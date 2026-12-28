using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace Threnos.Tests
{
    /// <summary>When Vesper's moon can be heard. How it sounds is for ears.</summary>
    public sealed class MoonSoundsTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const string Prefab = "Assets/Threnos/Prefabs/Vesper.prefab";
        private const int Near = 950;

        /// <summary>The picture stands still for this long on the burst, and the clock goes on.</summary>
        private const int FreezeOfTheBurst = 14;

        private static readonly (string Field, string Sound)[] Single =
        {
            ("_store", "vesper-store"), ("_lost", "vesper-lost"), ("_catch", "vesper-catch"), ("_groundToll", "vesper-ground-toll"),
            ("_drawn", "vesper-draw"), ("_answerFaint", "vesper-answer-faint"), ("_answerFull", "vesper-answer-full"),
            ("_moonRises", "vesper-moon-rises"), ("_moonCracks", "vesper-moon-cracks"), ("_moonSplits", "vesper-moon-splits"),
            ("_lightReturns", "vesper-light-returns"), ("_moonFalls", "vesper-moon-falls"), ("_moonBursts", "vesper-moonburst"),
            ("_piecesRain", "vesper-moon-rain"), ("_lastPiece", "vesper-last-piece")
        };

        private static readonly (string Field, string Sound, int Count)[] Several =
        {
            ("_swings", "whoosh-heavy", 3), ("_blows", "vesper-blow", 5)
        };

        private Fight _fight;

        private FighterState Vesper => _fight.Fighter;

        [SetUp]
        public void SetUp()
        {
            _fight = Fight.Duel(Load("vesper-lune"), Load("marrow-quill"));
            WalkUp();
        }

        [Test]
        public void TheFinisher_IsHeardStepByStep()
        {
            _fight.FillPower();
            Assert.That(CuesAfter(FighterButtons.Special), Is.EqualTo(new[]
            {
                (18, MoonCue.MoonRises), (54, MoonCue.Swing), (82, MoonCue.Swing), (110, MoonCue.Swing), (138, MoonCue.Swing),
                (158, MoonCue.MoonCracks), (204, MoonCue.LightReturns), (256, MoonCue.MoonFalls), (290, MoonCue.PiecesRain),
                (356, MoonCue.LastPiece)
            }));
        }

        [TestCase(FighterButtons.Light, false)]
        [TestCase(FighterButtons.Heavy, true)]
        public void TheAnswer_IsDrawnOut_AndSoundsAsHeavyAsItLooks(FighterButtons guarded, bool isHeavy)
        {
            Store(guarded);
            Press(FighterButtons.Palm);
            Assert.That(Vesper.Move.Id, Is.EqualTo("answer"));
            Assert.That(FighterView.IsHeavy(Vesper), Is.EqualTo(isHeavy));
            Assert.That(CuesFromHere(), Is.EqualTo(new[] { (4, MoonCue.AnswerDrawn), (16, MoonCue.AnswerGoes) }));
        }

        [Test]
        public void OnlyTheAnswer_LosesTheSoundOfALimb() =>
            Assert.That(Vesper.Data.Moves.Where(MoonSounds.Covers).Select(move => move.Id), Is.EqualTo(new[] { "answer" }));

        /// <summary>They lie there with the burst. A fall that is heard after the freeze would be a second one.</summary>
        [Test]
        public void TheMoon_IsTheirFall()
        {
            _fight.FillPower();
            Press(FighterButtons.Special);
            for (var i = 0; i < 400 && _fight.Opponent.Action != FighterAction.Down; i++) _fight.Tick(default);
            Assert.That(MoonSounds.CoversFall(_fight.Opponent), Is.True);
        }

        [Test]
        public void AnyOtherFall_IsHeard()
        {
            Press(FighterButtons.Down | FighterButtons.Palm);
            for (var i = 0; i < 40 && _fight.Opponent.Action != FighterAction.Down; i++) _fight.Tick(default);
            Assert.That(_fight.Opponent.Action, Is.EqualTo(FighterAction.Down));
            Assert.That(MoonSounds.CoversFall(_fight.Opponent), Is.False);
        }

        /// <summary>They were made for what is seen, so none may run into what comes after it.</summary>
        [Test]
        public void WhatMustBeOver_IsOver()
        {
            Assert.That(Ticks("vesper-draw"), Is.LessThanOrEqualTo(MoonSounds.DrawnTicks + 0.1f));
            Assert.That(Ticks("vesper-moon-rises"), Is.LessThanOrEqualTo(Vesper.Data.Finisher.FirstStrike - Moonfall.LightLeaves + 0.1f));
            Assert.That(
                Ticks("vesper-moon-splits"),
                Is.LessThanOrEqualTo(Moonfall.LightIsBack - MoonSounds.LightReturnsTicks - Vesper.Data.Finisher.LastStrike + 0.1f));
            Assert.That(Ticks("vesper-light-returns"), Is.LessThanOrEqualTo(MoonSounds.LightReturnsTicks + 0.1f), "His face is seen in silence.");
            Assert.That(Ticks("vesper-moon-falls"), Is.LessThanOrEqualTo(MoonfallShots.Burst - MoonfallShots.Fall + 0.1f));
            Assert.That(
                Ticks("vesper-last-piece"), Is.LessThan(MoonfallShots.End - Moonfall.LastPieceIsCaught + FreezeOfTheBurst));
        }

        [TestCase("marrow-quill")]
        [TestCase("tamsin-rook")]
        [TestCase("isolde-kray")]
        [TestCase("bako-thorne")]
        [TestCase("oriel-dace")]
        public void NobodyElse_SoundsOfTheMoon(string fighter)
        {
            var data = Load(fighter);
            Assert.That(MoonSounds.HasMoon(data), Is.False);
            Assert.That(data.Moves.Where(MoonSounds.Covers), Is.Empty);
        }

        [Test]
        public void EverySound_IsOnTheFighter_AndPlaysLikeTheOthers()
        {
            var figure = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            var wired = new SerializedObject(figure.GetComponent<MoonSounds>());
            foreach (var (field, sound) in Single)
                Assert.That(wired.FindProperty(field).objectReferenceValue, Is.SameAs(Clip(sound)), field);
            foreach (var (field, sound, count) in Several)
            {
                var list = wired.FindProperty(field);
                Assert.That(list.arraySize, Is.EqualTo(count), field);
                for (var i = 0; i < count; i++)
                    Assert.That(list.GetArrayElementAtIndex(i).objectReferenceValue, Is.SameAs(Clip($"{sound}-{i + 1}")), field);
            }

            var hum = (AudioSource)wired.FindProperty("_humSource").objectReferenceValue;
            Assert.That((hum.clip.name, hum.playOnAwake, hum.loop, hum.spatialBlend, hum.volume), Is.EqualTo(("vesper-hum", false, true, 0f, 0f)));
            var source = (AudioSource)wired.FindProperty("_source").objectReferenceValue;
            Assert.That((source.playOnAwake, source.loop, source.spatialBlend, source.volume), Is.EqualTo((false, false, 0f, 1f)));
        }

        /// <summary>The whole component through all of the finisher and an answer.</summary>
        [Test]
        public void EverySound_CanBePlayed_AndCostsNoMemory()
        {
            var figure = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            try
            {
                var sounds = figure.GetComponent<MoonSounds>();
                Store(FighterButtons.Heavy);
                foreach (var press in new[] { FighterButtons.Palm, FighterButtons.Special })
                {
                    for (var i = 0; i < 90; i++) _fight.Tick(default);
                    WalkUp();
                    _fight.FillPower();
                    Press(press);
                    for (var i = 0; i < 460; i++)
                    {
                        sounds.ShowTick(_fight, Vesper);
                        _fight.Tick(default);
                    }
                }

                Assert.That(() => sounds.ShowTick(_fight, Vesper), Is.Not.AllocatingGCMemory());
            }
            finally
            {
                Object.DestroyImmediate(figure);
            }
        }

        private static float Ticks(string sound) => Clip(sound).length * CombatClock.TicksPerSecond;

        private static FighterData Load(string id) => FighterFile.Parse(
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{id}.json").text);

        private static AudioClip Clip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Threnos/Audio/{name}.wav");
            Assert.That(clip, Is.Not.Null, name);
            return clip;
        }

        private void WalkUp()
        {
            for (var i = 0; i < 200 && _fight.Distance > Near; i++) _fight.Tick(new FighterInput(FighterButtons.Forward, None));
            for (var i = 0; i < 26; i++) _fight.Tick(default);
        }

        /// <summary>He guards one strike of the opponent and waits until both stand again.</summary>
        private void Store(FighterButtons strike)
        {
            for (var i = 0; i < 60 && Vesper.Stored == 0; i++)
                _fight.Tick(new FighterInput(FighterButtons.Back, None), i == 0 ? new FighterInput(strike, strike) : default);
            Assert.That(Vesper.Stored, Is.Positive);
            for (var i = 0; i < 50; i++) _fight.Tick(default);
        }

        private void Press(FighterButtons press) => _fight.Tick(new FighterInput(press, press & FighterButtons.Attacks));

        private List<(int Frame, MoonCue Cue)> CuesAfter(FighterButtons press)
        {
            Press(press);
            return CuesFromHere();
        }

        /// <summary>What can be heard until the move is over, with its frame.</summary>
        private List<(int Frame, MoonCue Cue)> CuesFromHere()
        {
            var cues = new List<(int, MoonCue)>();
            for (var i = 0; i < 480; i++)
            {
                var cue = MoonSounds.CueOf(Vesper);
                if (_fight.HasAdvanced && cue != MoonCue.None) cues.Add((Vesper.Frame, cue));
                _fight.Tick(default);
            }

            return cues;
        }
    }
}
