using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Threnos.Tests
{
    /// <summary>The computer can play every fighter, against every fighter.</summary>
    public sealed class OpponentPlayTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const int Isolde = 3;
        private const int Bako = 4;
        private const int TicksPerFrame = 40;

        private static readonly string[] Bodies = { "Marrow", "Vesper", "Tamsin", "Isolde", "Bako", "Oriel" };
        private static readonly string[] Names = { "MARROW QUILL", "VESPER LUNE", "TAMSIN ROOK", "ISOLDE KRAY", "BAKO THORNE", "ORIEL DACE" };

        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
        private Keyboard _keyboard;
        private KeptSettings _settings;
        private GameScreens _screens;
        private TrainingRoom _room;
        private VisualElement _panel;

        [SetUp]
        public void AddAKeyboard()
        {
            // A test runs without the window in front.
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _settings = new KeptSettings(knowsControls: true);
        }

        [TearDown]
        public void PutBack()
        {
            _settings.PutBack();
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        [UnityTest]
        public IEnumerator Everybody_CanStandOnTheOtherSide_UnderTheirOwnName([Values(0, 1, 2, 3, 4, 5)] int opponent)
        {
            yield return Arena.OpenFight(_keyboard, opponent);
            Find();
            Assert.That(_room.OpponentView.name, Is.EqualTo(opponent == 0 ? "Opponent" : Bodies[opponent]));
            Assert.That(_room.Fight.Opponent.Data.Id, Is.EqualTo(FighterFile.Parse(_room.Fighters[opponent].File.text).Id));
            Assert.That(_panel.Q<Label>("opponent-name").text, Is.EqualTo(Names[opponent]));
        }

        /// <summary>A whole match for every pair would take an hour. Here each fighter is on both sides, against somebody and against themselves.</summary>
        [UnityTest]
        public IEnumerator AWholeMatch_IsShownWithoutAFault([Values(0, 1, 2, 3, 4, 5)] int own, [Values(0, 1, 3)] int further)
        {
            yield return Arena.OpenMenu(_keyboard);
            Find();
            var opponent = (own + further) % Bodies.Length;
            _room.Choose(own);
            _room.CallOpponent(opponent);
            while (_room.IsWaiting) yield return null;
            _room.LetOpponentIn();
            _room.Begin(asPractice: false);
            _room.enabled = false;
            var hands = new OpponentMind(_room.MindOf(own), own + 1);
            var round = 0;
            for (var tick = 0; _room.Match.Phase != MatchPhase.MatchOver; tick++)
            {
                Assert.That(tick, Is.LessThan(40000), "It never ended.");
                var match = _room.Match;
                if (match.Round != round) hands.Forget(match.Fight.Fighter);
                round = match.Round;
                match.Tick(match.Phase == MatchPhase.Fighting ? hands.Decide(match.Fight.Fighter) : default);
                _room.ShowTick();
                if (tick % TicksPerFrame == 0) yield return null;
            }

            _room.StandBy();
            yield return null;
        }

        [UnityTest]
        public IEnumerator TwoOfTheSame_LookDifferent_AndTheResultSaysYou()
        {
            yield return LoseWithBako(Bako);
            Assert.That((_room.FighterView.name, _room.OpponentView.name), Is.EqualTo(("Bako", "BakoSecond")));
            Assert.That(_panel.Q<Label>("result-title").text, Is.EqualTo("YOU LOSE"));
        }

        [UnityTest]
        public IEnumerator TwoWhoAreNotTheSame_LookAsAlways_AndTheResultNamesTheWinner()
        {
            yield return LoseWithBako(Isolde);
            Assert.That((_room.FighterView.name, _room.OpponentView.name), Is.EqualTo(("Bako", "Isolde")));
            Assert.That(_panel.Q<Label>("result-title").text, Is.EqualTo("ISOLDE KRAY WINS"));
            Assert.That(_panel.Q<Label>("result-other").text, Is.EqualTo("ISOLDE KRAY"));
        }

        private IEnumerator LoseWithBako(int opponent)
        {
            yield return Arena.OpenMenu(_keyboard, opponent);
            Find();
            _room.Choose(Bako);
            yield return Arena.Press(_keyboard, Key.Enter);
            yield return Arena.Until(GameScreen.Fight);
            _room.Match.OpponentRests = true;
            for (var round = 0; round < Match.RoundsToWin; round++)
            {
                while (_room.Match.Phase != MatchPhase.Fighting) yield return null;
                _room.Fight.HurtFighter(1000);
                while (_room.Match.Phase == MatchPhase.Fighting) yield return null;
            }

            yield return Arena.Until(GameScreen.Result);
        }

        [UnityTest]
        public IEnumerator EveryMatchFromTheMenu_HasItsOwnOpponent_AndARematchKeepsThem()
        {
            yield return Arena.OpenMenu(_keyboard);
            Find();
            var next = new Queue<int>(new[] { 2, 5 });
            _screens.NextOpponent = next.Dequeue;
            yield return Arena.Press(_keyboard, Key.Enter);
            yield return Arena.Until(GameScreen.Fight);
            Assert.That(_room.OpponentView.name, Is.EqualTo("Tamsin"));
            Press("pause-button");
            Press("restart");
            yield return Arena.Until(GameScreen.Fight);
            Assert.That((_room.OpponentView.name, next.Count), Is.EqualTo(("Tamsin", 1)));

            Press("pause-button");
            Press("quit");
            yield return Arena.Until(GameScreen.Menu);
            yield return new WaitForSecondsRealtime(1f);
            yield return Arena.Press(_keyboard, Key.Enter);
            yield return Arena.Until(GameScreen.Fight);
            Assert.That(_room.OpponentView.name, Is.EqualTo("Oriel"));
            Assert.That(_room.FighterView.name, Is.EqualTo("Marrow"));
        }

        /// <summary>The fighter behind the menu turns around and goes on breathing. Nobody may see that there is a new fight.</summary>
        [UnityTest]
        public IEnumerator WhenTheOpponentIsCalled_TheFighterInTheMenuDoesNotJump()
        {
            yield return Arena.OpenMenu(_keyboard);
            Find();
            var bones = _room.FighterView.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(part => part.bones).Distinct().ToArray();
            var usual = 0f;
            var before = Places();
            for (var i = 0; i < 60; i++)
            {
                yield return null;
                usual = Mathf.Max(usual, Moved());
            }

            _room.CallOpponent(Isolde);
            for (var i = 0; i < 20; i++)
            {
                Assert.That(Moved(), Is.LessThan(usual * 2f + 0.002f));
                yield return null;
            }

            Vector3[] Places() => bones.Select(bone => bone.position).ToArray();

            float Moved()
            {
                var now = Places();
                var most = now.Select((place, i) => Vector3.Distance(place, before[i])).Max();
                before = now;
                return most;
            }
        }

        /// <summary>The camera goes up for a leap and for a rock overhead, whoever does it.</summary>
        [UnityTest]
        public IEnumerator TheCamera_MakesRoomForTheOpponentToo(
            [Values(Isolde, Bako)] int fighter, [Values(FighterButtons.Down, FighterButtons.Forward)] FighterButtons direction)
        {
            yield return Arena.OpenMenu(_keyboard);
            Find();
            _room.Choose(fighter);
            _room.CallOpponent(fighter);
            while (_room.IsWaiting) yield return null;
            _room.LetOpponentIn();
            _room.Begin(asPractice: false);
            _room.enabled = false;
            var camera = Object.FindAnyObjectByType<SideCamera>();
            var data = _room.Fight.Fighter.Data;
            var own = HighestFor(isOpponent: false);
            var theirs = HighestFor(isOpponent: true);
            Assert.That(theirs, Is.EqualTo(own).Within(0.02f));
            _room.StandBy();
            yield return null;

            float HighestFor(bool isOpponent)
            {
                var match = new Match(data, data);
                Set(nameof(TrainingRoom.Match), match);
                Set(nameof(TrainingRoom.Fight), match.Fight);
                while (match.Phase != MatchPhase.Fighting) Tick(default, default);
                match.Fight.FillPowerOfBoth();
                camera.SnapTo(match.Fight);
                var press = new FighterInput(direction | FighterButtons.Special, FighterButtons.Special);
                Tick(isOpponent ? default : press, isOpponent ? press : default);
                Assert.That((isOpponent ? match.Fight.Opponent : match.Fight.Fighter).Move, Is.Not.Null);
                var highest = 0f;
                for (var i = 0; i < 90; i++)
                {
                    Tick(default, default);
                    highest = Mathf.Max(highest, camera.Camera.transform.position.y);
                }

                return highest;

                void Tick(FighterInput one, FighterInput two)
                {
                    match.Tick(one, two);
                    _room.ShowTick();
                    camera.Follow(match.Fight, 1f / 60f);
                }
            }
        }

        private void Set(string property, object value) => typeof(TrainingRoom).GetProperty(property, Hidden).SetValue(_room, value);

        private void Press(string button) => typeof(GameScreens).GetMethod("Press", Hidden).Invoke(_screens, new object[] { button });

        private void Find()
        {
            _screens = Object.FindAnyObjectByType<GameScreens>();
            _room = Object.FindAnyObjectByType<TrainingRoom>();
            _panel = Object.FindAnyObjectByType<UIDocument>().rootVisualElement.panel.visualTree;
        }
    }
}
