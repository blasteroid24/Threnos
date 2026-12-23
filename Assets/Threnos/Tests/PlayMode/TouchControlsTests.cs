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

        /// <summary>A short wide phone, an older phone and a tablet.</summary>
        private static readonly Vector2Int[] Shapes = { new(2400, 1080), new(1920, 1080), new(1440, 1080) };
        private static readonly string[] Actions = { "touch-light", "touch-heavy", "touch-palm", "touch-guard" };
        private static readonly string[] Specials = { "touch-special-1", "touch-special-2", "touch-special-3" };

        private PanelSettings _panel;
        private RenderTexture _picture;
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
            if (_picture != null)
            {
                _panel.targetTexture = null;
                Object.Destroy(_picture);
            }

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
        public IEnumerator EveryButton_IsBigEnough_OnTheScreen_AndClearOfTheOthers(
            [ValueSource(nameof(Shapes))] Vector2Int shape)
        {
            yield return DrawAt(shape);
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
        public IEnumerator LightHeavyPalm_AreARow_WithGuardCenteredOverHeavy([ValueSource(nameof(Shapes))] Vector2Int shape)
        {
            yield return DrawAt(shape);
            var light = Center("touch-light");
            var heavy = Center("touch-heavy");
            var palm = Center("touch-palm");
            var guard = Center("touch-guard");

            Assert.That(light.y, Is.EqualTo(heavy.y).Within(0.5f));
            Assert.That(palm.y, Is.EqualTo(heavy.y).Within(0.5f));
            Assert.That(light.x, Is.LessThan(heavy.x));
            Assert.That(palm.x - heavy.x, Is.EqualTo(heavy.x - light.x).Within(0.5f));
            Assert.That(guard.x, Is.EqualTo(heavy.x).Within(0.5f));
            Assert.That(guard.y, Is.LessThan(heavy.y));
            Assert.That(light.x, Is.GreaterThan(_hud.Q("safe-area").worldBound.center.x), "On the right half");
        }

        /// <summary>A touch beside a button counts for it, so the groups need more room than the buttons do.</summary>
        [UnityTest]
        public IEnumerator Specials_AreAGroupOfTheirOwn_AwayFromTheFourAndTheBars(
            [ValueSource(nameof(Shapes))] Vector2Int shape)
        {
            yield return DrawAt(shape);
            var gapInTheFour = Gap("touch-light", "touch-heavy");
            var status = _hud.Q(className: "status").worldBound;
            foreach (var special in Specials)
            {
                foreach (var action in Actions)
                {
                    Assert.That(Gap(special, action), Is.GreaterThan(gapInTheFour * 2f), $"{special} and {action}");
                    Assert.That(Name(special).worldBound.Overlaps(_hud.Q(action).worldBound), Is.False, special);
                }

                Assert.That(_hud.Q(special).worldBound.yMin, Is.GreaterThan(status.yMax), special);
            }
        }

        [UnityTest]
        public IEnumerator NoWord_IsBrokenAcrossLines()
        {
            yield return null;
            var labels = _hud.Q("touch-controls").Query<Label>().ToList();
            Assert.That(labels, Has.Count.EqualTo(11), "Every button says what it does");
            foreach (var label in labels)
            {
                Assert.That(label.text, Is.Not.Empty, label.parent.name);
                foreach (var word in label.text.Split(' ', '\n'))
                {
                    var size = label.MeasureTextSize(
                        word, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                    Assert.That(size.x, Is.LessThan(label.contentRect.width), $"{word} on {label.parent.name}");
                }
            }
        }

        /// <summary>They are beside the button, where a second line would have no room.</summary>
        [UnityTest]
        public IEnumerator NamesOfTheSpecials_FitOnOneLine()
        {
            yield return null;
            foreach (var special in Specials)
            {
                var label = Name(special);
                var size = label.MeasureTextSize(
                    label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                Assert.That(size.x, Is.LessThan(label.contentRect.width), label.text);
            }
        }

        /// <summary>Lays the HUD out for another screen, whatever size the Game view has.</summary>
        private IEnumerator DrawAt(Vector2Int shape)
        {
            _picture = new RenderTexture(shape.x, shape.y, 24);
            _panel = Object.FindAnyObjectByType<UIDocument>().panelSettings;
            _panel.targetTexture = _picture;
            for (var i = 0; i < 3; i++) yield return null;

            var layout = _hud.panel.visualTree.layout;
            Assert.That(layout.width / layout.height, Is.EqualTo((float)shape.x / shape.y).Within(0.01f));
        }

        private Vector2 Center(string button) => _hud.Q(button).worldBound.center;

        private Label Name(string button) => _hud.Q(button).Q<Label>(className: "touch-button__name");

        private float Gap(string one, string other) =>
            Vector2.Distance(Center(one), Center(other)) -
            (_hud.Q(one).worldBound.width + _hud.Q(other).worldBound.width) * 0.5f;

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
