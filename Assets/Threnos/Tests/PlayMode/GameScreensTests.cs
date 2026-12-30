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
        public IEnumerator TheApp_ShowsItsName_ThenItsMaker_WhileItLoads_ThenTheMenu()
        {
            _settings = new KeptSettings(knowsControls: true);
            yield return SceneManager.LoadSceneAsync("Loading");
            var intro = Object.FindAnyObjectByType<Intro>();
            _panel = Object.FindAnyObjectByType<UIDocument>().rootVisualElement.panel.visualTree;
            yield return new WaitForSecondsRealtime(2.4f);
            Assert.That(intro.Step, Is.EqualTo(IntroStep.Name));
            Assert.That((Shown("intro-name"), Shown("intro-bell"), Shown("intro-studio")), Is.EqualTo((true, true, false)));
            CheckTheCrackMeetsTheName();

            yield return UntilStep(intro, IntroStep.Studio);
            Find();
            yield return new WaitForSecondsRealtime(1f);
            Assert.That((Shown("intro-name"), Shown("intro-studio")), Is.EqualTo((false, true)));
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Loading), "The menu waits for the words");
            Assert.That(
                _panel.Q("loading-line").resolvedStyle.display, Is.EqualTo(DisplayStyle.None),
                "It would shine through as the dark lifts");

            yield return Arena.Until(GameScreen.Menu);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(intro == null, Is.True, "It takes itself away");
            Assert.That(_panel.Q("intro"), Is.Null);
            Assert.That(Shown("menu"), Is.True);
            yield return Tap("open-settings");
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Settings));
        }

        [UnityTest]
        public IEnumerator Taps_ShortenTheIntro_ButTheMenuStillWaitsForTheGame()
        {
            _settings = new KeptSettings(knowsControls: true);
            yield return SceneManager.LoadSceneAsync("Loading");
            var intro = Object.FindAnyObjectByType<Intro>();
            var start = Time.realtimeSinceStartup;
            while (Object.FindAnyObjectByType<GameScreens>() == null)
            {
                yield return Arena.Press(_keyboard, Key.Enter);
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(5f));
            }

            Find();
            while (_screens.Flow.Current != GameScreen.Menu)
            {
                yield return Arena.Press(_keyboard, Key.Enter);
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(10f));
            }

            Assert.That(_screens.IsLoaded, Is.True);
            Assert.That(intro.Step, Is.EqualTo(IntroStep.Lifting));

            // It outlives its scene, so the next test could mistake it for its own.
            while (intro != null)
            {
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(15f), "It takes itself away");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator TheFighter_LooksAsideInTheMenu_AndFacesTheOpponentWhenTheFightBegins()
        {
            yield return OpenMenu();
            var body = _room.FighterView.transform;
            Assert.That(Vector3.Dot(body.forward, Vector3.right), Is.LessThan(-0.4f));
            yield return Tap("match");
            yield return Arena.Until(GameScreen.Fight);
            Assert.That(Vector3.Dot(body.forward, Vector3.right), Is.GreaterThan(0.9999f));
            yield return Back(GameScreen.Pause);
            yield return Tap("quit");
            yield return Arena.Until(GameScreen.Menu);
            Assert.That(Vector3.Dot(body.forward, Vector3.right), Is.LessThan(-0.4f));
        }

        [UnityTest]
        public IEnumerator APicture_ChoosesTheFighter_AndIsMarked()
        {
            yield return OpenMenu();
            Assert.That(_panel.Q("fighter-0").ClassListContains("tile--chosen"), Is.True);
            yield return Tap("fighter-1");
            Assert.That(_room.Chosen, Is.EqualTo(1));
            Assert.That(_panel.Q<Label>("menu-fighter-name").text, Is.EqualTo("VESPER LUNE"));
            Assert.That(_panel.Q("fighter-0").ClassListContains("tile--chosen"), Is.False);
            Assert.That(_panel.Q("fighter-1").ClassListContains("tile--chosen"), Is.True);
            Assert.That(new SavedSettings().Fighter, Is.EqualTo("vesper-lune"));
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
            yield return Arena.Until(GameScreen.Menu);
            Assert.That(loading != null, Is.True, "It ends with a fade, not a cut");
            yield return new WaitForSecondsRealtime(2.5f);
            Assert.That(loading == null, Is.True);
            Assert.That(Object.FindAnyObjectByType<ScreenMusic>().IsHeard, Is.True);
            Assert.That(AudioListener.volume, Is.EqualTo(0.5f));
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
        public IEnumerator Match_OpensWithEachFighterUpClose_ThenBothTakeTheirPlaces_ThenRoundOneBegins()
        {
            yield return OpenMenu();
            yield return Tap("match");
            while (!Versus.IsClosed || !Versus.IsRead) yield return null;
            while (Versus.IsShown) yield return null;
            Assert.That(_room.IsEntering, Is.True);
            Assert.That(Opponent(), Is.Not.Empty);
            var camera = Camera.main.transform;
            var (own, other) = (_room.FighterView.transform, _room.OpponentView.transform);
            var seen = OpeningScene.Part.None;
            while (_room.IsEntering)
            {
                Assert.That(Hud().resolvedStyle.opacity, Is.Zero, "Nothing lies over it.");
                var part = OpeningScene.PartAt(_room.Match.OpeningTicksLeft);
                if (part != OpeningScene.Part.Together)
                {
                    var walker = part == OpeningScene.Part.OwnShot ? own : other;
                    Assert.That(Vector3.Distance(camera.position, walker.position), Is.LessThan(4.5f), "It is near the one it shows.");
                    Assert.That(Mathf.Abs(walker.position.x), Is.GreaterThan(1.5f), "They are still on their way.");
                }

                Assert.That(part, Is.GreaterThanOrEqualTo(seen));
                seen = part;
                yield return null;
            }

            Assert.That(seen, Is.EqualTo(OpeningScene.Part.Together));
            Assert.That(_room.Match.PhaseTick, Is.LessThan(5));
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(_panel.Q<Label>("announcement-word").text, Is.EqualTo("ROUND 1"));
            Assert.That(Hud().resolvedStyle.opacity, Is.EqualTo(1f));
            Assert.That(Shown("menu"), Is.False);
            Assert.That(Shown("skip"), Is.False);
            while (_room.Match.Phase != MatchPhase.Fighting) yield return null;
            Assert.That(other.position.x - own.position.x, Is.EqualTo(Fight.DuelStartDistance * GroundSpace.MetersPerUnit).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator TheWayIn_StandsStillInAPause_AndOnlyTheSkipButtonLeavesItOut()
        {
            yield return OpenMenu();
            yield return Tap("match");
            while (!_room.IsEntering) yield return null;
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Back(GameScreen.Pause);
            var (place, ticksLeft) = (_room.FighterView.transform.position, _room.Match.OpeningTicksLeft);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That((_room.FighterView.transform.position, _room.Match.OpeningTicksLeft), Is.EqualTo((place, ticksLeft)));
            yield return Tap("resume");
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(_room.IsEntering, Is.True, "The finger that goes on does not skip it.");
            Assert.That(Shown("skip"), Is.True);

            Send(Finger, TouchPhase.Began, new Vector2(Screen.width * 0.4f, Screen.height * 0.5f));
            yield return null;
            Send(Finger, TouchPhase.Ended, new Vector2(Screen.width * 0.4f, Screen.height * 0.5f));
            yield return null;
            yield return null;
            Assert.That(_room.IsEntering, Is.True, "A touch somewhere else changes nothing.");

            yield return Tap("skip");
            Assert.That((_room.IsEntering, _room.Match.Phase), Is.EqualTo((false, MatchPhase.Intro)));
            Assert.That(_room.Match.OpeningTicksLeft, Is.Zero);
            Assert.That(_room.FighterView.transform.position.x, Is.EqualTo(-1.1f).Within(0.001f));
            yield return null;
            Assert.That(Shown("skip"), Is.False);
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
                Assert.That(_panel.Q("best-combo").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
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
            Assert.That(_panel.Q("best-combo").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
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
            Assert.That(_screens.Account.Progress.Total().Sum().echoLosses, Is.EqualTo(1));
            Assert.That(_panel.Q<Label>("result-title").text, Is.EqualTo("YOU LOSE"));
            Assert.That(Shown("pause-button"), Is.False);
            yield return Tap("to-menu");
            yield return Arena.Until(GameScreen.Menu);
        }

        [UnityTest]
        public IEnumerator TheResultPage_ShowsWhatBothDid_AndTheNextMatchCanHaveAnotherFighter()
        {
            yield return OpenFight();
            var chosen = _room.Chosen;
            for (var round = 0; round < Match.RoundsToWin; round++)
            {
                while (_room.Match.Phase != MatchPhase.Fighting) yield return null;
                _room.Fight.HurtFighter(1000);
                while (_room.Match.Phase == MatchPhase.Fighting) yield return null;
            }

            yield return Arena.Until(GameScreen.Result);
            yield return new WaitForSecondsRealtime(Settled);
            Assert.That(_panel.Q<Label>("own-damage").text, Is.EqualTo(_room.Match.FighterTally.Damage.ToString()));
            Assert.That(_panel.Q<Label>("other-damage").text, Is.EqualTo(_room.Match.OpponentTally.Damage.ToString()));
            Assert.That(_panel.Q<Label>("result-other").text, Is.EqualTo("MARROW QUILL"));
            Assert.That(Shown("result-fighters"), Is.False);

            yield return Tap("change-fighter");
            Assert.That(Shown("result-fighters"), Is.True);
            yield return Back(GameScreen.Result);
            Assert.That(Shown("result-fighters"), Is.False, "Back closes the faces first.");
            yield return Tap("change-fighter");
            yield return null;
            var next = (chosen + 1) % 6;
            yield return Tap("again-" + next);
            yield return Arena.Until(GameScreen.Fight);
            Assert.That(_room.Chosen, Is.EqualTo(next));
            Assert.That((_room.Match.FighterRounds, _room.Match.OpponentRounds), Is.EqualTo((0, 0)));
            Assert.That(_room.Match.FighterTally.Damage, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Settings_AreUsedAtOnce_AndSaved()
        {
            yield return OpenMenu();
            yield return Tap("open-settings");
            yield return new WaitForSecondsRealtime(Settled);
            yield return Tap("sound-less");
            yield return Tap("music-less");
            yield return Tap("music-less");
            yield return Tap("shake-less");
            yield return Tap("shake-less");
            yield return Tap("vibration-less");
            for (var i = 0; i < SavedSettings.MostSteps + 1; i++) yield return Tap("flashes-less");

            Assert.That(AudioListener.volume, Is.EqualTo(0.75f));
            var music = Object.FindAnyObjectByType<ScreenMusic>();
            Assert.That(music.Share, Is.EqualTo(0.5f));
            Assert.That(music.GetComponent<AudioSource>().ignoreListenerVolume, Is.True, "One setting does not change the other.");
            Assert.That(Object.FindAnyObjectByType<SideCamera>().ShakeShare, Is.EqualTo(0.5f));
            Assert.That(Object.FindAnyObjectByType<HitEffects>().FlashShare, Is.Zero);
            Assert.That(_panel.Q("flashes").Q<Label>(className: "setting__word").text, Is.EqualTo("OFF"));

            var saved = new SavedSettings();
            Assert.That((saved.Sound, saved.Music, saved.Shake, saved.Flashes, saved.Vibration), Is.EqualTo((3, 2, 2, 0, 3)));
            Assert.That(Object.FindAnyObjectByType<TrainingRoom>().Vibration.Share, Is.EqualTo(0.75f));

            // As after closing and opening the app.
            yield return Arena.OpenMenu(_keyboard);
            Assert.That(AudioListener.volume, Is.EqualTo(0.75f));
        }

        [UnityTest]
        public IEnumerator TheAccountPage_ShowsTheMatches_ANewName_AndDeletesEverything()
        {
            _settings = new KeptSettings(knowsControls: true);
            var before = new SavedProgress(PhoneMark.OfThisPhone());
            before.CountMatch("vesper-lune", againstFriend: false, isWon: true);
            before.CountMatch("vesper-lune", againstFriend: true, isWon: false);
            yield return Arena.OpenMenu(_keyboard);
            Find();
            var online = NoRealRooms.LastAccount;
            Assert.That(online.Texts, Has.Count.EqualTo(3), "The menu has saved it.");
            var achievements = NoRealRooms.LastAchievements;
            Assert.That((achievements.Unlocked, achievements.Raised), Is.EqualTo(("FIRST", "TEN:1")), "The menu has told it.");
            yield return Tap("open-settings");
            yield return Tap("open-account");
            yield return new WaitForSecondsRealtime(Settled);
            Assert.That(_panel.Q<Label>("record-echo").text, Is.EqualTo("1 WON   0 LOST"));
            Assert.That(_panel.Q<Label>("record-friends").text, Is.EqualTo("0 WON   1 LOST"));
            Assert.That(_panel.Q<Label>("player-number").text, Is.EqualTo(MadeUpAccount.FirstNumber));
            Assert.That(_panel.Q<Label>("account-state").text, Is.EqualTo("ONLY ON THIS PHONE. SIGN IN TO KEEP IT"));
            var name = _panel.Q<Label>("player-name").text;
            Assert.That((Shown("use-google"), Shown("sign-out")), Is.EqualTo((true, false)));
            achievements.Page = System.Threading.Tasks.Task.FromResult(false);
            yield return Tap("open-achievements");
            yield return null;
            Assert.That((achievements.Shows, _panel.Q<Label>("account-state").text), Is.EqualTo((1, "SIGN IN TO GOOGLE PLAY GAMES FIRST")));
            yield return Tap("use-google");
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(_panel.Q<Label>("account-state").text, Is.EqualTo("SIGNED IN WITH GOOGLE"));
            Assert.That((Shown("use-google"), Shown("sign-out")), Is.EqualTo((false, true)));
            yield return Tap("new-name");
            Assert.That(_panel.Q<Label>("player-name").text, Is.Not.EqualTo(name));
            Assert.That(_panel.Q<Label>("account-state").text, Is.EqualTo("SAVED ON THIS PHONE"));

            yield return Tap("open-deletion");
            yield return new WaitForSecondsRealtime(Settled);
            yield return Tap("deletion-back");
            Assert.That((_screens.Flow.Current, online.Texts.Count), Is.EqualTo((GameScreen.Account, 3)));
            yield return Tap("open-deletion");
            yield return new WaitForSecondsRealtime(Settled);
            yield return Tap("delete-account");
            yield return new WaitForSecondsRealtime(Settled);
            Assert.That((_screens.Flow.Current, online.Texts.Count), Is.EqualTo((GameScreen.Account, 0)));
            Assert.That(_panel.Q<Label>("account-state").text, Is.EqualTo("YOUR ACCOUNT IS DELETED"));
            Assert.That(_panel.Q<Label>("record-echo").text, Is.EqualTo("0 WON   0 LOST"));
            Assert.That((Shown("copy-number"), Shown("sign-out")), Is.EqualTo((false, false)));
            yield return Back(GameScreen.Settings);
            yield return Back(GameScreen.Menu);
            yield return Tap("match");
            yield return Arena.Until(GameScreen.Fight);
            yield return Back(GameScreen.Pause);
            yield return Tap("pause-settings");
            yield return new WaitForSecondsRealtime(Settled);
            Assert.That(Shown("open-account"), Is.False, "A fight goes on behind this page.");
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
                foreach (var name in new[] { "menu", "friend", "room", "fight", "pause", "result", "settings", "account", "deletion", "credits", "controls" })
                {
                    var screen = _panel.Q(name);
                    screen.style.display = DisplayStyle.Flex;
                    screen.style.translate = new Translate(0f, 0f);
                    if (name == "fight") Hud().style.display = DisplayStyle.Flex;
                    for (var i = 0; i < 3; i++) yield return null;
                    CheckButtons(screen, _panel.Q("screens-safe-area").worldBound);
                    if (name == "result")
                    {
                        screen.AddToClassList("result--choosing");
                        yield return null;
                        yield return null;
                        CheckButtons(screen, _panel.Q("screens-safe-area").worldBound);
                        Assert.That(ButtonsIn(screen).Select(button => button.name), Has.Member("result-fighters"));
                        Assert.That(screen.Query(className: "tile").ToList().Count(tile => tile.name.StartsWith("again-")), Is.EqualTo(6));
                        screen.RemoveFromClassList("result--choosing");
                    }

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

        /// <summary>The longest page of all. It has to hold for whoever has the most to say, with fingers and with keys.</summary>
        [UnityTest]
        public IEnumerator TheMovesOfEveryFighter_FitOnThePage([Values(2400, 1920, 1440)] int width, [Values] bool hasTouch)
        {
            yield return OpenMenu();
            _screens.enabled = false;
            var settings = Object.FindAnyObjectByType<UIDocument>().panelSettings;
            var picture = new RenderTexture(width, 1080, 24);
            settings.targetTexture = picture;
            try
            {
                var screen = _panel.Q("controls");
                screen.style.display = DisplayStyle.Flex;
                screen.style.translate = new Translate(0f, 0f);
                foreach (var root in _panel.Query(className: "touch").ToList()) root.RemoveFromClassList("touch");
                _panel.EnableInClassList("touch", hasTouch);
                _panel.AddToClassList("learning");
                foreach (var fighter in _room.Fighters)
                {
                    var list = new MoveList(FighterFile.Parse(fighter.File.text), Object.FindAnyObjectByType<TrainingHud>().Texts);
                    new MoveListView(screen).Show(list, fighter.NotePicture);
                    for (var i = 0; i < 3; i++) yield return null;
                    Assert.That(ButtonsIn(screen), Has.Count.EqualTo(2), "The way back and the way on");
                    Assert.That(screen.Q(className: "move__icon").resolvedStyle.display == DisplayStyle.Flex, Is.EqualTo(hasTouch));
                    CheckButtons(screen, _panel.Q("screens-safe-area").worldBound);
                    var end = screen.Q("moves").worldBound.yMax;
                    Assert.That(screen.Q(className: "page__title").worldBound.yMin, Is.GreaterThanOrEqualTo(_panel.Q("screens-safe-area").worldBound.yMin));
                    foreach (var button in ButtonsIn(screen)) Assert.That(button.worldBound.yMin, Is.GreaterThanOrEqualTo(end), fighter.Scene);
                    foreach (var column in new[] { "strikes", "specials" })
                    {
                        var lines = screen.Q(column).Children().Select(line => line.worldBound).ToArray();
                        for (var i = 1; i < lines.Length; i++)
                            Assert.That(lines[i].yMin, Is.GreaterThanOrEqualTo(lines[i - 1].yMax - 0.5f), $"{fighter.Scene}, {column} {i}");
                        Assert.That(lines[lines.Length - 1].yMax, Is.LessThanOrEqualTo(end + 0.5f), fighter.Scene);
                        foreach (var word in screen.Q(column).Query<Label>().ToList().Where(word => word.resolvedStyle.display == DisplayStyle.Flex))
                            Assert.That(word.worldBound.yMax, Is.LessThanOrEqualTo(word.parent.worldBound.yMax + 0.5f), $"{fighter.Scene}: {word.text}");
                    }
                }
            }
            finally
            {
                _panel.RemoveFromClassList("touch");
                _panel.RemoveFromClassList("learning");
                settings.targetTexture = null;
                Object.Destroy(picture);
            }
        }

        /// <summary>The light runs down the bell and into the O. In the logo, its crack is at 77% of the width.</summary>
        private void CheckTheCrackMeetsTheName()
        {
            var name = _panel.Q("intro-name").worldBound;
            var bell = _panel.Q("intro-bell").worldBound;
            var screen = _panel.Q("intro").worldBound;
            Assert.That(name.center.x, Is.EqualTo(screen.center.x).Within(1f));
            Assert.That(name.center.y, Is.EqualTo(screen.center.y).Within(1f));
            Assert.That(bell.xMin, Is.LessThanOrEqualTo(screen.xMin + 1f));
            Assert.That(bell.xMax, Is.GreaterThanOrEqualTo(screen.xMax - 1f));
            var crackInBell = (name.xMin + 0.77f * name.width - bell.xMin) / bell.width;
            Assert.That(crackInBell, Is.InRange(0.60f, 0.65f));
        }

        private static IEnumerator UntilStep(Intro intro, IntroStep step)
        {
            var end = Time.realtimeSinceStartup + 15f;
            while (intro.Step != step)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), $"{step} never came");
                yield return null;
            }
        }

        /// <summary>Those that are shown. The faces on the result page only come when they are asked for.</summary>
        private static List<VisualElement> ButtonsIn(VisualElement screen) => screen.Query(className: "button").ToList()
            .Where(button => button.resolvedStyle.display == DisplayStyle.Flex
                && button.parent.resolvedStyle.display == DisplayStyle.Flex).ToList();

        private static void CheckButtons(VisualElement screen, Rect area)
        {
            var buttons = ButtonsIn(screen);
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

        [UnityTest]
        public IEnumerator APicture_IsHeard_WhenItIsChosen([Values("fighter-1", "arena-1")] string picture)
        {
            yield return OpenMenu();
            var buttons = Object.FindAnyObjectByType<ButtonSounds>();
            var voice = buttons.GetComponent<AudioSource>();
            // The real tick is over within two frames, so a longer sound stands in for it.
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var longer = typeof(ButtonSounds).GetField("_fight", hidden).GetValue(buttons);
            typeof(ButtonSounds).GetField("_move", hidden).SetValue(buttons, longer);
            Assert.That(voice.isPlaying, Is.False);
            yield return Tap(picture);
            Assert.That(voice.isPlaying, Is.True);
        }

        /// <summary>A pause silences the fight, but its own buttons still answer.</summary>
        [UnityTest]
        public IEnumerator Buttons_AreHeard_EvenWhileTheFightIsPaused()
        {
            yield return OpenFight();
            var buttons = Object.FindAnyObjectByType<ButtonSounds>().GetComponent<AudioSource>();
            while (buttons.isPlaying) yield return null;

            yield return Tap("pause-button");
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Pause));
            Assert.That((AudioListener.pause, buttons.isPlaying), Is.EqualTo((true, true)));
            yield return new WaitForSecondsRealtime(1f);
            Assert.That(buttons.isPlaying, Is.False, "It has to play to its end, not wait for the fight.");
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

        private VersusView Versus => ((ScreensView)typeof(GameScreens)
            .GetField("_view", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_screens)).Versus;

        private static VisualElement Hud() => Object.FindAnyObjectByType<TrainingHud>().Root;

        /// <summary>A hand of the player's fighter, which starts on the left. The stance never holds it quite still.</summary>
        private static Transform Hand() => Object.FindObjectsByType<SkinnedMeshRenderer>()
            .SelectMany(body => body.bones).First(bone => bone.name == "Hand.R" && bone.position.x < 0f);

        private static Renderer[] Opponent() =>
            Object.FindObjectsByType<FighterView>().Where(view => view.name == "Opponent")
                .SelectMany(view => view.GetComponentsInChildren<Renderer>()).Where(part => part.enabled).ToArray();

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
