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
    /// <summary>Chooses Oriel in the menu and presses each of her buttons in the arena.</summary>
    public sealed class OrielPlayTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const FighterButtons None = FighterButtons.None;
        private const string Picture = "fighter-5";

        /// <summary>48 dp on a phone that is 360 dp high, where the screen is 1080 units high.</summary>
        private const float SmallestTarget = 144f;

        /// <summary>Longer than the finisher, the longest of her moves.</summary>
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
            (new[] { Key.J }, "quick-hand", 1),
            (new[] { Key.K }, "high-kick", 1),
            (new[] { Key.D, Key.K }, "push-kick", 1),
            (new[] { Key.S, Key.K }, "low-kick", 1),
            (new[] { Key.D, Key.L }, "rising-palm", 1),
            (new[] { Key.S, Key.L }, "low-sweep", 1),
            (new[] { Key.S, Key.I }, "paper-blades", 3),
        };

        [UnityTest]
        public IEnumerator HerPicture_BringsHerHerNameAndHerPageOfMoves_AndTheChoiceIsKept()
        {
            Assert.That(_panel.Query(className: "tile").ToList().Count(tile => tile.name.StartsWith("fighter-")), Is.EqualTo(6));
            Assert.That(_panel.Q(Picture).layout.width, Is.GreaterThanOrEqualTo(SmallestTarget));
            Assert.That(_panel.Q(Picture).layout.height, Is.GreaterThanOrEqualTo(SmallestTarget));

            Press(Picture);
            yield return Arena.Until(GameScreen.Menu);
            yield return null;
            ExpectHer();
            var page = _panel.Q("moves-oriel-dace");
            Assert.That(page.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(_panel.Q("moves-marrow-quill").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(_panel.Q<StoreMoon>().resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(_panel.Q("power-lantern").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(page.Q<Label>("special-1-name").text, Is.EqualTo("PAPER BLADES"));
            Assert.That(page.Q<Label>("special-1-cost").text, Is.EqualTo("25 POWER"));
            Assert.That(page.Q<Label>("special-1-presses").text, Is.EqualTo("Down + Special"));
            Assert.That(page.Q<Label>("special-2-name").text, Is.EqualTo("A THOUSAND FOLDS"));
            Assert.That(page.Q<Label>("special-2-cost").text, Is.EqualTo("100 POWER"));
            Assert.That(_panel.Q("folded-sheet").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));

            yield return Arena.OpenMenu(_keyboard);
            Find();
            ExpectHer();
        }

        [UnityTest]
        public IEnumerator EachButton_BringsItsMove_AndDoesWhatTheDataSays([ValueSource(nameof(Presses))] (Key[] Keys, string Move, int Hits) press)
        {
            yield return FightUpClose();
            Assert.That(_panel.Q<Label>("fighter-name").text, Is.EqualTo("ORIEL DACE"));
            var (oriel, echo) = (_room.Fight.Fighter, _room.Fight.Opponent);
            var move = oriel.Data.Moves.Single(known => known.Id == press.Move);
            var (health, power) = (echo.Health, oriel.Power);

            yield return Arena.Press(_keyboard, press.Keys);
            yield return WaitUntil(() => oriel.Action == FighterAction.Attack, "She never moved.");
            Assert.That(oriel.Move.Id, Is.EqualTo(press.Move));
            // Power also comes back with time, so it is looked at right away.
            if (move.IsSpecial) Assert.That(oriel.Power, Is.InRange(power - move.Cost, power - move.Cost + 2));

            var fell = false;
            yield return WaitUntil(
                () =>
                {
                    fell |= echo.Action == FighterAction.Down;
                    return oriel.Action != FighterAction.Attack;
                },
                "It never ended.");
            Assert.That(health - echo.Health, Is.EqualTo(press.Hits * move.Hit.Damage));
            Assert.That(fell, Is.EqualTo(move.Hit.Knockdown > 0));
        }

        [UnityTest]
        public IEnumerator Palm_ThrowsABomb_ThatBurstsOnEcho_AndTheSheetShowsIt()
        {
            yield return FightUpClose();
            var (oriel, echo) = (_room.Fight.Fighter, _room.Fight.Opponent);
            var sheet = _panel.Q<FoldedSheet>("folded-sheet");
            Assert.That((sheet.IsOut, sheet.Share), Is.EqualTo((false, 1f)));

            yield return Arena.Press(_keyboard, Key.L);
            yield return WaitUntil(() => oriel.Bomb.IsOut, "She never threw it.");
            yield return WaitUntil(() => oriel.Bomb.State == BombState.Stuck, "It never stuck.");
            yield return null;
            Assert.That(sheet.IsOut, Is.True);
            Assert.That(echo.TotalDamage, Is.Zero);

            yield return WaitUntil(() => !oriel.Bomb.IsOut, "It never burst.");
            yield return null;
            Assert.That(echo.TotalDamage, Is.EqualTo(oriel.Data.FindMove("burst").Hit.Damage));
            Assert.That(sheet.IsOut, Is.False);
            Assert.That(sheet.Share, Is.LessThan(1f));
            yield return WaitUntil(() => sheet.Share == 1f, "The next sheet was never ready.");
        }

        [UnityTest]
        public IEnumerator PalmAgain_BurstsItAtOnce()
        {
            yield return FightUpClose();
            var oriel = _room.Fight.Fighter;
            yield return Arena.Press(_keyboard, Key.L);
            yield return WaitUntil(() => oriel.Bomb.State == BombState.Stuck && oriel.Action == FighterAction.Idle, "It never stuck.");
            yield return Arena.Press(_keyboard, Key.L);
            yield return WaitUntil(() => oriel.Action == FighterAction.Attack, "She never pulled.");
            Assert.That(oriel.Move.Effect, Is.EqualTo(MoveEffect.Burst));
            yield return WaitUntil(() => !oriel.Bomb.IsOut, "It never burst.");
            Assert.That(oriel.Action, Is.EqualTo(FighterAction.Attack), "By her hand, not by its fuse.");
        }

        [UnityTest]
        public IEnumerator InTheFinisher_EchoIsOutOfSightInThePacket_AndBackAfterIt()
        {
            yield return FightUpClose();
            var oriel = _room.Fight.Fighter;
            var echo = Object.FindObjectsByType<FighterView>().Single(view => view.name == "Opponent");
            bool IsHidden() => echo.GetComponentsInChildren<Renderer>().All(part => part.forceRenderingOff);
            yield return Arena.Press(_keyboard, Key.I);
            yield return WaitUntil(() => oriel.Action == FighterAction.Finisher && oriel.Frame > 130, "The finisher never caught Echo.");
            Assert.That(IsHidden(), Is.True);
            yield return WaitUntil(() => oriel.Frame > oriel.Data.Finisher.BurstFrame + 1, "It never burst.");
            Assert.That(echo.GetComponentsInChildren<Renderer>().Any(part => part.forceRenderingOff), Is.False);
            yield return WaitUntil(() => !_room.Fight.IsInFinisher, "It never ended.");
        }

        [UnityTest]
        public IEnumerator TheSpecialButtonAlone_BringsAThousandFolds_ForSixty()
        {
            yield return FightUpClose();
            var health = _room.Fight.Opponent.Health;
            yield return Arena.Press(_keyboard, Key.I);
            yield return WaitUntil(() => _room.Fight.IsInFinisher, "The finisher never caught Echo.");
            Assert.That(_room.Fight.Fighter.Move.Id, Is.EqualTo("thousand-folds"));
            yield return WaitUntil(() => !_room.Fight.IsInFinisher, "It never ended.");
            Assert.That(health - _room.Fight.Opponent.Health, Is.EqualTo(_room.Fight.Fighter.Data.Moves.Single(move => move.Id == "thousand-folds").Hit.Damage));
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

        /// <summary>Walks up without waiting for it, then lets the fight run with her hands on the keys.</summary>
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

        private void ExpectHer()
        {
            var standing = Object.FindObjectsByType<FighterView>().Where(view => view.name != "Opponent").Select(view => view.name);
            Assert.That(standing, Is.EqualTo(new[] { "Oriel" }));
            Assert.That(_panel.Q<Label>("menu-fighter-name").text, Is.EqualTo("ORIEL DACE"));
            Assert.That(_panel.Q<Label>("menu-fighter-style").text, Is.EqualTo("Paper-bomb trickster"));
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
