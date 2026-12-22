using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Threnos.Tests
{
    /// <summary>Plays the real scene with real key presses, to catch broken references and wiring.</summary>
    public sealed class TrainingRoomTests
    {
        private Keyboard _keyboard;
        private VisualElement _hud;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        [UnitySetUp]
        public IEnumerator OpenTheRoom()
        {
            // Without a focused window, as in tools/test.sh, the Input System would ignore the keyboard.
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync("TrainingRoom");
            yield return null;
            _hud = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
        }

        [TearDown]
        public void RestoreInput()
        {
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        [UnityTest]
        public IEnumerator WalkingInAndKicking_DamagesTheDummyAndFillsPower()
        {
            Hold(Key.D);
            yield return new WaitForSecondsRealtime(0.4f);
            Hold();
            yield return null;

            Hold(Key.K);
            yield return null;
            Hold();
            yield return new WaitForSecondsRealtime(1f);

            Assert.That(Text("hit-move"), Is.EqualTo("Spinning back kick"));
            Assert.That(Text("hit-frame"), Is.EqualTo("19"));
            Assert.That(Text("total-damage"), Is.EqualTo("20"));
            Assert.That(Text("power-value"), Is.EqualTo("12"));
        }

        [UnityTest]
        public IEnumerator TestKeys_ChangeTheBars_AndResetRestoresThem()
        {
            yield return Tap(Key.Digit1);
            yield return Tap(Key.Digit2);
            Assert.That(Text("power-value"), Is.EqualTo("100"));
            Assert.That(Text("health-value"), Is.EqualTo("180"));
            Assert.That(_hud.Query(className: "special--ready").ToList(), Has.Count.EqualTo(3));

            yield return Tap(Key.R);
            Assert.That(Text("power-value"), Is.EqualTo("0"));
            Assert.That(Text("health-value"), Is.EqualTo("200"));
            Assert.That(_hud.Query(className: "special--ready").ToList(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator LastChord_PlaysToItsEnd_AndTheHudComesBack()
        {
            Hold(Key.D);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Tap(Key.Digit1);
            yield return Tap(Key.C);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(_hud.Q("safe-area").ClassListContains("safe-area--hidden"), Is.True);

            yield return new WaitForSecondsRealtime(3f);
            Assert.That(Text("total-damage"), Is.EqualTo("60"));
            Assert.That(Text("power-value"), Is.EqualTo("0"));
            Assert.That(_hud.Q("safe-area").ClassListContains("safe-area--hidden"), Is.False);
        }

        private IEnumerator Tap(Key key)
        {
            Hold(key);
            yield return null;
            Hold();
            yield return null;
        }

        private void Hold(params Key[] keys) => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));

        private string Text(string label) => _hud.Q<Label>(label).text;
    }
}
