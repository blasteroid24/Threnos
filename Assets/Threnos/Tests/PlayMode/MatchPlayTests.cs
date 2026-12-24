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
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Threnos.Tests
{
    /// <summary>Plays matches in the arena, as a player sees them.</summary>
    public sealed class MatchPlayTests
    {
        private const int KickRange = 1100;

        private Keyboard _keyboard;
        private Mouse _mouse;
        private Touchscreen _screen;
        private TrainingRoom _room;
        private VisualElement _hud;
        private bool _devTools;
        private KeptSettings _settings;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        [UnitySetUp]
        public IEnumerator OpenTheArena()
        {
            _devTools = DevTools.AreOn;
            DevTools.AreOn = false;

            // Without a focused window, as in tools/test.sh, the Input System would ignore the keyboard.
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _screen = InputSystem.AddDevice<Touchscreen>();
            _settings = new KeptSettings(knowsControls: true);
            yield return Arena.OpenFight(_keyboard);
            _room = Object.FindAnyObjectByType<TrainingRoom>();
            _room.Match.OpponentRests = true;
            _hud = Object.FindAnyObjectByType<TrainingHud>().Root.panel.visualTree;
        }

        [TearDown]
        public void RestoreInput()
        {
            DevTools.AreOn = _devTools;
            _settings.PutBack();
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_mouse);
            InputSystem.RemoveDevice(_screen);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        [UnityTest]
        public IEnumerator Round_IsAnnounced_ThenTheClockRuns()
        {
            Assert.That(Text("announcement-word"), Is.EqualTo("ROUND 1"));
            Assert.That(Text("clock"), Is.EqualTo("60"));
            Assert.That(_hud.Query(className: "practice-only").ToList(), Is.Empty);

            yield return Until(MatchPhase.Fighting);
            yield return null;
            Assert.That(Text("announcement-word"), Is.EqualTo("FIGHT"));
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(Text("clock"), Is.EqualTo("59"));
            Assert.That(_hud.Q("announcement").ClassListContains("announcement--shown"), Is.False);
        }

        [UnityTest]
        public IEnumerator PowerBar_StartsFull_DropsWithASpecial_AndFillsByItself()
        {
            yield return Until(MatchPhase.Fighting);
            var bar = _hud.Q<FightBar>("fighter-power");
            Assert.That(bar.Value, Is.EqualTo(1f));

            // From here it misses, so nothing else adds power.
            yield return Tap(Key.I);
            yield return new WaitForSecondsRealtime(0.7f);
            var spent = bar.Value;
            Assert.That(spent, Is.LessThan(0.03f));
            yield return new WaitForSecondsRealtime(2f);
            Assert.That(bar.Value - spent, Is.EqualTo(0.04f).Within(0.015f));
        }

        [UnityTest]
        public IEnumerator Knockout_LaysTheOpponentDown_AndTheNextRoundStandsThemUp()
        {
            yield return Until(MatchPhase.Fighting);
            KickDownTo(20);
            yield return Tap(Key.K);
            yield return Until(MatchPhase.RoundOver);
            yield return new WaitForSecondsRealtime(2f);
            Assert.That(Text("announcement-word"), Is.EqualTo("K.O."));
            Assert.That(Text("announcement-detail"), Is.EqualTo("MARROW QUILL WINS"));
            Assert.That(_hud.Q("fighter-rounds").Query(className: "round--won").ToList(), Has.Count.EqualTo(1));
            var opponent = GameObject.Find("Opponent").transform;
            Assert.That(HeightOf(opponent, "Head"), Is.LessThan(0.35f));
            Assert.That(HeightOf(opponent, "Hips"), Is.LessThan(0.35f));

            yield return Until(MatchPhase.Intro);
            yield return null;
            Assert.That(opponent.up.y, Is.GreaterThan(0.99f));
            Assert.That(HeightOf(opponent, "Head"), Is.GreaterThan(1.3f));
            Assert.That(Text("announcement-word"), Is.EqualTo("ROUND 2"));
            Assert.That(_hud.Q<FightBar>("opponent-health").Value, Is.EqualTo(1f));
        }

        /// <summary>Slow motion holds combat still on every other tick. The body has to glide through those ticks, or the
        /// fall is seen at half the frame rate.</summary>
        [UnityTest]
        public IEnumerator KnockoutInSlowMotion_MovesTheBodyOnEveryTick()
        {
            yield return Until(MatchPhase.Fighting);
            KickDownTo(20);
            _room.enabled = false;
            var tick = TickOf(_room);
            var fight = _room.Fight;
            _room.Match.Tick(new FighterInput(FighterButtons.Heavy, FighterButtons.Heavy));
            while (fight.Opponent.Action != FighterAction.Down) tick();
            while (fight.HitStop > 0) tick();

            var bones = GameObject.Find("Opponent").GetComponentInChildren<SkinnedMeshRenderer>().bones
                .Where(bone => !bone.name.StartsWith("Braid")).ToArray();
            var before = bones.Select(bone => bone.position).ToArray();
            var moved = new List<float>();
            for (var i = 0; i < 2 * Fight.KnockoutSlowTicks; i++)
            {
                tick();
                moved.Add(bones.Select((bone, b) => Vector3.Distance(bone.position, before[b])).Average());
                for (var b = 0; b < bones.Length; b++) before[b] = bones[b].position;
            }

            // The first ticks still ease out of the stagger.
            for (var i = 12; i < moved.Count; i++)
                Assert.That(moved[i], Is.GreaterThan(moved[i - 1] * 0.4f), $"The body stood still on slow tick {i}.");

            // Back at full speed a tick is worth two slow ones. More than that, and the fall skips a piece.
            tick();
            var next = bones.Select((bone, b) => Vector3.Distance(bone.position, before[b])).Average();
            Assert.That(next, Is.LessThan(moved[^1] * 2.5f), "The body jumped when the slow motion ended.");
        }

        /// <summary>Somebody who wins with a finisher goes on moving in the slow motion too.</summary>
        [UnityTest]
        public IEnumerator KnockoutByAFinisher_MovesTheWinnerOnEveryTick()
        {
            yield return Until(MatchPhase.Fighting);
            KickDownTo(20);
            _room.enabled = false;
            var tick = TickOf(_room);
            var fight = _room.Fight;
            fight.FillPower();
            _room.Match.Tick(new FighterInput(FighterButtons.Special, FighterButtons.Special));
            while (fight.Opponent.Action != FighterAction.Down) tick();
            while (fight.HitStop > 0) tick();
            Assert.That(fight.Fighter.Action, Is.EqualTo(FighterAction.Finisher));

            var view = (FighterView)typeof(TrainingRoom)
                .GetField("_fighterView", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_room);
            var hand = view.GetComponentInChildren<SkinnedMeshRenderer>().bones.Single(bone => bone.name == "Hand.R");
            var before = hand.position;
            var moved = new List<float>();
            for (var i = 0; i < 2 * Fight.KnockoutSlowTicks; i++)
            {
                tick();
                moved.Add(Vector3.Distance(hand.position, before));
                before = hand.position;
            }

            var waiting = moved.Where((_, i) => i % 2 == 0).Sum();
            var advancing = moved.Where((_, i) => i % 2 == 1).Sum();
            Assert.That(waiting, Is.InRange(advancing * 0.5f, advancing * 2f));
        }

        [UnityTest]
        public IEnumerator Announcer_SpeaksAtTheStart_AndAtAKnockout()
        {
            var voice = Object.FindAnyObjectByType<FightSounds>().GetComponentInChildren<AudioSource>();
            Assert.That(voice.isPlaying, Is.False);
            yield return Until(MatchPhase.Fighting);
            yield return null;
            Assert.That(voice.isPlaying, Is.True);

            yield return new WaitForSecondsRealtime(2f);
            Assert.That(voice.isPlaying, Is.False);
            _room.Fight.HurtFighter(1000);
            yield return Until(MatchPhase.RoundOver);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(voice.isPlaying, Is.True);
        }

        [UnityTest]
        public IEnumerator Rematch_WorksWithEnter()
        {
            yield return LoseTheMatch();
            yield return Tap(Key.Enter);
            yield return ExpectANewMatch();
        }

        [UnityTest]
        public IEnumerator Rematch_WorksWithTheMouse()
        {
            yield return LoseTheMatch();
            var at = OnRematch();
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = at });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = at }.WithButton(MouseButton.Left));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = at });
            yield return null;
            yield return ExpectANewMatch();
        }

        [UnityTest]
        public IEnumerator Rematch_WorksWithAFinger()
        {
            yield return LoseTheMatch();
            var at = OnRematch();
            InputSystem.QueueStateEvent(
                _screen, new TouchState { touchId = 1, phase = TouchPhase.Began, position = at });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(
                _screen, new TouchState { touchId = 1, phase = TouchPhase.Ended, position = at });
            yield return null;
            yield return ExpectANewMatch();
        }

        /// <summary>The fight is ticked by hand here, so the kick is always on its way while the picture is looked at.</summary>
        [UnityTest]
        public IEnumerator HoldingBack_PutsBothForearmsUpInFrontOfTheFace_BeforeTheStrikeArrives()
        {
            const float LeastRise = 0.17f;
            const int TicksBeforeTheHit = 12;

            yield return Until(MatchPhase.Fighting);
            _room.enabled = false;
            var fight = _room.Fight;
            var view = Object.FindObjectsByType<FighterView>().Single(v => v.name == "Marrow" && v.transform.parent == null);
            while (fight.Distance > KickRange) fight.Tick(new FighterInput(FighterButtons.Forward, FighterButtons.None));

            for (var i = 0; i < TicksBeforeTheHit; i++)
            {
                var kick = i == 0 ? FighterButtons.Heavy : FighterButtons.None;
                fight.Tick(new FighterInput(FighterButtons.Back, FighterButtons.None), new FighterInput(kick, kick));
                view.ShowTick(fight, fight.Fighter);
                yield return null;
            }

            Assert.That(fight.Fighter.Action, Is.EqualTo(FighterAction.Guard));
            var bones = view.GetComponentInChildren<SkinnedMeshRenderer>().bones;
            Vector3 Bone(string name) => bones.Single(bone => bone.name == name).position;
            var forward = view.transform.rotation * Vector3.forward;
            foreach (var side in new[] { ".L", ".R" })
            {
                var hand = Bone("Hand" + side);
                Assert.That(hand.y - Bone("LowerArm" + side).y, Is.GreaterThan(LeastRise));
                Assert.That(hand.y, Is.GreaterThan(Bone("Neck").y));
                Assert.That(Vector3.Dot(hand - Bone("Head"), forward), Is.GreaterThan(0f));
            }

            fight.Tick(new FighterInput(FighterButtons.Back, FighterButtons.None), default);
            fight.Tick(new FighterInput(FighterButtons.Back, FighterButtons.None), default);
            Assert.That(fight.Fighter.Action, Is.EqualTo(FighterAction.BlockStun));
        }

        [UnityTest]
        public IEnumerator Opponent_WalksUp_AndHurtsAPlayerWhoOnlyStandsThere()
        {
            _room.Match.OpponentRests = false;
            yield return Until(MatchPhase.Fighting);
            var opponent = GameObject.Find("Opponent").transform;
            var start = opponent.position;
            var end = Time.realtimeSinceStartup + 15f;
            while (_room.Fight.Fighter.TotalDamage == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "It never landed a hit.");
                yield return null;
            }

            yield return null;
            Assert.That(Vector3.Distance(start, opponent.position), Is.GreaterThan(0.3f));
            Assert.That(_hud.Q<FightBar>("fighter-health").Value, Is.LessThan(1f));
            Assert.That(_hud.Q<FightBar>("opponent-health").Value, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator Knockout_LaysThePlayerDown()
        {
            yield return Until(MatchPhase.Fighting);
            _room.Fight.HurtFighter(1000);
            yield return Until(MatchPhase.RoundOver);
            yield return new WaitForSecondsRealtime(2f);
            // Both models are called Marrow too. The slash asks for the fighter at the top of the scene.
            Assert.That(HeightOf(GameObject.Find("/Marrow").transform, "Head"), Is.LessThan(0.35f));
            Assert.That(Text("announcement-detail"), Is.EqualTo("ECHO WINS"));
        }

        [UnityTest]
        public IEnumerator Fight_AllocatesNoMemory()
        {
            _room.Match.OpponentRests = false;
            yield return Until(MatchPhase.Fighting);
            yield return new WaitForSecondsRealtime(3f);
            var before = System.GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 600; i++) _room.Match.Tick(default);
            Assert.That(System.GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        /// <summary>Everything one tick shows: bodies, effects, sounds, camera and numbers, with both sides fighting.</summary>
        [UnityTest]
        public IEnumerator ShowingTheFight_AllocatesNoMemory()
        {
            _room.Match.OpponentRests = false;
            yield return Until(MatchPhase.Fighting);
            var tick = TickOf(_room);
            for (var i = 0; i < 300; i++) tick();
            var hits = 0;
            var before = System.GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 600; i++)
            {
                tick();
                if (_room.Fight.HitStop > 0) hits++;
            }

            Assert.That(System.GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
            Assert.That(hits, Is.Positive, "Nobody was hit, so this showed nothing.");
        }

        [UnityTest]
        public IEnumerator ComboCounter_ShowsFromTheSecondHit_AndGoesAway()
        {
            yield return Until(MatchPhase.Fighting);
            WalkIn();
            var counter = _hud.Q("fighter-combo");
            yield return Tap(Key.J);
            yield return UntilHits(1);
            Assert.That(counter.ClassListContains("combo--shown"), Is.False);

            yield return Tap(Key.J);
            yield return UntilHits(2);
            Assert.That(counter.ClassListContains("combo--shown"), Is.True);
            Assert.That(counter.Q<Label>(className: "combo__hits").text, Is.EqualTo("2"));
            var damage = NumberText.For(_room.Fight.Opponent.ComboDamage);
            Assert.That(_hud.Q("opponent-combo").ClassListContains("combo--shown"), Is.False);

            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(counter.Q<Label>(className: "combo__damage").text, Is.EqualTo(damage), "It never ran up to the end.");
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(counter.ClassListContains("combo--shown"), Is.False);
        }

        private IEnumerator UntilHits(int hits)
        {
            var end = Time.realtimeSinceStartup + 2f;
            while (_room.Fight.Opponent.ComboHits < hits)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), $"Hit {hits} never came.");
                yield return null;
            }

            yield return null;
        }

        private IEnumerator LoseTheMatch()
        {
            for (var round = 0; round < Match.RoundsToWin; round++)
            {
                yield return Until(MatchPhase.Fighting);
                _room.Fight.HurtFighter(1000);
                yield return Until(MatchPhase.RoundOver);
            }

            yield return Until(MatchPhase.MatchOver);
            yield return null;
            yield return null;
            Assert.That(Text("result-title"), Is.EqualTo("ECHO WINS"));

            // The buttons can be pressed once they have faded in.
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(_hud.Q("touch-controls").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        }

        private IEnumerator ExpectANewMatch()
        {
            // The old match fades out first.
            yield return Until(MatchPhase.Intro);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(_room.Match.OpponentRounds, Is.Zero);
            Assert.That(_hud.Q("result").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(_hud.Query(className: "round--won").ToList(), Is.Empty);
        }

        /// <summary>One whole tick, fight and picture, without waiting for a frame.</summary>
        private static System.Action TickOf(TrainingRoom room) => (System.Action)System.Delegate.CreateDelegate(
            typeof(System.Action), room,
            typeof(TrainingRoom).GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic));

        private static float HeightOf(Transform fighter, string bone) =>
            fighter.GetComponentInChildren<SkinnedMeshRenderer>().bones.Single(b => b.name == bone).position.y;

        /// <summary>Fights without waiting for real time, straight through the rules.</summary>
        private void KickDownTo(int health)
        {
            WalkIn();
            while (_room.Fight.Opponent.Health > health)
            {
                _room.Match.Tick(new FighterInput(FighterButtons.Heavy, FighterButtons.Heavy));
                for (var i = 0; i < 70; i++) _room.Match.Tick(default);
                WalkIn();
            }
        }

        private void WalkIn()
        {
            while (_room.Fight.Distance > KickRange)
                _room.Match.Tick(new FighterInput(FighterButtons.Forward, FighterButtons.None));
        }

        private IEnumerator Until(MatchPhase phase)
        {
            var end = Time.realtimeSinceStartup + 10f;
            while (_room.Match.Phase != phase)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), $"{phase} never came.");
                yield return null;
            }
        }

        private IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        /// <summary>In screen pixels from the bottom left.</summary>
        private Vector2 OnRematch()
        {
            var center = _hud.Q("rematch").worldBound.center;
            var pixelsPerUnit = Screen.height / _hud.panel.visualTree.layout.height;
            return new Vector2(center.x * pixelsPerUnit, Screen.height - center.y * pixelsPerUnit);
        }

        private string Text(string label) => _hud.Q<Label>(label).text;
    }
}
