using System;
using System.Collections;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Threnos.Tests
{
    /// <summary>Chooses Isolde in the menu and fights with her in the arena.</summary>
    public sealed class IsoldePlayTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const FighterButtons None = FighterButtons.None;
        private const string Picture = "fighter-3";

        /// <summary>48 dp on a phone that is 360 dp high, where the screen is 1080 units high.</summary>
        private const float SmallestTarget = 144f;

        private Keyboard _keyboard;
        private GameScreens _screens;
        private TrainingRoom _room;
        private VisualElement _panel;
        private KeptSettings _settings;
        private bool _devTools;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        [UnitySetUp]
        public IEnumerator OpenTheMenu()
        {
            _devTools = DevTools.AreOn;
            DevTools.AreOn = false;
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _settings = new KeptSettings(knowsControls: true);
            yield return Arena.OpenMenu(_keyboard);
            Find();
        }

        [TearDown]
        public void PutBack()
        {
            _settings.PutBack();
            DevTools.AreOn = _devTools;
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        [UnityTest]
        public IEnumerator HerPicture_BringsHerHerNameAndHerPageOfMoves_AndTheChoiceIsKept()
        {
            Assert.That(_panel.Q(Picture).layout.width, Is.GreaterThanOrEqualTo(SmallestTarget));
            Assert.That(_panel.Q(Picture).layout.height, Is.GreaterThanOrEqualTo(SmallestTarget));

            Press(Picture);
            yield return Arena.Until(GameScreen.Menu);
            yield return null;
            ExpectHer();
            var page = _panel.Q("moves-isolde-kray");
            Assert.That(page.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(_panel.Q("moves-marrow-quill").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(_panel.Q<StoreMoon>().resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(_panel.Q("power-lantern").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(page.Q<Label>("special-1-name").text, Is.EqualTo("DEAD DROP"));
            Assert.That(page.Q<Label>("special-1-presses").text, Is.EqualTo("Down + Special"));
            Assert.That(page.Q<Label>("special-2-name").text, Is.EqualTo("RAILSHOT"));
            Assert.That(page.Q<Label>("special-2-presses").text, Is.EqualTo("Forward + Special"));
            Assert.That(page.Q<Label>("special-3-cost").text, Is.EqualTo("100 POWER"));

            yield return Arena.OpenMenu(_keyboard);
            Find();
            ExpectHer();
        }

        [UnityTest]
        public IEnumerator InAMatch_ForwardAndHeavy_KicksEchoOffTheFloor()
        {
            yield return Fight();
            _room.enabled = false;
            var (tick, held, pressed) = Hands();
            while (_room.Match.Phase != MatchPhase.Fighting) tick();
            Assert.That(_panel.Q<Label>("fighter-name").text, Is.EqualTo("ISOLDE KRAY"));
            Launch(tick, held, pressed);
            Assert.That(_room.Fight.Opponent.Action, Is.EqualTo(FighterAction.Airborne));
        }

        [UnityTest]
        public IEnumerator WhoeverFlies_StaysInThePicture_AndLeavesTheFloorOnTheScreenToo()
        {
            yield return Fight();
            _room.enabled = false;
            var (tick, held, pressed) = Hands();
            var camera = Object.FindAnyObjectByType<SideCamera>();
            var body = Object.FindObjectsByType<FighterView>().Single(view => view.name == "Opponent");
            var bones = body.GetComponentsInChildren<Transform>().Where(bone => bone.name is "Head" or "Chest" or "Hips").ToArray();
            Assert.That(bones, Has.Length.EqualTo(3));
            while (_room.Match.Phase != MatchPhase.Fighting) tick();
            var hips = bones.Single(bone => bone.name == "Hips");
            var standing = hips.position.y;
            Launch(tick, held, pressed);
            var highest = 0f;
            for (var i = 0; i < 120 && _room.Fight.Opponent.Action == FighterAction.Airborne; i++)
            {
                tick();
                camera.Follow(_room.Fight, 1f / CombatClock.TicksPerSecond);
                yield return null;
                highest = Mathf.Max(highest, hips.position.y);
                foreach (var bone in bones)
                {
                    var seen = camera.Camera.WorldToViewportPoint(bone.position);
                    Assert.That(seen.y, Is.InRange(0f, 1f), $"tick {i}");
                    Assert.That(seen.x, Is.InRange(0f, 1f), $"tick {i}");
                }
            }

            Assert.That(highest - standing, Is.GreaterThan(0.8f));
        }

        /// <summary>She leaps over heads, and hangs from a wall in the air above one. The picture has to go up with her.</summary>
        [UnityTest]
        public IEnumerator InHerLeapsAndHerFinisher_BothStayInThePicture(
            [Values(FighterButtons.Down | FighterButtons.Special, FighterButtons.Forward | FighterButtons.Special, FighterButtons.Special)]
            FighterButtons press)
        {
            yield return Fight();
            _room.enabled = false;
            var (tick, held, pressed) = Hands();
            var camera = Object.FindAnyObjectByType<SideCamera>();
            var bones = Object.FindObjectsByType<FighterView>().SelectMany(view => view.GetComponentsInChildren<Transform>())
                .Where(bone => bone.name is "Head" or "Chest" or "Hips" or "Foot.L" or "Foot.R").ToArray();
            while (_room.Match.Phase != MatchPhase.Fighting) tick();
            WalkUp(tick, held);
            for (var i = 0; i < 26; i++) tick();
            _room.Fight.FillPower();
            held(press);
            pressed(FighterButtons.Special);
            var highest = 0f;
            for (var i = 0; i < 300; i++)
            {
                tick();
                held(None);
                pressed(None);
                camera.Follow(_room.Fight, 1f / CombatClock.TicksPerSecond);
                yield return null;
                foreach (var bone in bones)
                {
                    highest = Mathf.Max(highest, bone.position.y);
                    var seen = camera.Camera.WorldToViewportPoint(bone.position);
                    Assert.That(seen.y, Is.InRange(0f, 1f), $"{bone.name} on tick {i}, {bone.position.y:F2} m up");
                    Assert.That(seen.x, Is.InRange(0f, 1f), $"{bone.name} on tick {i}");
                }
            }

            Assert.That(highest, Is.GreaterThan(press == (FighterButtons.Forward | FighterButtons.Special) ? 1.8f : 3f));
        }

        [UnityTest]
        public IEnumerator HerFight_AllocatesNothing()
        {
            yield return Fight();
            _room.enabled = false;
            var (tick, held, pressed) = Hands();
            while (_room.Match.Phase != MatchPhase.Fighting) tick();

            var flying = 0;
            Play(600);
            _room.Fight.FillPowerOfBoth();
            flying = 0;
            var before = GC.GetAllocatedBytesForCurrentThread();
            Play(1200);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
            Assert.That(flying, Is.GreaterThan(60), "Nobody flew, so this showed little.");

            void Play(int ticks)
            {
                for (var i = 0; i < ticks; i++)
                {
                    var press = (i % 400) switch
                    {
                        30 => FighterButtons.Forward | FighterButtons.Heavy,
                        56 => FighterButtons.Forward | FighterButtons.Palm,
                        80 => FighterButtons.Heavy,
                        104 => FighterButtons.Heavy,
                        210 => FighterButtons.Down | FighterButtons.Special,
                        // As soon as Dead Drop is over, while they are still in the air.
                        280 => FighterButtons.Palm,
                        330 => FighterButtons.Forward | FighterButtons.Special,
                        _ => None
                    };
                    held(press == None && _room.Fight.Distance > 950 ? FighterButtons.Forward : press);
                    pressed(press & FighterButtons.Attacks);
                    tick();
                    if (_room.Fight.Opponent.Action == FighterAction.Airborne) flying++;
                }
            }
        }

        /// <summary>The whole finisher in the running game.</summary>
        [UnityTest]
        public IEnumerator HerFinisher_TakesSixty_AndAllocatesNothing()
        {
            yield return Fight();
            _room.enabled = false;
            var (tick, held, pressed) = Hands();
            while (_room.Match.Phase != MatchPhase.Fighting) tick();

            // The first one is for everything that is only made once.
            Finish();
            for (var i = 0; i < 200; i++) tick();
            var health = _room.Fight.Opponent.Health;
            var before = GC.GetAllocatedBytesForCurrentThread();
            Finish();
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
            Assert.That(health - _room.Fight.Opponent.Health, Is.EqualTo(60));

            void Finish()
            {
                WalkUp(tick, held);
                _room.Fight.FillPower();
                pressed(FighterButtons.Special);
                for (var i = 0; i < 280; i++)
                {
                    tick();
                    pressed(None);
                }
            }
        }

        private void Launch(Action tick, Action<FighterButtons> held, Action<FighterButtons> pressed)
        {
            WalkUp(tick, held);
            // Long enough that walking is not taken for the start of a dash.
            for (var i = 0; i < 26; i++) tick();
            held(FighterButtons.Forward | FighterButtons.Heavy);
            pressed(FighterButtons.Heavy);
            tick();
            held(None);
            pressed(None);
            for (var i = 0; i < 30 && _room.Fight.Opponent.Action != FighterAction.Airborne; i++) tick();
        }

        private void WalkUp(Action tick, Action<FighterButtons> held)
        {
            held(FighterButtons.Forward);
            for (var i = 0; i < 300 && _room.Fight.Distance > 950; i++) tick();
            held(None);
        }

        private (Action Tick, Action<FighterButtons> Held, Action<FighterButtons> Pressed) Hands() => (
            (Action)Delegate.CreateDelegate(typeof(Action), _room, typeof(TrainingRoom).GetMethod("Tick", Hidden)),
            ControlField("_held"), ControlField("_pressed"));

        private void Find()
        {
            _screens = Object.FindAnyObjectByType<GameScreens>();
            _room = Object.FindAnyObjectByType<TrainingRoom>();
            _panel = Object.FindAnyObjectByType<UIDocument>().rootVisualElement.panel.visualTree;
        }

        private void ExpectHer()
        {
            var standing = Object.FindObjectsByType<FighterView>().Where(view => view.name != "Opponent").Select(view => view.name);
            Assert.That(standing, Is.EqualTo(new[] { "Isolde" }));
            Assert.That(_panel.Q<Label>("menu-fighter-name").text, Is.EqualTo("ISOLDE KRAY"));
            Assert.That(_panel.Q<Label>("menu-fighter-style").text, Is.EqualTo("Magnet-boot fighter"));
        }

        private void Press(string button) => typeof(GameScreens).GetMethod("Press", Hidden).Invoke(_screens, new object[] { button });

        private IEnumerator Fight()
        {
            Press(Picture);
            yield return Arena.Press(_keyboard, Key.Enter);
            yield return Arena.Until(GameScreen.Fight);
            _room.Match.OpponentRests = true;
        }

        private Action<FighterButtons> ControlField(string name)
        {
            var controls = typeof(TrainingRoom).GetField("_fighterControls", Hidden).GetValue(_room);
            var field = Expression.Field(Expression.Constant(controls), name);
            var value = Expression.Parameter(typeof(FighterButtons));
            return Expression.Lambda<Action<FighterButtons>>(Expression.Assign(field, value), value).Compile();
        }
    }
}
