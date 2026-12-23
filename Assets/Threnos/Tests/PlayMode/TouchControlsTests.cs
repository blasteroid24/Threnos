using System.Collections;
using System.Linq;
using NUnit.Framework;
using Threnos.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Threnos.Tests
{
    /// <summary>Plays the real scene with fingers on a touch screen.</summary>
    public sealed class TouchControlsTests
    {
        /// <summary>48 dp on a phone that is 360 dp high, where the screen is 1080 units high.</summary>
        private const float SmallestTarget = 144f;
        private const int Thumb = 1;
        private const int Finger = 2;

        private Touchscreen _screen;
        private VisualElement _hud;
        private bool _devTools;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        [UnitySetUp]
        public IEnumerator OpenTheRoom()
        {
            _devTools = DevTools.AreOn;
            DevTools.AreOn = true;

            // Without a focused window, as in tools/test.sh, the Input System would ignore the touches.
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            _screen = InputSystem.AddDevice<Touchscreen>();
            yield return SceneManager.LoadSceneAsync("TrainingRoom");
            for (var i = 0; i < 3; i++) yield return null;
            _hud = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
        }

        [TearDown]
        public void RestoreInput()
        {
            if (_screen.added) InputSystem.RemoveDevice(_screen);
            DevTools.AreOn = _devTools;
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        [UnityTest]
        public IEnumerator WalkingInWithTheStick_AndTappingHeavy_LandsTheKick()
        {
            yield return WalkIn();
            Send(Finger, TouchPhase.Began, On("touch-heavy"));
            yield return null;
            Send(Finger, TouchPhase.Ended, On("touch-heavy"));
            yield return new WaitForSecondsRealtime(1f);

            Assert.That(Text("hit-move"), Is.EqualTo("Spinning back kick"));
            Assert.That(Text("hit-frame"), Is.EqualTo("19"));
        }

        [UnityTest]
        public IEnumerator StickDownAndHeavy_IsTheLowKick()
        {
            yield return WalkIn();
            Send(Thumb, TouchPhase.Began, On("stick"));
            Send(Thumb, TouchPhase.Moved, On("stick") + Vector2.down * PushDistance());
            Send(Finger, TouchPhase.Began, On("touch-heavy"));
            yield return new WaitForSecondsRealtime(1f);

            Assert.That(Text("hit-move"), Is.EqualTo("Low kick"));
        }

        [UnityTest]
        public IEnumerator ATapThatStartsAndEndsInOneFrame_StillPunches()
        {
            yield return WalkIn();
            Send(Finger, TouchPhase.Began, On("touch-light"));
            Send(Finger, TouchPhase.Ended, On("touch-light"));
            yield return new WaitForSecondsRealtime(0.5f);

            Assert.That(Text("hit-move"), Is.EqualTo("Jab"));
        }

        [UnityTest]
        public IEnumerator FillPower_LightsTheSpecials_AndTheyWork()
        {
            yield return WalkIn();
            yield return Tap("touch-fill-power");
            Assert.That(Text("power-value"), Is.EqualTo("100"));
            Assert.That(_hud.Query(className: "touch-button--ready").ToList(), Has.Count.EqualTo(3));

            yield return Tap("touch-special-1");
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(Text("hit-move"), Is.EqualTo("Needle Step"));

            yield return Tap("touch-reset");
            Assert.That(Text("power-value"), Is.EqualTo("0"));
            Assert.That(_hud.Query(className: "touch-button--ready").ToList(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator TheButtons_ShowOnlyOnATouchScreen()
        {
            Assert.That(_hud.Q("touch-controls").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));

            InputSystem.RemoveDevice(_screen);
            yield return null;
            yield return null;
            Assert.That(_hud.Q("touch-controls").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        }

        [UnityTest]
        public IEnumerator EveryButton_IsBigEnough_OnTheScreen_AndClearOfTheOthers()
        {
            yield return null;
            var area = _hud.Q("safe-area").worldBound;
            var buttons = _hud.Query(className: "touch-button").ToList();
            Assert.That(buttons, Has.Count.EqualTo(11));

            foreach (var button in buttons)
            {
                var bound = button.worldBound;
                Assert.That(Mathf.Min(bound.width, bound.height), Is.GreaterThanOrEqualTo(SmallestTarget), button.name);
                Assert.That(bound.xMin, Is.GreaterThan(area.xMin), button.name);
                Assert.That(bound.yMin, Is.GreaterThan(area.yMin), button.name);
                Assert.That(bound.xMax, Is.LessThan(area.xMax), button.name);
                Assert.That(bound.yMax, Is.LessThan(area.yMax), button.name);

                foreach (var other in buttons.Where(other => other != button))
                {
                    var gap = Vector2.Distance(bound.center, other.worldBound.center) -
                        (bound.width + other.worldBound.width) * 0.5f;
                    Assert.That(gap, Is.GreaterThan(0f), $"{button.name} and {other.name}");
                }
            }
        }

        [UnityTest]
        public IEnumerator NoWord_IsBrokenAcrossLines()
        {
            yield return null;
            foreach (var label in _hud.Query<Label>(className: "touch-button").ToList())
            {
                foreach (var word in label.text.Split(' ', '\n'))
                {
                    var size = label.MeasureTextSize(
                        word, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                    Assert.That(size.x, Is.LessThan(label.contentRect.width), $"{word} on {label.name}");
                }
            }
        }

        private IEnumerator WalkIn()
        {
            Send(Thumb, TouchPhase.Began, On("stick"));
            Send(Thumb, TouchPhase.Moved, On("stick") + Vector2.right * PushDistance());
            yield return new WaitForSecondsRealtime(0.4f);
            Send(Thumb, TouchPhase.Ended, On("stick"));
            yield return null;
            yield return null;
        }

        private IEnumerator Tap(string button)
        {
            Send(Finger, TouchPhase.Began, On(button));
            yield return null;
            Send(Finger, TouchPhase.Ended, On(button));
            yield return null;
        }

        private void Send(int id, TouchPhase phase, Vector2 at) =>
            InputSystem.QueueStateEvent(_screen, new TouchState { touchId = id, phase = phase, position = at });

        /// <summary>The middle of an element, in screen pixels from the bottom left.</summary>
        private Vector2 On(string name)
        {
            var element = _hud.Q(name);
            var panel = element.parent.LocalToWorld(element.layout.center);
            var pixelsPerUnit = Screen.height / _hud.panel.visualTree.layout.height;
            return new Vector2(panel.x * pixelsPerUnit, Screen.height - panel.y * pixelsPerUnit);
        }

        private float PushDistance() =>
            _hud.Q("stick").layout.width * 0.45f * Screen.height / _hud.panel.visualTree.layout.height;

        private string Text(string label) => _hud.Q<Label>(label).text;
    }
}
