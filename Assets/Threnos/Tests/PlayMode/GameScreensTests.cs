using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Threnos.Tests
{
    /// <summary>Goes through the screens around the fight with a finger, the keyboard and the phone's back button.</summary>
    public sealed class GameScreensTests
    {
        /// <summary>48 dp on a phone that is 360 dp high, where the screen is 1080 units high.</summary>
        private const float SmallestTarget = 144f;
        private const int Thumb = 1;
        private const int Finger = 2;
        private const float Settled = 0.7f;

        private Keyboard _keyboard;
        private Touchscreen _screen;
        private GameScreens _screens;
        private TrainingRoom _room;
        private VisualElement _panel;
        private KeptSettings _settings;
        private bool _devTools;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        [SetUp]
        public void PlugIn()
        {
            _devTools = DevTools.AreOn;
            DevTools.AreOn = false;

            // Without a focused window, as in tools/test.sh, the Input System would ignore everything.
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _screen = InputSystem.AddDevice<Touchscreen>();
        }

        [TearDown]
        public void UnPlug()
        {
            _settings.PutBack();
            DevTools.AreOn = _devTools;
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_screen);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        [UnityTest]
        public IEnumerator TheApp_LoadsTheArena_AndShowsTheTitle_ThenATapOpensTheMenu()
        {
            _settings = new KeptSettings(knowsControls: true);
            yield return SceneManager.LoadSceneAsync("Loading");
            while (Object.FindAnyObjectByType<GameScreens>() == null) yield return null;
            Find();
            Assert.That(Shown("loading"), Is.True);
            yield return Arena.Until(GameScreen.Title);
            yield return new WaitForSecondsRealtime(Settled);
            Assert.That(Shown("loading"), Is.False);
            Assert.That(Shown("title"), Is.True);
            Assert.That(Shown("begin-word"), Is.False, "The name comes first");

            // A tap does not have to wait for the words.
            yield return Tap("begin");
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Menu));
            yield return new WaitForSecondsRealtime(Settled);
            Assert.That(Shown("title"), Is.False);
            Assert.That(Shown("menu"), Is.True);
        }

        [UnityTest]
        public IEnumerator TheTitle_ShowsItsWordsOneAfterTheOther()
        {
            _settings = new KeptSettings(knowsControls: true);
            yield return SceneManager.LoadSceneAsync("BellFoundry");
            Find();
            yield return Arena.Until(GameScreen.Title);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(Shown("byline"), Is.True);
            Assert.That(Shown("begin-word"), Is.False);
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.That(Shown("begin-word"), Is.True);
        }

        [UnityTest]
        public IEnumerator TheMusic_BelongsToTheMenu_AndIsSilentInTheFight()
        {
            yield return OpenMenu();
            var music = Object.FindAnyObjectByType<ScreenMusic>();
            var source = music.GetComponent<AudioSource>();
            Assert.That(source.isPlaying, Is.True);
            yield return Tap("open-settings");
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.That(source.volume, Is.GreaterThan(0.3f), "Pages of the menu keep it");
            yield return Back(GameScreen.Menu);

            yield return new WaitForSecondsRealtime(0.5f);
            yield return Tap("match");
            yield return Arena.Until(GameScreen.Fight);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(music.IsHeard, Is.False);
            Assert.That(source.isPlaying, Is.False);

            // Settings under Pause belong to the fight.
            yield return Back(GameScreen.Pause);
            yield return Tap("pause-settings");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(music.IsHeard, Is.False);
            yield return Back(GameScreen.Pause);

            yield return Tap("quit");
            yield return Arena.Until(GameScreen.Menu);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(source.isPlaying, Is.True);
        }

        [UnityTest]
        public IEnumerator TheLoadingSound_FadesIntoTheMusic_AtTheChosenVolume()
        {
            _settings = new KeptSettings(knowsControls: true);
            PlayerPrefs.SetInt(SavedSettings.SoundKey, 2);
            yield return SceneManager.LoadSceneAsync("Loading");
            var loading = Object.FindAnyObjectByType<LoadingSound>().GetComponent<AudioSource>();
            Assert.That(AudioListener.volume, Is.EqualTo(0.5f));
            yield return null;
            yield return null;
            Assert.That(loading.isPlaying, Is.True);

            while (Object.FindAnyObjectByType<GameScreens>() == null) yield return null;
            yield return Arena.Until(GameScreen.Title);
            Assert.That(loading != null, Is.True, "It ends with a fade, not a cut");
            yield return new WaitForSecondsRealtime(2.5f);
            Assert.That(loading == null, Is.True);
            Assert.That(Object.FindAnyObjectByType<ScreenMusic>().IsHeard, Is.True);
            Assert.That(AudioListener.volume, Is.EqualTo(0.5f));
        }

        [UnityTest]
        public IEnumerator TheName_GlidesStraightFromTheTitleToTheMenu()
        {
            _settings = new KeptSettings(knowsControls: true);
            yield return SceneManager.LoadSceneAsync("BellFoundry");
            Find();
            yield return Arena.Until(GameScreen.Title);
            yield return new WaitForSecondsRealtime(1.2f);
            var places = new List<Rect> { _panel.Q("name").worldBound };
            yield return Tap("begin");
            for (var end = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < end;)
            {
                places.Add(_panel.Q("name").worldBound);
                yield return null;
            }

            // The layout rounds to whole pixels, and the test window is small.
            var pixel = 1.01f * _panel.layout.height / Screen.height;

            // Never back, never past its new place, and it ends exactly in the space the menu keeps for it.
            for (var i = 1; i < places.Count; i++)
            {
                Assert.That(places[i].yMin, Is.LessThanOrEqualTo(places[i - 1].yMin + pixel), $"Step {i}");
                Assert.That(places[i].width, Is.LessThanOrEqualTo(places[i - 1].width + pixel), $"Step {i}");
                Assert.That(places[i].yMin, Is.GreaterThanOrEqualTo(places[^1].yMin - pixel), $"Step {i}");
                Assert.That(places[i].xMin, Is.InRange(
                    Mathf.Min(places[0].xMin, places[^1].xMin) - pixel, Mathf.Max(places[0].xMin, places[^1].xMin) + pixel), $"Step {i}");
            }

            Assert.That(places[^1].yMin, Is.EqualTo(_panel.Q("name-in-menu").worldBound.yMin).Within(pixel));
            Assert.That(places[^1].xMin, Is.EqualTo(_panel.Q("name-in-menu").worldBound.xMin).Within(pixel));
        }

        [UnityTest]
        public IEnumerator NothingOfTheFight_RunsBehindTheMenu()
        {
            yield return OpenMenu();
            var match = _room.Match;
            var ticksLeft = match.TicksLeft;
            var stance = Hand().position;
            yield return new WaitForSecondsRealtime(2f);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Intro));
            Assert.That(match.PhaseTick, Is.Zero);
            Assert.That(match.TicksLeft, Is.EqualTo(ticksLeft));
            Assert.That(Voice().isPlaying, Is.False);
            Assert.That(Opponent(), Is.Empty);
            Assert.That(Hud().resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(Shown("pause-button"), Is.False);
            Assert.That(Hand().position, Is.Not.EqualTo(stance), "Marrow still breathes");
        }

        [UnityTest]
        public IEnumerator Match_MovesTheCameraIn_ThenRoundOneBegins()
        {
            yield return OpenMenu();
            yield return Tap("match");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(_room.StandsBy, Is.True, "The camera is still on its way");
            Assert.That(Opponent(), Is.Not.Empty);
            yield return Arena.Until(GameScreen.Fight);
            Assert.That(_room.Match.PhaseTick, Is.LessThan(5));
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(_panel.Q<Label>("announcement-word").text, Is.EqualTo("ROUND 1"));
            Assert.That(Hud().resolvedStyle.opacity, Is.EqualTo(1f));
            Assert.That(Shown("menu"), Is.False);
        }

        [UnityTest]
        public IEnumerator Practice_HasNoRoundsAndNoClock_AndStaysPracticeAfterARestart()
        {
            yield return OpenMenu();
            yield return Tap("practice");
            yield return Arena.Until(GameScreen.Fight);
            for (var time = 0; time < 2; time++)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.That(_room.Match.IsPractice, Is.True);
                Assert.That(_room.Match.Phase, Is.EqualTo(MatchPhase.Fighting));
                Assert.That(_panel.Q("clock").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(_panel.Q("announcement").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(_panel.Q("fighter-rounds").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(_panel.Q("practice-panel").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(_panel.Q("opponent-power").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                yield return Back(GameScreen.Pause);
                yield return Tap("restart");
                yield return Arena.Until(GameScreen.Fight);
            }

            yield return Back(GameScreen.Pause);
            yield return Tap("quit");
            yield return Arena.Until(GameScreen.Menu);
            yield return new WaitForSecondsRealtime(Settled);
            yield return Tap("match");
            yield return Arena.Until(GameScreen.Fight);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(_room.Match.IsPractice, Is.False);
            Assert.That(_panel.Q("clock").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(_panel.Q("practice-panel").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        }

        [UnityTest]
        public IEnumerator TheControls_AreShownOnlyBeforeTheFirstFightEver()
        {
            yield return OpenMenu(knowsControls: false);
            yield return Tap("match");
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Controls));
            yield return new WaitForSecondsRealtime(Settled);
            Assert.That(_panel.Q<Label>("controls-done-word").text, Is.EqualTo("FIGHT"));
            yield return Tap("controls-done");
            yield return Arena.Until(GameScreen.Fight);

            // As after closing and opening the app.
            Assert.That(new SavedSettings().KnowsControls, Is.True);
            yield return Arena.OpenMenu(_keyboard);
            Find();
            yield return Tap("match");
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Fight));
        }

        [UnityTest]
        public IEnumerator APausedFight_StandsStill_AndGoesOnWhereItWas()
        {
            yield return OpenFight();
            while (_room.Match.Phase == MatchPhase.Intro) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            yield return Tap("pause-button");
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Pause));
            var before = Snapshot();
            var hand = Hand().position;
            var camera = Camera.main.transform.position;

            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(Snapshot(), Is.EqualTo(before));
            Assert.That(Hand().position, Is.EqualTo(hand));
            Assert.That(Camera.main.transform.position, Is.EqualTo(camera));
            Assert.That(AudioListener.pause, Is.True);

            var ticksLeft = _room.Match.TicksLeft;
            yield return Tap("resume");
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Fight));
            Assert.That(ticksLeft - _room.Match.TicksLeft, Is.InRange(0, 10), "No tick is lost or added");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(_room.Match.TicksLeft, Is.LessThan(ticksLeft));
            Assert.That(AudioListener.pause, Is.False);
        }

        [UnityTest]
        public IEnumerator ThePauseButton_Works_WhileTheOtherThumbHoldsTheStick()
        {
            yield return OpenFight();
            yield return new WaitForSecondsRealtime(Settled);
            Send(Thumb, TouchPhase.Began, On("stick"));
            yield return null;
            yield return Tap("pause-button");
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Pause));
        }

        [UnityTest]
        public IEnumerator LeavingTheApp_PausesTheFight_AndComingBackDoesNotStartIt()
        {
            yield return OpenFight();
            _screens.SendMessage("OnApplicationPause", true);
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Pause));
            yield return null;
            var before = Snapshot();
            _screens.SendMessage("OnApplicationPause", false);
            _screens.SendMessage("OnApplicationFocus", true);
            yield return new WaitForSecondsRealtime(1f);
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Pause));
            Assert.That(Snapshot(), Is.EqualTo(before));
        }

        /// <summary>A call covers the game without closing it: Android only takes the focus away.</summary>
        [UnityTest]
        public IEnumerator ACallDuringTheWayIn_PausesTheFightBeforeItBegins()
        {
            yield return OpenMenu();
            yield return Tap("match");
            _screens.SendMessage("OnApplicationFocus", false);
            yield return new WaitForSecondsRealtime(2f);
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Pause));
            Assert.That(_room.StandsBy, Is.True);
            yield return Tap("resume");
            yield return Arena.Until(GameScreen.Fight);
            Assert.That(_room.Match.PhaseTick, Is.LessThan(5));
        }

        [UnityTest]
        public IEnumerator TheBackButton_GoesOneScreenBack_Everywhere()
        {
            yield return OpenFight();
            yield return Back(GameScreen.Pause);
            yield return Back(GameScreen.Fight);
            yield return Back(GameScreen.Pause);
            Assert.That(_panel.Q("announcement").resolvedStyle.visibility, Is.EqualTo(Visibility.Hidden));
            yield return Tap("show-controls");
            yield return new WaitForSecondsRealtime(Settled);
            Assert.That(Hud().resolvedStyle.display, Is.EqualTo(DisplayStyle.None), "Nothing shines through the page");
            yield return Back(GameScreen.Pause);
            Assert.That(Hud().resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            yield return Tap("pause-settings");
            yield return new WaitForSecondsRealtime(Settled);
            yield return Tap("open-credits");
            yield return Back(GameScreen.Settings);
            yield return Back(GameScreen.Pause);
            yield return Tap("quit");
            yield return Arena.Until(GameScreen.Menu);
            yield return Back(GameScreen.Menu);
            Assert.That(_room.StandsBy, Is.True);
        }

        [UnityTest]
        public IEnumerator QuitToMenu_EndsTheMatch_AndTheMenuStartsAnother()
        {
            yield return OpenFight();
            while (_room.Match.Phase == MatchPhase.Intro) yield return null;
            _room.Fight.HurtFighter(50);
            yield return Back(GameScreen.Pause);
            yield return Tap("quit");
            yield return Arena.Until(GameScreen.Menu);
            yield return new WaitForSecondsRealtime(Settled);
            Assert.That(_room.StandsBy, Is.True);
            Assert.That(Hud().resolvedStyle.display, Is.EqualTo(DisplayStyle.None));

            yield return Tap("match");
            yield return Arena.Until(GameScreen.Fight);
            Assert.That(_room.Match.Round, Is.EqualTo(1));
            Assert.That(_room.Fight.Fighter.Health, Is.EqualTo(_room.Fight.Fighter.Data.Health));
        }

        [UnityTest]
        public IEnumerator Restart_StartsTheMatchOver()
        {
            yield return OpenFight();
            while (_room.Match.Phase == MatchPhase.Intro) yield return null;
            _room.Fight.HurtFighter(50);
            yield return Back(GameScreen.Pause);
            yield return Tap("restart");
            yield return Arena.Until(GameScreen.Fight);
            Assert.That(_room.Match.Phase, Is.EqualTo(MatchPhase.Intro));
            Assert.That(_room.Fight.Fighter.Health, Is.EqualTo(_room.Fight.Fighter.Data.Health));
        }

        [UnityTest]
        public IEnumerator AfterTheMatch_TheResultLeadsToTheMenu()
        {
            yield return OpenFight();
            for (var round = 0; round < Match.RoundsToWin; round++)
            {
                while (_room.Match.Phase != MatchPhase.Fighting) yield return null;
                _room.Fight.HurtFighter(1000);
                while (_room.Match.Phase == MatchPhase.Fighting) yield return null;
            }

            yield return Arena.Until(GameScreen.Result);
            yield return new WaitForSecondsRealtime(Settled);
            Assert.That(_panel.Q<Label>("result-title").text, Is.EqualTo("ECHO WINS"));
            Assert.That(Shown("pause-button"), Is.False);
            yield return Tap("to-menu");
            yield return Arena.Until(GameScreen.Menu);
        }

        [UnityTest]
        public IEnumerator Settings_AreUsedAtOnce_AndSaved()
        {
            yield return OpenMenu();
            yield return Tap("open-settings");
            yield return new WaitForSecondsRealtime(Settled);
            yield return Tap("sound-less");
            yield return Tap("shake-less");
            yield return Tap("shake-less");
            yield return Tap("vibration-less");
            for (var i = 0; i < SavedSettings.MostSteps + 1; i++) yield return Tap("flashes-less");

            Assert.That(AudioListener.volume, Is.EqualTo(0.75f));
            Assert.That(Object.FindAnyObjectByType<SideCamera>().ShakeShare, Is.EqualTo(0.5f));
            Assert.That(Object.FindAnyObjectByType<HitEffects>().FlashShare, Is.Zero);
            Assert.That(_panel.Q("flashes").Q<Label>(className: "setting__word").text, Is.EqualTo("OFF"));

            var saved = new SavedSettings();
            Assert.That((saved.Sound, saved.Shake, saved.Flashes, saved.Vibration), Is.EqualTo((3, 2, 0, 3)));
            Assert.That(Object.FindAnyObjectByType<TrainingRoom>().Vibration.Share, Is.EqualTo(0.75f));

            // As after closing and opening the app.
            yield return Arena.OpenMenu(_keyboard);
            Assert.That(AudioListener.volume, Is.EqualTo(0.75f));
        }

        [UnityTest]
        public IEnumerator AFingerThatSlipsOffAButton_DoesNotPressIt()
        {
            yield return OpenMenu();
            Send(Finger, TouchPhase.Began, On("match"));
            yield return null;
            Send(Finger, TouchPhase.Moved, new Vector2(Screen.width - 5f, 5f));
            yield return null;
            Send(Finger, TouchPhase.Ended, new Vector2(Screen.width - 5f, 5f));
            yield return null;
            yield return null;
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Menu));
        }

        [UnityTest]
        public IEnumerator TheScreens_AllocateNoMemory_DuringAFight()
        {
            yield return OpenFight();
            yield return new WaitForSecondsRealtime(2f);
            var update = (Action)Delegate.CreateDelegate(
                typeof(Action), _screens,
                typeof(GameScreens).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic));
            update();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 100; i++) update();
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        [UnityTest]
        public IEnumerator EveryButton_IsBigEnough_OnTheScreen_AndClearOfTheOthers(
            [Values(2400, 1920, 1440)] int width)
        {
            yield return OpenMenu();
            var settings = Object.FindAnyObjectByType<UIDocument>().panelSettings;
            var picture = new RenderTexture(width, 1080, 24);
            settings.targetTexture = picture;
            try
            {
                foreach (var name in new[] { "menu", "fight", "pause", "result", "settings", "credits", "controls" })
                {
                    var screen = _panel.Q(name);
                    screen.style.display = DisplayStyle.Flex;
                    screen.style.translate = new Translate(0f, 0f);
                    if (name == "fight") Hud().style.display = DisplayStyle.Flex;
                    for (var i = 0; i < 3; i++) yield return null;
                    CheckButtons(screen, _panel.Q("screens-safe-area").worldBound);
                    if (name == "fight") CheckPauseButton();
                    screen.style.display = DisplayStyle.None;
                }
            }
            finally
            {
                settings.targetTexture = null;
                Object.Destroy(picture);
            }
        }

        private static void CheckButtons(VisualElement screen, Rect area)
        {
            var buttons = screen.Query(className: "button").ToList()
                .Where(button => button.resolvedStyle.display == DisplayStyle.Flex).ToList();
            Assert.That(buttons, Is.Not.Empty, screen.name);
            foreach (var button in buttons)
            {
                var bound = button.worldBound;
                Assert.That(Mathf.Min(bound.width, bound.height), Is.GreaterThanOrEqualTo(SmallestTarget), button.name);
                Assert.That(bound.xMin, Is.GreaterThan(area.xMin), button.name);
                Assert.That(bound.yMin, Is.GreaterThan(area.yMin), button.name);
                Assert.That(bound.xMax, Is.LessThan(area.xMax), button.name);
                Assert.That(bound.yMax, Is.LessThan(area.yMax), button.name);
                foreach (var other in buttons.Where(other => other != button))
                    Assert.That(bound.Overlaps(other.worldBound), Is.False, $"{button.name} and {other.name}");
            }

            foreach (var label in screen.Query<Label>().ToList())
            {
                if (label.resolvedStyle.display == DisplayStyle.None) continue;
                Assert.That(label.worldBound.yMax, Is.LessThanOrEqualTo(area.yMax), label.text);
                Assert.That(label.worldBound.xMax, Is.LessThanOrEqualTo(area.xMax), label.text);
            }
        }

        private void CheckPauseButton()
        {
            var button = _panel.Q("pause-button").worldBound;
            Assert.That(button.Overlaps(_panel.Q("stick-zone").worldBound), Is.False);
            Assert.That(button.yMin, Is.GreaterThan(_panel.Q("fighter-power").worldBound.yMax));
            foreach (var control in _panel.Query(className: "touch-button").ToList())
                Assert.That(button.Overlaps(control.worldBound), Is.False, control.name);
        }

        private IEnumerator OpenMenu(bool knowsControls = true)
        {
            _settings = new KeptSettings(knowsControls);
            yield return Arena.OpenMenu(_keyboard);
            Find();
        }

        private IEnumerator OpenFight()
        {
            _settings = new KeptSettings(knowsControls: true);
            yield return Arena.OpenFight(_keyboard);
            Find();
            _room.Match.OpponentRests = true;
        }

        private void Find()
        {
            _screens = Object.FindAnyObjectByType<GameScreens>();
            _room = Object.FindAnyObjectByType<TrainingRoom>();
            _panel = Object.FindAnyObjectByType<UIDocument>().rootVisualElement.panel.visualTree;
        }

        private (MatchPhase, int, int, int, int, GroundPosition) Snapshot() => (
            _room.Match.Phase, _room.Match.PhaseTick, _room.Match.TicksLeft, _room.Fight.Fighter.Health,
            _room.Fight.Fighter.Power, _room.Fight.Opponent.Position);

        private static AudioSource Voice() =>
            Object.FindAnyObjectByType<FightSounds>().GetComponentInChildren<AudioSource>();

        private static VisualElement Hud() => Object.FindAnyObjectByType<TrainingHud>().Root;

        /// <summary>A hand of the player's fighter, which starts on the left. The stance never holds it quite still.</summary>
        private static Transform Hand() => Object.FindObjectsByType<SkinnedMeshRenderer>()
            .SelectMany(body => body.bones).First(bone => bone.name == "Hand.R" && bone.position.x < 0f);

        private static Renderer[] Opponent() =>
            GameObject.Find("Opponent").GetComponentsInChildren<Renderer>().Where(part => part.enabled).ToArray();

        private bool Shown(string name)
        {
            for (var element = _panel.Q(name); element != null; element = element.parent)
                if (element.resolvedStyle.display == DisplayStyle.None || element.resolvedStyle.opacity == 0f) return false;
            return true;
        }

        private IEnumerator Back(GameScreen expected)
        {
            yield return Arena.Press(_keyboard, Key.Escape);
            Assert.That(_screens.Flow.Current, Is.EqualTo(expected));
            yield return new WaitForSecondsRealtime(Settled);
        }

        private IEnumerator Tap(string button)
        {
            // Not before the screen has arrived, as for a person.
            yield return new WaitForSecondsRealtime(0.3f);
            Send(Finger, TouchPhase.Began, On(button));
            yield return null;
            Send(Finger, TouchPhase.Ended, On(button));
            yield return null;
            yield return null;
        }

        private void Send(int id, TouchPhase phase, Vector2 at) =>
            InputSystem.QueueStateEvent(_screen, new TouchState { touchId = id, phase = phase, position = at });

        /// <summary>The middle of an element, in screen pixels from the bottom left.</summary>
        private Vector2 On(string name)
        {
            var center = _panel.Q(name).worldBound.center;
            var pixelsPerUnit = Screen.height / _panel.layout.height;
            return new Vector2(center.x * pixelsPerUnit, Screen.height - center.y * pixelsPerUnit);
        }
    }
}
