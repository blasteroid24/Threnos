using System;
using System.Collections;
using System.Collections.Generic;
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
    /// <summary>Chooses Vesper in the menu and fights with him in the arena, ticked by hand.</summary>
    public sealed class VesperPlayTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const FighterButtons None = FighterButtons.None;
        private const float OpponentRadius = 0.18f;

        /// <summary>Meters from the wrist to the joint of the foot. Both have flesh around them.</summary>
        private const float MostGapToThePalm = 0.2f;

        /// <summary>Meters from a wrist or an ankle to the nearest joint of Echo. The flesh of both is in between.</summary>
        private const float MostGapToAJoint = 0.27f;

        /// <summary>All of Full Moon with the catch before it and the freezes in it.</summary>
        private const int FinisherTicks = 480;

        /// <summary>48 dp on a phone that is 360 dp high, where the screen is 1080 units high.</summary>
        private const float SmallestTarget = 144f;

        private Keyboard _keyboard;
        private GameScreens _screens;
        private TrainingRoom _room;
        private VisualElement _panel;
        private KeptSettings _settings;
        private Action _tick;
        private bool _devTools;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        private FighterState Vesper => _room.Fight.Fighter;
        private FighterState Echo => _room.Fight.Opponent;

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
        public IEnumerator ThePictures_SwapTheFigureTheNameAndTheLine_AndTheChoiceIsKept()
        {
            ExpectChosen("Marrow", "MARROW QUILL", "Close-range striker");
            foreach (var picture in new[] { "fighter-0", "fighter-1" })
            {
                Assert.That(_panel.Q(picture).layout.width, Is.GreaterThanOrEqualTo(SmallestTarget));
                Assert.That(_panel.Q(picture).layout.height, Is.GreaterThanOrEqualTo(SmallestTarget));
            }

            Press("fighter-1");
            yield return Arena.Until(GameScreen.Menu);
            yield return null;
            ExpectChosen("Vesper", "VESPER LUNE", "Counter fighter");
            Press("fighter-0");
            yield return Arena.Until(GameScreen.Menu);
            yield return null;
            ExpectChosen("Marrow", "MARROW QUILL", "Close-range striker");
            Press("fighter-1");
            yield return Arena.Until(GameScreen.Menu);
            yield return null;
            ExpectChosen("Vesper", "VESPER LUNE", "Counter fighter");

            yield return Arena.OpenMenu(_keyboard);
            Find();
            ExpectChosen("Vesper", "VESPER LUNE", "Counter fighter");
        }

        [UnityTest]
        public IEnumerator OnlyVesper_HasTheMoon_AndHisOwnPageOfMoves()
        {
            yield return null;
            Assert.That(_panel.Q<StoreMoon>().resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(_panel.Q("moves-marrow-quill").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(_panel.Q("moves-vesper-lune").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));

            Press("fighter-1");
            yield return null;
            Assert.That(_panel.Q<StoreMoon>().resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(_panel.Q("power-lantern").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(_panel.Q("moves-marrow-quill").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            var page = _panel.Q("moves-vesper-lune");
            Assert.That(page.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(page.Q<Label>("special-1-name").text, Is.EqualTo("STILL WATER"));
            Assert.That(page.Q<Label>("special-1-presses").text, Is.EqualTo("Down + Special"));
            Assert.That(page.Q<Label>("special-2-presses").text, Is.EqualTo("Forward + Special"));
            Assert.That(page.Q<Label>("special-3-presses").text, Is.EqualTo("Special button"));
            Assert.That(page.Q<Label>("special-3-cost").text, Is.EqualTo("100 POWER"));
        }

        [UnityTest]
        public IEnumerator Match_KeepsVesper_AgainstTheSameEcho_AlsoAfterGoingBackToTheMenu()
        {
            yield return Fight();
            Assert.That(_panel.Q<Label>("fighter-name").text, Is.EqualTo("VESPER LUNE"));
            Assert.That(_panel.Q<Label>("opponent-name").text, Is.EqualTo("ECHO"));
            Assert.That(Echo.Data.Name, Is.EqualTo("Marrow Quill"));
            Assert.That(_panel.Q("fighter-rounds").childCount, Is.EqualTo(Match.RoundsToWin));

            _room.enabled = true;
            Press("pause-button");
            Press("quit");
            yield return Arena.Until(GameScreen.Menu);
            ExpectChosen("Vesper", "VESPER LUNE", "Counter fighter");
        }

        [UnityTest]
        public IEnumerator AGuardedKick_LightsTheMoonOnTheBodyAndTheScreen_AndTheHum_UntilTheAnswer()
        {
            yield return Fight();
            var moon = _panel.Q<StoreMoon>();
            var hum = Object.FindAnyObjectByType<FightSounds>().GetComponentsInChildren<AudioSource>()
                .Single(source => source.clip != null && source.clip.name == "vesper-hum");
            Assert.That((MoonLight(), moon.Share, hum.isPlaying), Is.EqualTo((0f, 0f, false)));

            Store();
            Assert.That(MoonLight(), Is.EqualTo(0.88f).Within(0.01f));
            Assert.That(moon.Share, Is.EqualTo(0.8f).Within(0.01f));
            Assert.That(hum.isPlaying, Is.True);
            yield return null;

            Tick(FighterButtons.Palm);
            Assert.That(Vesper.Move.Id, Is.EqualTo("answer"));
            for (var i = 0; i < 40; i++) Tick(None);
            Assert.That((MoonLight(), moon.Share, hum.isPlaying), Is.EqualTo((0f, 0f, false)));
        }

        [UnityTest]
        public IEnumerator EveryStrike_TouchesEcho_FromAsFarAsItHits()
        {
            // Fists and soles end 7 to 9 cm past the last joint, and an elbow is padded by 5.
            const float LeastGap = 0f;
            const float MostGap = 0.14f;

            yield return Fight();
            var wrong = new List<string>();
            Try("lead-jab", "Hand.L", FighterButtons.Light);
            Try("side-kick", "Foot.L", FighterButtons.Heavy);
            Try("low-kick", "Foot.R", FighterButtons.Down | FighterButtons.Heavy);
            Try("palm", "Hand.R", FighterButtons.Palm);
            Try("uppercut", "Hand.R", FighterButtons.Forward | FighterButtons.Palm);
            Try("leg-sweep", "Foot.R", FighterButtons.Down | FighterButtons.Palm);
            Try("hook", "Hand.R", FighterButtons.Light, FighterButtons.Light);
            Try("short-elbow", "LowerArm.R", FighterButtons.Light, FighterButtons.Light, FighterButtons.Light);
            Try("crescent-kick", "Foot.R", FighterButtons.Heavy, FighterButtons.Heavy);
            Assert.That(wrong, Is.Empty);

            void Try(string id, string joint, params FighterButtons[] presses)
            {
                var first = Vesper.Data.FindStarter(
                    presses[0] & FighterButtons.Attacks, presses[0] & FighterButtons.Directions);
                Rest();
                _room.Fight.Reset();
                // A second kick has to reach somebody whom the first one pushed away.
                StandAt(presses.Length > 1 ? Mathf.Min(1400, first.Hit.Box.Reach + first.Advance + 100)
                    : first.Hit.Box.Reach + first.Advance + 100);
                var next = 0;
                for (var i = 0; i < 200; i++)
                {
                    var hits = Echo.ComboHits;
                    Tick(next == 0 || (next < presses.Length && hits == next && _room.Fight.HitStop > 0) ? presses[next++] : None);
                    if (Echo.ComboHits <= hits || Vesper.Move == null || Vesper.Move.Id != id) continue;

                    var gap = GapTo(joint);
                    if (gap < LeastGap || gap > MostGap) wrong.Add($"{id} ends {gap:F3} m from Echo");
                    return;
                }

                wrong.Add($"{id} never hit");
            }
        }

        [UnityTest]
        public IEnumerator FullMoon_TouchesEchoWithEveryBlow_AndNeverGoesAround()
        {
            yield return Fight();
            _room.Fight.FillPowerOfBoth();
            StandAt(950);
            var side = Forward();
            var joints = new[] { "Hand.R", "Foot.R", "Foot.R", "Foot.R", "Foot.R", "Hand.R" };
            var blows = 0;
            Tick(FighterButtons.Special);
            for (var i = 0; i < FinisherTicks; i++)
            {
                Tick(None);
                Assert.That(Vector3.Angle(side, Forward()), Is.LessThan(5f), "He goes around.");
                foreach (var hit in _room.Fight.Events.ToArray())
                {
                    if (hit.Kind == CombatEventKind.FinisherStrike)
                    {
                        Assert.That(GapToAnyJoint(joints[hit.Index]), Is.LessThan(MostGapToAJoint), $"Blow {hit.Index}");
                        blows++;
                    }
                    else if (hit.Kind == CombatEventKind.FinisherBurst)
                    {
                        Assert.That(GapToAnyJoint("Hand.R"), Is.LessThan(MostGapToAJoint), "The landing");
                    }
                }
            }

            Assert.That(blows, Is.EqualTo(6));
            Assert.That(Vesper.Action, Is.EqualTo(FighterAction.Idle));
        }

        /// <summary>Between two pictures of one shot no hand and no foot may be somewhere else.</summary>
        [UnityTest]
        public IEnumerator FullMoon_MovesNoLimbInAJump()
        {
            const float MostMetersPerTick = 0.65f;
            var cuts = new[] { MoonfallShots.Moon, MoonfallShots.FromBelow, MoonfallShots.Kick, MoonfallShots.Silence,
                MoonfallShots.Face, MoonfallShots.Fall, MoonfallShots.Burst };
            yield return Fight();
            _room.Fight.FillPowerOfBoth();
            StandAt(950);
            var limbs = new[] { "Hand.L", "Hand.R", "Foot.L", "Foot.R", "Head" };
            var bones = limbs.Select(Bone).Concat(limbs.Select(EchoBone)).ToArray();
            Tick(FighterButtons.Special);
            while (Vesper.Action != FighterAction.Finisher) Tick(None);
            while (Vesper.Action == FighterAction.Finisher)
            {
                var before = bones.Select(bone => bone.position).ToArray();
                Tick(None);
                if (cuts.Contains(Vesper.Frame)) continue;
                for (var i = 0; i < bones.Length; i++)
                    Assert.That(
                        Vector3.Distance(before[i], bones[i].position), Is.LessThan(MostMetersPerTick),
                        $"{(i < limbs.Length ? "Vesper" : "Echo")} {bones[i].name} at {Vesper.Frame}");
            }
        }

        [UnityTest]
        public IEnumerator FullMoon_LeavesTheArena_AndPutsEverythingBack()
        {
            yield return Fight();
            _room.Fight.FillPowerOfBoth();
            StandAt(950);
            var moon = Figure().GetComponentInChildren<Moonfall>();
            var camera = Object.FindAnyObjectByType<SideCamera>().Camera;
            var fieldOfView = camera.fieldOfView;
            var arena = Object.FindObjectsByType<Renderer>().Where(part => part.gameObject.scene != _room.gameObject.scene).ToArray();
            Assert.That(arena, Is.Not.Empty);
            Tick(FighterButtons.Special);
            while (Vesper.Action != FighterAction.Finisher) Tick(None);
            while (Vesper.Action == FighterAction.Finisher)
            {
                var isInSky = Vesper.Frame is >= MoonfallShots.Moon and < MoonfallShots.Fall;
                Assert.That(arena.All(part => part.forceRenderingOff == isInSky), Is.True, $"Arena at {Vesper.Frame}");
                if (isInSky) Assert.That(moon.ShowsMoon, Is.True, $"Moon at {Vesper.Frame}");
                Assert.That(moon.ShowsMoon && moon.ShowsPieces, Is.False, $"Whole and broken at {Vesper.Frame}");
                Tick(None);
            }

            Assert.That(moon.ShowsMoon || moon.ShowsPieces, Is.False);
            Assert.That(camera.fieldOfView, Is.EqualTo(fieldOfView).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator FullMoon_AllocatesNoMemory()
        {
            yield return Fight();
            Finish();
            Rest();
            var before = GC.GetAllocatedBytesForCurrentThread();
            Finish();
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);

            void Finish()
            {
                _room.Fight.FillPowerOfBoth();
                StandAt(950);
                Tick(FighterButtons.Special);
                for (var i = 0; i < FinisherTicks; i++) Tick(None);
            }
        }

        /// <summary>However he moves and wherever he stops, a foot on the floor stays where it is.</summary>
        [UnityTest]
        public IEnumerator HisFeet_NeverSlide_WhileHeMovesByHimself()
        {
            const float OnTheFloor = 0.006f;
            const float MostSlide = 0.02f;
            yield return Fight();
            StandAt(2600);
            var toes = new[] { Bone("Toes.L"), Bone("Toes.R") };
            var rest = toes.Min(toe => toe.position.y);
            var before = new Vector3[2];
            var place = "";
            var wrong = new List<string>();

            // Stopping early and late catches the feet in every phase of a step.
            for (var ticks = 3; ticks < 36; ticks += 4)
            {
                Move("walks", ticks, FighterButtons.Forward);
                Move("walks back", ticks, FighterButtons.Back);
            }

            Move("steps left", 1, FighterButtons.SidestepLeft);
            Move("steps right", 1, FighterButtons.SidestepRight);
            Dash("dashes", FighterButtons.Forward);
            Dash("dashes back", FighterButtons.Back);
            Assert.That(wrong, Is.Empty);

            void Dash(string name, FighterButtons way)
            {
                Move(name, 2, way, 2);
                Move(name, 2, way);
            }

            void Move(string name, int ticks, FighterButtons way, int stands = 40)
            {
                for (var i = 0; i < ticks + stands; i++)
                {
                    for (var foot = 0; foot < 2; foot++) before[foot] = toes[foot].position;
                    place = $"{name} for {ticks}, tick {i + 1}";
                    var press = i < ticks ? way : None;
                    _held(press);
                    _pressed(i == 0 ? press & ~FighterButtons.Directions : None);
                    _tick();
                    for (var foot = 0; foot < 2; foot++)
                    {
                        var (last, now) = (before[foot], toes[foot].position);
                        if (Mathf.Max(last.y, now.y) > rest + OnTheFloor) continue;
                        last.y = now.y;
                        var slid = Vector3.Distance(last, now);
                        if (slid > MostSlide) wrong.Add($"{toes[foot].name} {slid * 100f:F1} cm, {place}");
                    }
                }
            }
        }

        /// <summary>Combat pushes the body along under a strike, and the foot that carries it still stays where it is.</summary>
        [UnityTest]
        public IEnumerator HisFeet_NeverSlide_InAStrike()
        {
            const float OnTheFloor = 0.006f;
            const float MostSlide = 0.02f;
            yield return Fight();
            var toes = new[] { Bone("Toes.L"), Bone("Toes.R") };
            var rest = toes.Min(toe => toe.position.y);
            var wrong = new List<string>();
            foreach (var distance in new[] { 850, 1100, 2600 })
            {
                Strike(distance, FighterButtons.Light, FighterButtons.Light, FighterButtons.Light);
                Strike(distance, FighterButtons.Heavy, FighterButtons.Heavy);
                Strike(distance, FighterButtons.Down | FighterButtons.Heavy);
                Strike(distance, FighterButtons.Palm);
                Strike(distance, FighterButtons.Forward | FighterButtons.Palm);
                Strike(distance, FighterButtons.Down | FighterButtons.Palm);
            }

            Assert.That(wrong, Is.Empty);

            void Strike(int distance, params FighterButtons[] presses)
            {
                Rest();
                _room.Fight.Reset();
                StandAt(distance);
                var next = 0;
                for (var i = 0; i < 90; i++)
                {
                    var (left, right) = (toes[0].position, toes[1].position);
                    var hits = Echo.ComboHits;
                    Tick(next == 0 || (next < presses.Length && hits == next && _room.Fight.HitStop > 0) ? presses[next++] : None);
                    var place = $"{distance} mm, press {next} of {presses[0]}, tick {i + 1}, {Vesper.Move?.Id} {Vesper.Frame}";
                    Look(toes[0], left, place);
                    Look(toes[1], right, place);
                }
            }

            void Look(Transform toe, Vector3 last, string place)
            {
                var now = toe.position;
                if (Mathf.Max(last.y, now.y) > rest + OnTheFloor) return;
                last.y = now.y;
                var slid = Vector3.Distance(last, now);
                if (slid > MostSlide) wrong.Add($"{toe.name} {slid * 100f:F1} cm, {place}");
            }
        }

        [UnityTest]
        public IEnumerator TheGroundToll_LaysThePalmOnTheFloor_AndRingsOnIt()
        {
            yield return Fight();
            _room.Fight.FillPowerOfBoth();
            StandAt(1000);
            var ring = Figure().GetComponentInChildren<FloorRing>();
            Tick(FighterButtons.Forward | FighterButtons.Special);
            while (Vesper.Frame < Vesper.Move.Frames.FirstActiveFrame)
            {
                Assert.That(ring.IsLit, Is.False);
                Tick(None);
            }

            Assert.That(Bone("Hand.R").position.y, Is.InRange(0.03f, 0.14f));
            Assert.That(ring.IsLit, Is.True);
            Assert.That(Echo.Action, Is.EqualTo(FighterAction.Down));
            for (var i = 0; i < 60; i++) Tick(None);
            Assert.That(ring.IsLit, Is.False);
        }

        [UnityTest]
        public IEnumerator TheAnswerAndTheGroundToll_KeepHimInHisPlace()
        {
            yield return Fight();
            foreach (var press in new[] { FighterButtons.Palm, FighterButtons.Forward | FighterButtons.Special })
            {
                Rest();
                _room.Fight.FillPowerOfBoth();
                if (press == FighterButtons.Palm) Store();
                StandAt(1300);
                var hips = Bone("Hips").position;
                Tick(press);
                while (Vesper.Action == FighterAction.Attack)
                {
                    var moved = Bone("Hips").position - hips;
                    moved.y = 0f;
                    Assert.That(moved.magnitude, Is.LessThan(0.45f), Vesper.Move.Id);
                    Tick(None);
                }
            }
        }

        /// <summary>Whoever is hit on the same tick has no move any more, but the answer still has to be drawn.</summary>
        [UnityTest]
        public IEnumerator AnAnswer_ThatTradesWithAKick_IsStillShown()
        {
            yield return Fight();
            var echo = (InputBuffer)typeof(FighterState).GetProperty("Buffer", Hidden).GetValue(Echo);
            var answer = Vesper.Data.FindMove("answer").Frames.Startup;
            var kick = Echo.Data.FindStarter(FighterButtons.Heavy, None).Frames.Startup;
            Store();
            StandAt(1000);
            for (var i = 0; i < Mathf.Max(answer, kick) + 2; i++)
            {
                var answers = i == Mathf.Max(0, kick - answer) ? FighterButtons.Palm : None;
                var kicks = i == Mathf.Max(0, answer - kick) ? FighterButtons.Heavy : None;
                _held(answers);
                _pressed(answers);
                echo.Record(new FighterInput(kicks, kicks));
                _tick();
                if (_room.Fight.Events.Count(e => e.Kind == CombatEventKind.HitLanded) == 2) yield break;
            }

            Assert.Fail("They never hit each other on the same tick.");
        }

        /// <summary>The palm has to be on the kick for the whole freeze, or the blow stops in the air.</summary>
        [UnityTest]
        public IEnumerator StillWater_HoldsTheKickInTheOpenPalm_AndTheSoundRunsUpTheArm()
        {
            yield return Fight();
            CatchAKick();
            var opponent = Object.FindObjectsByType<FighterView>().Single(view => view.name == "Opponent");
            var sound = Figure().GetComponent<ArmSound>();
            var face = Figure().GetComponent<FaceShapes>();
            var lit = 0;
            for (var held = 0; _room.Fight.HitStop > 0; held++)
            {
                Assert.That(
                    Vector3.Distance(Bone("Hand.L").position, opponent.StrikePoint), Is.LessThan(MostGapToThePalm), $"tick {held}");
                if (sound.IsLit) lit++;
                Tick(None);
            }

            Assert.That(lit, Is.GreaterThan(5));
            Assert.That(face.Shown.Shut, Is.GreaterThan(0.5f), "He listens with closed eyes.");
            Rest();
            Assert.That(sound.IsLit, Is.False);
            Assert.That(face.Shown.Shut, Is.Zero);
        }

        /// <summary>Combat lets him act at once after a catch, so the picture may not hold him back.</summary>
        [UnityTest]
        public IEnumerator AfterACatch_TheAnswerIsShownAtOnce()
        {
            yield return Fight();
            CatchAKick();
            while (_room.Fight.HitStop > 0) Tick(None);
            Tick(FighterButtons.Palm);
            Assert.That(Vesper.Move.Id, Is.EqualTo("answer"));
            var hand = Bone("Hand.R").position;
            for (var i = 0; i < 4; i++) Tick(None);
            Assert.That(Vector3.Distance(hand, Bone("Hand.R").position), Is.GreaterThan(0.1f));
            Assert.That(Figure().GetComponent<ArmSound>().IsLit, Is.True);
        }

        /// <summary>Everything one tick shows, with stores, answers, catches and tolls in it.</summary>
        [UnityTest]
        public IEnumerator ShowingTheFight_AllocatesNoMemory()
        {
            yield return Fight(rests: false);
            var seen = 0;
            Play(400);
            _room.Fight.FillPowerOfBoth();
            var before = GC.GetAllocatedBytesForCurrentThread();
            Play(900);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
            Assert.That(seen, Is.GreaterThan(2), "Nothing was stored, so this showed little.");

            void Play(int ticks)
            {
                for (var i = 0; i < ticks; i++)
                {
                    var press = Vesper.Stored > 0 && i % 7 == 0 ? FighterButtons.Palm
                        : i % 190 == 60 ? FighterButtons.Down | FighterButtons.Special
                        : i % 190 == 150 ? FighterButtons.Forward | FighterButtons.Special : None;
                    Tick(press == None ? _room.Fight.Distance > 1300 ? FighterButtons.Forward : FighterButtons.Back : press);
                    for (var e = 0; e < _room.Fight.Events.Count; e++)
                        if (_room.Fight.Events[e].Kind is CombatEventKind.HitStored or CombatEventKind.HitCaught) seen++;
                }
            }
        }

        private void Find()
        {
            _screens = Object.FindAnyObjectByType<GameScreens>();
            _room = Object.FindAnyObjectByType<TrainingRoom>();
            _panel = Object.FindAnyObjectByType<UIDocument>().rootVisualElement.panel.visualTree;
        }

        private void ExpectChosen(string figure, string name, string style)
        {
            var standing = Object.FindObjectsByType<FighterView>().Where(view => view.name != "Opponent").Select(view => view.name);
            Assert.That(standing, Is.EqualTo(new[] { figure }));
            Assert.That(_panel.Q<Label>("menu-fighter-name").text, Is.EqualTo(name));
            Assert.That(_panel.Q<Label>("menu-fighter-style").text, Is.EqualTo(style));
            Assert.That(
                Object.FindObjectsByType<MeshRenderer>().Count(ghost => ghost.name == "Afterimage" && ghost.enabled), Is.Zero);
        }

        private void Press(string button) => typeof(GameScreens).GetMethod("Press", Hidden).Invoke(_screens, new object[] { button });

        /// <summary>Starts a match with Vesper and takes the clock out of Unity's hands.</summary>
        private IEnumerator Fight(bool rests = true)
        {
            Press("fighter-1");
            yield return Arena.Press(_keyboard, Key.Enter);
            yield return Arena.Until(GameScreen.Fight);
            _room.Match.OpponentRests = rests;
            _room.enabled = false;
            _tick = (Action)Delegate.CreateDelegate(typeof(Action), _room, typeof(TrainingRoom).GetMethod("Tick", Hidden));
            _held = ControlField("_held");
            _pressed = ControlField("_pressed");
            while (_room.Match.Phase != MatchPhase.Fighting) _tick();
        }

        private Action<FighterButtons> _held;
        private Action<FighterButtons> _pressed;

        private Action<FighterButtons> ControlField(string name)
        {
            var controls = typeof(TrainingRoom).GetField("_fighterControls", Hidden).GetValue(_room);
            var field = Expression.Field(Expression.Constant(controls), name);
            var value = Expression.Parameter(typeof(FighterButtons));
            return Expression.Lambda<Action<FighterButtons>>(
                Expression.Assign(field, value), value).Compile();
        }

        private void Tick(FighterButtons buttons)
        {
            _held(buttons);
            _pressed(buttons & FighterButtons.Attacks);
            _tick();
        }

        private void Rest()
        {
            for (var i = 0; i < 200; i++) Tick(None);
        }

        private void StandAt(int distance)
        {
            while (_room.Fight.Distance > distance) Tick(FighterButtons.Forward);
            while (_room.Fight.Distance < distance - 40) Tick(FighterButtons.Back);
            for (var i = 0; i < 30; i++) Tick(None);
        }

        /// <summary>Echo kicks and Vesper guards it.</summary>
        private void Store()
        {
            StandAt(1000);
            var guard = new FighterInput(FighterButtons.Back, None);
            _room.Fight.Tick(guard, new FighterInput(FighterButtons.Heavy, FighterButtons.Heavy));
            while (Vesper.Stored == 0) _room.Fight.Tick(guard, default);
            for (var i = 0; i < 90; i++) Tick(None);
        }

        /// <summary>Echo kicks and Vesper catches it with Still Water.</summary>
        private void CatchAKick()
        {
            StandAt(1000);
            _room.Fight.FillPowerOfBoth();
            var echo = (InputBuffer)typeof(FighterState).GetProperty("Buffer", Hidden).GetValue(Echo);
            echo.Record(new FighterInput(FighterButtons.Heavy, FighterButtons.Heavy));
            for (var i = 0; i < 8; i++) Tick(None);
            Tick(FighterButtons.Down | FighterButtons.Special);
            for (var i = 0; i < 20; i++)
            {
                if (_room.Fight.Events.Any(e => e.Kind == CombatEventKind.HitCaught)) return;
                Tick(None);
            }

            Assert.Fail("Nothing was caught.");
        }

        private Vector3 Forward() => Figure().transform.forward;

        private FighterView Figure() => Object.FindObjectsByType<FighterView>().Single(view => view.name == "Vesper");

        private Transform Bone(string name) =>
            Figure().GetComponentInChildren<SkinnedMeshRenderer>().bones.Single(bone => bone.name == name);

        private Transform EchoBone(string name) => EchoBones().Single(bone => bone.name == name);

        private static Transform[] EchoBones() => Object.FindObjectsByType<FighterView>().Single(view => view.name == "Opponent")
            .GetComponentInChildren<SkinnedMeshRenderer>().bones;

        private float GapToAnyJoint(string joint)
        {
            var place = Bone(joint).position;
            return EchoBones().Min(bone => Vector3.Distance(bone.position, place));
        }

        private float MoonLight() => Figure().GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterials
            .Single(material => material.HasFloat("_Power")).GetFloat("_Power");

        /// <summary>Meters from a joint to the front of Echo's body, along the line of the strike.</summary>
        private float GapTo(string joint)
        {
            var way = GroundSpace.ToWorld(Vesper.Position.To(Echo.Position)).normalized;
            return Vector3.Dot(GroundSpace.ToWorld(Echo.Position) - Bone(joint).position, way) - OpponentRadius;
        }
    }
}
