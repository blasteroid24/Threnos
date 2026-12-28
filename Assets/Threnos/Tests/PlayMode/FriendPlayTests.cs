using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using Threnos.Online;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Threnos.Tests
{
    /// <summary>Goes through playing a friend with a finger. The friend and the way to them are made up.</summary>
    public sealed class FriendPlayTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const int Vesper = 1;
        private const int Tamsin = 2;
        private const int Theater = 1;
        private const int Finger = 1;
        private const float LongestMatch = 200f;

        private Keyboard _keyboard;
        private Touchscreen _screen;
        private KeptSettings _settings;
        private GameScreens _screens;
        private TrainingRoom _room;
        private ArenaStage _stage;
        private VisualElement _panel;
        private MadeUpRooms _rooms;
        private MadeUpFriend _friend;
        private MadeUpLine _friendsLine;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        [SetUp]
        public void PlugIn()
        {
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
            if (_friend != null) Object.Destroy(_friend.gameObject);
            _settings.PutBack();
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_screen);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        [UnityTest]
        public IEnumerator ARoom_WaitsForAFriend_AndBothFightWithWhatTheyChose_UntilOneHasWon()
        {
            yield return OpenFriendPage(isCreator: false, fights: true, isHere: false);
            yield return Tap("create-room");
            yield return Arena.Until(GameScreen.Room);
            yield return Frames(3);
            Assert.That(Text("room-code"), Is.EqualTo(MadeUpRooms.Code));
            Assert.That(State("other-seat"), Is.EqualTo("NOT HERE YET"));
            Assert.That(PlayerIn("own-seat"), Is.EqualTo(PlayerNames.WordsFor(_screens.Account.Progress.Name)));
            Assert.That(PlayerIn("other-seat"), Is.Empty);
            Assert.That(IsShown("share-code"), Is.True);

            _friend.Room.ChooseFighter(Vesper);
            _friend.Room.SayReady();
            _friend.enabled = true;
            yield return Tap("room-fighter-" + Tamsin);
            yield return Tap("room-arena-" + Theater);
            Assert.That((State("own-seat"), State("other-seat")), Is.EqualTo(("CHOOSING", "READY")));
            Assert.That(PlayerIn("other-seat"), Is.EqualTo(PlayerNames.WordsFor(_friend.Room.Name)));
            Assert.That(IsShown("share-code"), Is.False);
            Assert.That(_stage.Chosen, Is.Zero, "The arena comes when the fight does.");
            yield return Tap("ready");
            while (!IsShown("versus")) yield return null;
            Assert.That(WordsOf("versus-own"), Is.EqualTo(new[] { PlayerNames.WordsFor(_screens.Account.Progress.Name), "TAMSIN ROOK" }));
            Assert.That(WordsOf("versus-other"), Is.EqualTo(new[] { PlayerNames.WordsFor(_friend.Room.Name), "VESPER LUNE" }));
            Assert.That(Text("versus-arena"), Is.EqualTo("AMPHITHEATER"));
            yield return Arena.Until(GameScreen.Fight);

            Assert.That(_stage.Chosen, Is.EqualTo(Theater));
            Assert.That((_room.IsOnline, _room.Chosen), Is.EqualTo((true, Tamsin)));
            Assert.That(_room.Match, Is.SameAs(_screens.Friend.Room.Side.Match));
            Assert.That(_room.OpponentView.name, Does.StartWith("Vesper"));
            Assert.That(_room.FighterView.name, Is.EqualTo("Tamsin"));
            var look = Object.FindAnyObjectByType<ArenaLook>();
            Assert.That(_room.OpponentView.SoftShadow.sharedMaterial, Is.SameAs(look.SoftShadow));
            yield return new WaitForSecondsRealtime(1f);
            Assert.That(IsShown("connection"), Is.True);

            // One of the two can look at a page, but the fight goes on for both.
            yield return Tap("pause-button");
            var tick = _screens.Friend.Room.Side.Tick;
            yield return new WaitForSecondsRealtime(1f);
            Assert.That((_screens.Flow.Current, AudioListener.pause), Is.EqualTo((GameScreen.Pause, false)));
            Assert.That(_screens.Friend.Room.Side.Tick, Is.GreaterThan(tick + 40));
            Assert.That(IsShown("restart"), Is.False);
            yield return Tap("resume");

            var end = Time.realtimeSinceStartup + LongestMatch;
            while (_screens.Flow.Current != GameScreen.Result)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "The match never ended.");
                yield return null;
            }

            Assert.That(_screens.Friend.Room.Side.IsOver, Is.True, "A guess is no result.");
            Assert.That(Text("result-title"), Is.EqualTo("YOU LOSE"));
            Assert.That(_friend.Room.Side.Match.Outcome, Is.EqualTo(MatchOutcome.FighterWins));
            var record = _screens.Account.Progress.Total().Of("tamsin-rook");
            Assert.That((record.friendWins, record.friendLosses, record.echoLosses), Is.EqualTo((0, 1, 0)));
        }

        [UnityTest]
        public IEnumerator TypingTheLastLetter_EntersTheRoom_WhereOnlyTheFriendChoosesTheMap()
        {
            yield return OpenFriendPage(isCreator: true, fights: false);
            foreach (var letter in "7KD9QQ") yield return Tap("key-" + letter);
            yield return Frames(3);
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Friend));
            Assert.That(Text("friend-message"), Is.EqualTo("NO ROOM HAS THIS CODE"));
            Assert.That(_rooms.IsPrepared, Is.True, "They may open one of their own now.");

            // The wrong code goes away with the next letter.
            foreach (var letter in MadeUpRooms.Code) yield return Tap("key-" + letter);
            yield return Arena.Until(GameScreen.Room);
            _friend.Room.ChooseArena(Theater);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Tap("room-arena-0");
            Assert.That(_screens.Friend.Room.Arena, Is.EqualTo(Theater));
            yield return Tap("ready");
            Assert.That(State("own-seat"), Is.EqualTo("READY"));
            yield return Tap("room-fighter-" + Tamsin);
            Assert.That(State("own-seat"), Is.EqualTo("CHOOSING"), "It was something else that was agreed to.");

            yield return Tap("room-leave");
            yield return Frames(3);
            Assert.That((_screens.Flow.Current, _rooms.IsClosed), Is.EqualTo((GameScreen.Friend, true)));
            Assert.That(_friend.Room.End, Is.EqualTo(RoomEnd.OtherLeft));
            Assert.That(_rooms.IsPrepared, Is.True);
            yield return Tap("friend-back");
            yield return Arena.Until(GameScreen.Menu);
            Assert.That(_rooms.IsPrepared, Is.False, "Nobody waits in a room that was never asked for.");
        }

        [UnityTest]
        public IEnumerator WhenTheFriendLeavesTheFight_ThePlayerIsTold_AndTheComputerIsBack()
        {
            yield return OpenFriendPage(isCreator: false, fights: false);
            yield return BeginFight();
            _friend.Room.Leave();
            yield return Arena.Until(GameScreen.Friend);
            Assert.That(Text("friend-message"), Is.EqualTo("YOUR FRIEND LEFT"));
            Assert.That((_room.IsOnline, _room.StandsBy, _rooms.IsClosed), Is.EqualTo((false, true, true)));
            yield return Tap("friend-back");
            yield return Arena.Until(GameScreen.Menu);
            yield return Tap("match");
            yield return Arena.Until(GameScreen.Fight);
            Assert.That(_room.Match.Mind, Is.Not.Null);
            Assert.That(_room.OpponentView.name, Is.EqualTo("Opponent"));
            Assert.That(IsShown("connection"), Is.False);
            var tick = _room.Match.TicksLeft;
            yield return new WaitForSecondsRealtime(4f);
            Assert.That(_room.Match.TicksLeft, Is.LessThan(tick));
        }

        [UnityTest]
        public IEnumerator WhenTheTwoDisagree_ThereIsNoResult_AndTheyCanFightAgain_OrGoBackToTheRoom()
        {
            yield return OpenFriendPage(isCreator: false, fights: false);
            yield return BeginFight();
            yield return new WaitForSecondsRealtime(3f);
            _friend.Room.Side.Match.Fight.HurtFighter(1);
            yield return Arena.Until(GameScreen.Result);
            yield return Frames(3);
            Assert.That(Text("result-title"), Is.EqualTo("NO RESULT"));
            Assert.That(Text("result-note"), Is.EqualTo("THE TWO DEVICES SAW DIFFERENT FIGHTS"));
            Assert.That(_screens.Account.Progress.HasOwn, Is.False, "It counts for nobody.");

            yield return Tap("rematch");
            Assert.That(Text("rematch-word"), Is.EqualTo("WAITING"));
            _friend.Room.SayReady();
            yield return Arena.Until(GameScreen.Fight);
            Assert.That(_screens.Friend.Room.MatchNumber, Is.EqualTo(2));
            yield return new WaitForSecondsRealtime(3f);
            _friend.Room.Side.Match.Fight.HurtFighter(1);
            yield return Arena.Until(GameScreen.Result);
            yield return Tap("to-menu");
            yield return Arena.Until(GameScreen.Room);
            Assert.That((_room.StandsBy, _screens.Friend.Room.Stage), Is.EqualTo((true, RoomStage.Choosing)));
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(State("other-seat"), Is.EqualTo("LOOKING AT THE RESULT"));
        }

        /// <summary>The friend's body came with the first match. The arena it stood in is gone by the second.</summary>
        [UnityTest]
        public IEnumerator AfterAMatch_TheSameTwoCanMeetAgain_InAnotherArena()
        {
            yield return OpenFriendPage(isCreator: false, fights: false);
            _friend.Room.ChooseFighter(Vesper);
            yield return BeginFight();
            yield return new WaitForSecondsRealtime(3f);
            _friend.Room.Side.Match.Fight.HurtFighter(1);
            yield return Arena.Until(GameScreen.Result);
            yield return Tap("to-menu");
            yield return Arena.Until(GameScreen.Room);

            yield return Tap("room-arena-" + Theater);
            _friend.Room.SayReady();
            yield return Tap("ready");
            yield return Arena.Until(GameScreen.Fight);
            Assert.That((_stage.Chosen, _screens.Friend.Room.MatchNumber), Is.EqualTo((Theater, 2)));
            Assert.That(_room.OpponentView.name, Does.StartWith("Vesper"));
        }

        [UnityTest]
        public IEnumerator WhenTheMatchEndsBehindThePausePage_TheResultComesAllTheSame()
        {
            yield return OpenFriendPage(isCreator: false, fights: false);
            yield return BeginFight();
            yield return Tap("pause-button");
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Pause));
            _friend.Room.Side.Match.Fight.HurtFighter(1);
            yield return Arena.Until(GameScreen.Result);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That((IsShown("result-title"), IsShown("resume")), Is.EqualTo((true, false)));
        }

        /// <summary>It takes the longest of all steps into a room, so it must not wait until somebody wants one.</summary>
        [UnityTest]
        public IEnumerator InTheMenu_ThePlayerIsSignedInAlready_ButNoRoomIsOpenedYet()
        {
            _settings = new KeptSettings(knowsControls: true);
            yield return Arena.OpenMenu(_keyboard);
            Assert.That((NoRealRooms.Last.IsSignedIn, NoRealRooms.Last.IsPrepared), Is.EqualTo((true, false)));
        }

        [UnityTest]
        public IEnumerator TheScreens_AllocateNoMemory_DuringAnOnlineFight()
        {
            yield return OpenFriendPage(isCreator: false, fights: false);
            yield return BeginFight();
            yield return new WaitForSecondsRealtime(3f);
            var update = (Action)Delegate.CreateDelegate(typeof(Action), _screens, typeof(GameScreens).GetMethod("Update", Hidden));
            update();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 100; i++) update();
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        private IEnumerator OpenFriendPage(bool isCreator, bool fights, bool isHere = true)
        {
            _settings = new KeptSettings(knowsControls: true);
            yield return Arena.OpenMenu(_keyboard);
            _screens = Object.FindAnyObjectByType<GameScreens>();
            _room = Object.FindAnyObjectByType<TrainingRoom>();
            _stage = Object.FindAnyObjectByType<ArenaStage>();
            _panel = Object.FindAnyObjectByType<UIDocument>().rootVisualElement.panel.visualTree;
            MadeUpLine ours;
            (ours, _friendsLine) = MadeUpLine.Pair();
            _rooms = new MadeUpRooms(ours);
            _screens.Friend.Rooms = _rooms;
            _friend = MadeUpFriend.Create(_friendsLine, isCreator, _room, _stage.Arenas.Count, fights);
            _friend.enabled = isHere;
            yield return Tap("friend-entry");
            yield return Arena.Until(GameScreen.Friend);
        }

        private IEnumerator BeginFight()
        {
            yield return Tap("create-room");
            yield return Arena.Until(GameScreen.Room);
            _friend.Room.SayReady();
            yield return Tap("ready");
            yield return Arena.Until(GameScreen.Fight);
        }

        private string Text(string name) => _panel.Q<Label>(name).text;

        private string PlayerIn(string seat) => _panel.Q(seat).Q<Label>(className: "seat__player").text;

        private string State(string seat) => _panel.Q(seat).Q<Label>(className: "seat__state").text;

        private bool IsShown(string name)
        {
            for (var element = _panel.Q(name); element != null; element = element.parent)
                if (element.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        /// <summary>The player and the fighter on one side of the versus screen.</summary>
        private string[] WordsOf(string side) =>
            new[] { _panel.Q(side).Q<Label>(className: "versus__player").text, _panel.Q(side).Q<Label>(className: "versus__name").text };

        private IEnumerator Tap(string button)
        {
            // Not before the screen has arrived, as for a person.
            yield return new WaitForSecondsRealtime(0.3f);
            Send(TouchPhase.Began, On(button));
            yield return null;
            Send(TouchPhase.Ended, On(button));
            yield return Frames(3);
        }

        private void Send(TouchPhase phase, Vector2 at) =>
            InputSystem.QueueStateEvent(_screen, new TouchState { touchId = Finger, phase = phase, position = at });

        private Vector2 On(string name)
        {
            var center = _panel.Q(name).worldBound.center;
            var pixelsPerUnit = Screen.height / _panel.layout.height;
            return new Vector2(center.x * pixelsPerUnit, Screen.height - center.y * pixelsPerUnit);
        }
    }
}
