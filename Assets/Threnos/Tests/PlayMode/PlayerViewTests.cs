using System.Collections;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Threnos.Tests
{
    /// <summary>Plays the arena with the dev tools off, which is what a player gets.</summary>
    public sealed class PlayerViewTests
    {
        private Keyboard _keyboard;
        private Touchscreen _screen;
        private VisualElement _hud;
        private bool _devTools;
        private KeptSettings _settings;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        [UnitySetUp]
        public IEnumerator OpenTheArena()
        {
            _devTools = DevTools.AreOn;
            DevTools.AreOn = false;

            // Without a focused window, as in tools/test.sh, the Input System would ignore the keyboard.
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            _keyboard = InputSystem.AddDevice<Keyboard>();
            _screen = InputSystem.AddDevice<Touchscreen>();
            _settings = new KeptSettings(knowsControls: true);
            yield return Arena.OpenFight(_keyboard);
            _hud = Object.FindAnyObjectByType<TrainingHud>().Root;
            var room = Object.FindAnyObjectByType<TrainingRoom>();
            room.Match.OpponentRests = true;
            while (room.Match.Phase == MatchPhase.Intro) yield return null;
        }

        [TearDown]
        public void RestoreInput()
        {
            DevTools.AreOn = _devTools;
            _settings.PutBack();
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_screen);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        [Test]
        public void NothingForTestingIsOnTheScreen_ButTheFightButtonsAre()
        {
            Assert.That(_hud.Query(className: "dev-only").ToList(), Is.Empty);
            Assert.That(_hud.Q("touch-reset"), Is.Null);
            Assert.That(_hud.Q("touch-fill-power"), Is.Null);
            Assert.That(_hud.Q("touch-slow-motion"), Is.Null);
            Assert.That(_hud.Q("touch-show-boxes"), Is.Null);
            Assert.That(_hud.Q("frames-per-second"), Is.Null);
            Assert.That(_hud.Query(className: "panel").ToList(), Is.Empty);
            Assert.That(_hud.Query(className: "touch-button").ToList(), Has.Count.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator TestKeys_DoNothing_EvenThoughABuildSwitchesEveryKeyOn()
        {
            // The Input System does this by itself when a build starts, for the project's own actions.
            InputSystem.actions.Enable();
            yield return SpendAllPower();
            yield return Tap(Key.Digit1);
            yield return Tap(Key.Digit2);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(Bar("fighter-power").Value, Is.LessThan(0.08f));
            Assert.That(Bar("fighter-health").Value, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator AKick_LowersTheOpponentsBar_AndFillsPower()
        {
            yield return SpendAllPower();
            var before = Bar("fighter-power").Value;
            Hold(Key.D);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Tap(Key.K);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.That(Bar("opponent-health").Value, Is.EqualTo(280 / 300f).Within(0.001f));
            Assert.That(Bar("opponent-health").TrailValue, Is.GreaterThan(280 / 300f));
            Assert.That(Bar("fighter-power").Value - before, Is.EqualTo(0.14f).Within(0.025f));
            Assert.That(Bar("fighter-health").Value, Is.EqualTo(1f));

            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(Bar("opponent-health").TrailValue, Is.EqualTo(280 / 300f).Within(0.001f));
        }

        /// <summary>Last Chord misses from the starting distance, and its cost is still paid.</summary>
        private IEnumerator SpendAllPower()
        {
            yield return Tap(Key.I);
            yield return new WaitForSecondsRealtime(1f);
        }

        private FightBar Bar(string name) => _hud.Q<FightBar>(name);

        private IEnumerator Tap(Key key)
        {
            Hold(key);
            yield return null;
            Hold();
            yield return null;
        }

        private void Hold(params Key[] keys) => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
    }
}
