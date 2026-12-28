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
    /// <summary>Chooses Bako in the menu and presses each of his buttons in the arena.</summary>
    public sealed class BakoPlayTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const FighterButtons None = FighterButtons.None;
        private const string Picture = "fighter-4";

        /// <summary>48 dp on a phone that is 360 dp high, where the screen is 1080 units high.</summary>
        private const float SmallestTarget = 144f;

        /// <summary>Longer than the finisher, the longest of his moves.</summary>
        private const float LongestMove = 8f;

        private const int CloseEnough = 950;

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

        /// <summary>The keys, the move they bring, and how often it hits.</summary>
        private static readonly (Key[] Keys, string Move, int Hits)[] Presses =
        {
            (new[] { Key.J }, "jab", 1),
            (new[] { Key.K }, "boot", 1),
            (new[] { Key.S, Key.K }, "low-kick", 1),
            (new[] { Key.L }, "slam", 1),
            (new[] { Key.D, Key.L }, "over-shoulder", 1),
            (new[] { Key.S, Key.L }, "low-sweep", 1),
            (new[] { Key.S, Key.I }, "two-stones", 2),
            (new[] { Key.D, Key.I }, "boulder", 1),
        };

        [UnityTest]
        public IEnumerator HisPicture_BringsHimHisNameAndHisPageOfMoves_AndTheChoiceIsKept()
        {
            Assert.That(_panel.Query(className: "tile").ToList().Count(tile => tile.name.StartsWith("fighter-")), Is.EqualTo(6));
            Assert.That(_panel.Q(Picture).layout.width, Is.GreaterThanOrEqualTo(SmallestTarget));
            Assert.That(_panel.Q(Picture).layout.height, Is.GreaterThanOrEqualTo(SmallestTarget));

            Press(Picture);
            yield return Arena.Until(GameScreen.Menu);
            yield return null;
            ExpectHim();
            var page = _panel.Q("moves-bako-thorne");
            Assert.That(page.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(_panel.Q("moves-marrow-quill").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(_panel.Q<StoreMoon>().resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(_panel.Q("power-lantern").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(page.Q<Label>("special-1-name").text, Is.EqualTo("TWO STONES"));
            Assert.That(page.Q<Label>("special-1-cost").text, Is.EqualTo("25 POWER"));
            Assert.That(page.Q<Label>("special-1-presses").text, Is.EqualTo("Down + Special"));
            Assert.That(page.Q<Label>("special-2-name").text, Is.EqualTo("BOULDER"));
            Assert.That(page.Q<Label>("special-2-cost").text, Is.EqualTo("50 POWER"));
            Assert.That(page.Q<Label>("special-2-presses").text, Is.EqualTo("Forward + Special"));
            Assert.That(page.Q<Label>("special-3-name").text, Is.EqualTo("THE LAST ARCH"));
            Assert.That(page.Q<Label>("special-3-cost").text, Is.EqualTo("100 POWER"));

            yield return Arena.OpenMenu(_keyboard);
            Find();
            ExpectHim();
        }

        [UnityTest]
        public IEnumerator EachButton_BringsItsMove_AndDoesWhatTheDataSays([ValueSource(nameof(Presses))] (Key[] Keys, string Move, int Hits) press)
        {
            yield return FightUpClose();
            Assert.That(_panel.Q<Label>("fighter-name").text, Is.EqualTo("BAKO THORNE"));
            var (bako, echo) = (_room.Fight.Fighter, _room.Fight.Opponent);
            var move = bako.Data.Moves.Single(known => known.Id == press.Move);
            var (health, power) = (echo.Health, bako.Power);
            var direction = bako.Position.To(echo.Position);

            yield return Arena.Press(_keyboard, press.Keys);
            yield return WaitUntil(() => bako.Action == FighterAction.Attack, "He never moved.");
            Assert.That(bako.Move.Id, Is.EqualTo(press.Move));
            // Power also comes back with time, so it is looked at right away.
            if (move.IsSpecial) Assert.That(bako.Power, Is.InRange(power - move.Cost, power - move.Cost + 2));

            var fell = false;
            yield return WaitUntil(
                () =>
                {
                    fell |= echo.Action == FighterAction.Down;
                    return bako.Action != FighterAction.Attack && !bako.Rocks.Any(rock => rock.IsFlying);
                },
                "It never ended.");
            Assert.That(health - echo.Health, Is.EqualTo(press.Hits * move.Hit.Damage));
            Assert.That(fell, Is.EqualTo(move.Hit.Knockdown > 0));
            if (move.Effect != MoveEffect.Grab) yield break;

            var ahead = bako.Position.Locate(echo.Position, direction).Ahead;
            Assert.That(ahead, press.Move == "slam" ? Is.Positive : Is.Negative, "Slam throws in front of him, the other behind him.");
        }

        [UnityTest]
        public IEnumerator TheSpecialButtonAlone_BringsTheLastArch_ForSixty()
        {
            yield return FightUpClose();
            var health = _room.Fight.Opponent.Health;
            yield return Arena.Press(_keyboard, Key.I);
            yield return WaitUntil(() => _room.Fight.IsInFinisher, "The finisher never caught Echo.");
            Assert.That(_room.Fight.Fighter.Move.Id, Is.EqualTo("last-arch"));
            yield return WaitUntil(() => !_room.Fight.IsInFinisher, "It never ended.");
            Assert.That(health - _room.Fight.Opponent.Health, Is.EqualTo(_room.Fight.Fighter.Data.Moves.Single(move => move.Id == "last-arch").Hit.Damage));
        }

        private static IEnumerator WaitUntil(Func<bool> isSo, string otherwise)
        {
            var end = Time.realtimeSinceStartup + LongestMove;
            while (!isSo())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), otherwise);
                yield return null;
            }
        }

        /// <summary>Walks up without waiting for it, then lets the fight run with his hands on the keys.</summary>
        private IEnumerator FightUpClose()
        {
            yield return Fight();
            _room.enabled = false;
            var (tick, held, _) = Hands();
            while (_room.Match.Phase != MatchPhase.Fighting) tick();
            WalkUp(tick, held);
            // Long enough that walking is not taken for the start of a dash.
            for (var i = 0; i < 26; i++) tick();
            _room.Fight.FillPower();
            _room.enabled = true;
            yield return null;
        }

        private void WalkUp(Action tick, Action<FighterButtons> held)
        {
            held(FighterButtons.Forward);
            for (var i = 0; i < 300 && _room.Fight.Distance > CloseEnough; i++) tick();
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

        private void ExpectHim()
        {
            var standing = Object.FindObjectsByType<FighterView>().Where(view => view.name != "Opponent").Select(view => view.name);
            Assert.That(standing, Is.EqualTo(new[] { "Bako" }));
            Assert.That(_panel.Q<Label>("menu-fighter-name").text, Is.EqualTo("BAKO THORNE"));
            Assert.That(_panel.Q<Label>("menu-fighter-style").text, Is.EqualTo("Stone-armor grappler"));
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
