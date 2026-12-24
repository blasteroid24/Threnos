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
    /// <summary>Chooses Tamsin in the menu and fights with her in the arena.</summary>
    public sealed class TamsinPlayTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const FighterButtons None = FighterButtons.None;
        private const string Picture = "fighter-2";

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
            yield return null;
            ExpectHer();
            var page = _panel.Q("moves-tamsin-rook");
            Assert.That(page.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(_panel.Q("moves-marrow-quill").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(_panel.Q<StoreMoon>().resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(page.Q<Label>("special-1-name").text, Is.EqualTo("FLARE"));
            Assert.That(page.Q<Label>("special-1-presses").text, Is.EqualTo("Down + Special"));
            Assert.That(page.Q<Label>("special-2-name").text, Is.EqualTo("LONG HAUL"));
            Assert.That(page.Q<Label>("special-2-presses").text, Is.EqualTo("Forward + Special"));
            Assert.That(page.Q<Label>("special-3-cost").text, Is.EqualTo("100 POWER"));

            yield return Arena.OpenMenu(_keyboard);
            Find();
            ExpectHer();
        }

        [UnityTest]
        public IEnumerator InAMatch_ThePalmKey_PullsEchoIn()
        {
            yield return Fight();
            while (_room.Match.Phase != MatchPhase.Fighting) yield return null;
            Assert.That(_panel.Q<Label>("fighter-name").text, Is.EqualTo("TAMSIN ROOK"));
            var health = _room.Fight.Opponent.Health;
            var before = _room.Fight.Distance;

            yield return Arena.Press(_keyboard, Key.L);
            yield return new WaitForSecondsRealtime(1f);
            Assert.That(_room.Fight.Opponent.Health, Is.LessThan(health));
            Assert.That(_room.Fight.Distance, Is.LessThan(before / 2));
        }

        [UnityTest]
        public IEnumerator HerFight_AllocatesNothing()
        {
            yield return Fight();
            _room.enabled = false;
            var tick = (Action)Delegate.CreateDelegate(
                typeof(Action), _room, typeof(TrainingRoom).GetMethod("Tick", Hidden));
            var held = ControlField("_held");
            var pressed = ControlField("_pressed");
            while (_room.Match.Phase != MatchPhase.Fighting) tick();

            var planted = 0;
            Play(600);
            _room.Fight.FillPowerOfBoth();
            var before = GC.GetAllocatedBytesForCurrentThread();
            Play(900);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
            Assert.That(planted, Is.GreaterThan(0), "The lantern was never on the floor, so this showed little.");

            void Play(int ticks)
            {
                for (var i = 0; i < ticks; i++)
                {
                    var press = (i % 300) switch
                    {
                        10 => FighterButtons.Palm,
                        100 => FighterButtons.Down | FighterButtons.Special,
                        180 => FighterButtons.Forward | FighterButtons.Special,
                        250 => FighterButtons.Palm,
                        _ => None
                    };
                    held(press == None && i % 300 > 190 ? FighterButtons.Back : press);
                    pressed(press & FighterButtons.Attacks);
                    tick();
                    if (_room.Fight.Fighter.LanternIsPlanted) planted++;
                }
            }
        }

        private void Find()
        {
            _screens = Object.FindAnyObjectByType<GameScreens>();
            _room = Object.FindAnyObjectByType<TrainingRoom>();
            _panel = Object.FindAnyObjectByType<UIDocument>().rootVisualElement.panel.visualTree;
        }

        private void ExpectHer()
        {
            var standing = Object.FindObjectsByType<FighterView>().Where(view => view.name != "Opponent").Select(view => view.name);
            Assert.That(standing, Is.EqualTo(new[] { "Tamsin" }));
            Assert.That(_panel.Q<Label>("menu-fighter-name").text, Is.EqualTo("TAMSIN ROOK"));
            Assert.That(_panel.Q<Label>("menu-fighter-style").text, Is.EqualTo("Chain-lantern fighter"));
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
