using System;
using System.Collections.Generic;
using Threnos.Combat;
using Threnos.Online;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Threnos.Game
{
    /// <summary>Runs a practice fight or a match: reads input, ticks combat, then lets the views show the result.</summary>
    [NoAutoStaticsCleanup]
    internal sealed class TrainingRoom : MonoBehaviour
    {
        private const int TestDamage = 20;

        /// <summary>In the menu the fighter looks past the camera, to the words.</summary>
        private const float MenuTurnDegrees = 138f;

        private static readonly (int Slowdown, string Name)[] Speeds = { (1, "Full"), (2, "Half"), (4, "Quarter") };

        [SerializeField, Tooltip("On: rounds, a clock and a winner. Off: the white room with its dummy.")] private bool _isMatch;
        [SerializeField, Tooltip("Whom the player can choose. The first one is the default, and the only one in the white room.")]
        private PlayableFighter[] _fighters;
        [SerializeField] private InputActionAsset _actions;
        [SerializeField, Tooltip("Only in the white room.")] private DummyView _dummyView;
        [SerializeField, Tooltip("Only in the white room: the body of the player. In a match the bodies come and go.")]
        private FighterView _fighterView;
        [SerializeField, Tooltip("Only in a match.")] private FighterStage _stage;
        [SerializeField, Tooltip("Only in a match: how good the computer is. What it likes to do is with each fighter.")]
        private TextAsset _mindFile;
        [SerializeField] private BoxView _boxView;
        [SerializeField] private SideCamera _sideCamera;
        [SerializeField] private TrainingHud _hud;
        [SerializeField] private HitEffects _effects;
        [SerializeField] private FightSounds _sounds;
        [SerializeField, Tooltip("Only for a match.")] private RoundSounds _roundSounds;
        [SerializeField] private RoomLight _roomLight;

        private readonly TickTimer _timer = new TickTimer();
        private readonly TouchPad _touchPad = new TouchPad();
        private Vibration _vibration;
        private TouchReader _touchReader;
        private FighterControls _fighterControls;
        private TestControls _testControls;
        private FighterView _opponentView;
        private Fight _shownInMenu;
        private int _otherSide;
        private bool _isSameFighter;
        private int _speed;
        private bool _paused;
        private bool _isHeld;
        private bool _showsBetween;
        private bool _devTools;
        private bool _practises;
        private Room _online;
        private MatchReport _report;

        internal Fight Fight { get; private set; }

        internal Vibration Vibration => _vibration;

        internal IReadOnlyList<PlayableFighter> Fighters => _fighters;

        /// <summary>The chosen fighter's place in <see cref="Fighters"/>.</summary>
        internal int Chosen { get; private set; }

        /// <summary>The same for whom the computer plays.</summary>
        internal int Opponent { get; private set; }

        /// <summary>Null in the white room.</summary>
        internal Match Match { get; private set; }

        /// <summary>True behind the menu: the player's fighter only stands there, and there is no fight.</summary>
        internal bool StandsBy { get; private set; }

        /// <summary>True while both walk to their places before the first round.</summary>
        internal bool IsEntering => !StandsBy && Match != null && Match.Phase == MatchPhase.Entrance;

        /// <summary>Whether the match is one against somebody on another device.</summary>
        internal bool IsOnline => _online != null;

        /// <summary>What the report of an online match says about the speed of the phone.</summary>
        internal FrameCost Cost { private get; set; }

        /// <summary>The player's body. Null until it has arrived. After another choice the last one stays until the next is there.</summary>
        internal FighterView FighterView => _fighterView;

        /// <summary>The body on the other side. Null until <see cref="LetOpponentIn"/>.</summary>
        internal FighterView OpponentView => _opponentView;

        /// <summary>Whether somebody who was called is still on the way.</summary>
        internal bool IsWaiting => _isMatch && !_stage.HasEverybody;

        /// <summary>Behind the menu the player's fighter may not have arrived yet.</summary>
        private bool HasFighter => !_isMatch || _stage.HasOwn;

        /// <summary>While true the buttons mean something else, but the fight goes on. Nobody can stop it for both.</summary>
        internal bool HearsNothing { private get; set; }

        /// <summary>
        /// While true the fight stands still and hears no button. Nothing in it changes, so it goes on exactly where it was.
        /// </summary>
        internal bool IsHeld
        {
            get => _isHeld;
            set
            {
                if (value == _isHeld) return;

                _isHeld = value;
                _timer.Clear();
                _touchReader.Skip();
            }
        }

        private void Awake()
        {
            _devTools = DevTools.AreOn;
            StandsBy = _isMatch;
            SetUp(0);
            _vibration = new Vibration();
            _touchReader = new TouchReader(_touchPad);
            _fighterControls = new FighterControls(_actions, _touchPad);
            _testControls = new TestControls(_actions, _touchPad);
        }

        /// <summary>Puts another fighter in the player's place, as soon as they are loaded. Only while there is no fight.</summary>
        internal void Choose(int index)
        {
            if (!StandsBy) throw new InvalidOperationException("Nobody can be swapped during a fight.");

            SetUp(index);
            _stage.Call(_fighters[index].Scene, null);
            BuildHud();
            ResetFight();
        }

        /// <summary>How the computer plays this fighter.</summary>
        internal MindData MindOf(int fighter) => MindFile.Parse(_mindFile.text, _fighters[fighter].Habits.text);

        /// <summary>Lets the computer play somebody, and asks for their body. <see cref="IsWaiting"/> says when everybody is there. Another
        /// one than before can only come while there is no fight.</summary>
        internal void CallOpponent(int fighter)
        {
            if (fighter != Opponent)
            {
                if (!StandsBy) throw new InvalidOperationException("Nobody can be swapped during a fight.");

                Opponent = fighter;
                SetUp(Chosen);
                BuildHud();
                StartOver();

                // Whoever stands behind the menu goes on standing there.
                _shownInMenu = Fight;
                ResetSurroundings();
            }

            CallBoth(Chosen, fighter);
        }

        /// <summary>Asks for the bodies of two. Everybody can meet everybody. Whoever meets themselves meets them in other colors.</summary>
        internal void CallBoth(int own, int other)
        {
            _otherSide = other;
            _isSameFighter = own == other;
            _stage.Call(_fighters[own].Scene, _isSameFighter ? _fighters[other].OtherScene : _fighters[other].Scene);
        }

        private void SetUp(int index)
        {
            Chosen = index;
            var fighter = FighterFile.Parse(_fighters[index].File.text);
            if (_isMatch)
            {
                // The seed is the only thing that differs between two matches with the same presses.
                var mind = new OpponentMind(MindOf(Opponent), Environment.TickCount);
                Match = new Match(fighter, FighterFile.Parse(_fighters[Opponent].File.text), mind);
            }

            Fight = _isMatch ? Match.Fight : Fight.Practice(fighter);
        }

        /// <summary>Somebody arrived or left. The opponent waits out of sight until they are let in.</summary>
        private void MeetFighters()
        {
            if (_stage.Other == null)
            {
                _opponentView = null;
                _sounds.OpponentSounds = null;

                // Whoever still knows a body keeps its clips in the memory.
                if (_fighterView != null) _fighterView.Target = null;
            }

            if (_stage.Own == _fighterView) return;

            _fighterView = _stage.Own;
            _sounds.FighterSounds = _fighterView == null ? null : _fighterView.Sounds;
            if (_fighterView == null) return;

            _fighterView.StandAside(MenuTurnDegrees);
            _fighterView.ResetTo(Fight, Fight.Fighter);
            _shownInMenu = Fight;
            _effects.FighterLook = new StrikeLook(_fighters[Chosen].Light, _fighterView.StrikeStyle);
            _hud.ShowSign(_fighterView.Sign, Fight.Fighter);
        }

        /// <summary>Puts the two of an online match in place, while nothing can be seen and after both have arrived. It begins by
        /// itself as soon as the other device has done the same.</summary>
        /// <param name="report">Counts how it runs. Null when nobody wants to know.</param>
        internal void SetUpOnline(Room online, MatchReport report)
        {
            if (!StandsBy) throw new InvalidOperationException("There is a fight going on.");
            if (IsWaiting) throw new InvalidOperationException("Somebody is still on the way.");

            var own = FighterFile.Parse(_fighters[online.MatchFighter].File.text);
            var other = FighterFile.Parse(_fighters[online.MatchOtherFighter].File.text);
            Chosen = online.MatchFighter;
            online.SayPrepared(own, other);
            _online = online;
            _report = report;
            _report?.Begin();
            Match = online.Side.Match;
            Fight = Match.Fight;
            BuildHud();
            LetOpponentIn();
            _sounds.Hush();
            _roundSounds.Hush();
            SetPaused(false);
            _speed = 0;
            _fighterControls.ForgetPresses();
            ResetViews();
            StandsBy = false;
        }

        private void BuildHud()
        {
            _hud.Build(Fight, _touchPad, _devTools, Match);

            // Whoever is still on the way brings the sign along.
            _hud.ShowSign(HasFighter ? _fighterView.Sign : null, Fight.Fighter);
        }

        private void OnEnable()
        {
            if (_isMatch) _stage.Changed += MeetFighters;
            _fighterControls.Enable();
            _testControls.Enable();
        }

        private void Start()
        {
            BuildHud();
            if (!_isMatch)
            {
                _effects.FighterLook = new StrikeLook(_fighters[Chosen].Light, _fighterView.StrikeStyle);
                _sounds.FighterSounds = _fighterView.Sounds;
            }

            // The arena waits for the player to choose something. The white room is only for us, and starts at once.
            if (_isMatch) StandBy();
            else ResetFight();
        }

        /// <summary>Ends whatever is going on and puts the fighters in their places.</summary>
        internal void StandBy()
        {
            StandsBy = true;
            if (IsOnline)
            {
                // Back to the match against the computer that waits behind the menu.
                _online = null;
                SetUp(Chosen);
                BuildHud();
            }

            _stage.Call(_fighters[Chosen].Scene, null);
            _sounds.Hush();
            _roundSounds.Hush();
            if (_fighterView != null) _fighterView.StandAside(MenuTurnDegrees);
            _roomLight.IsBehindMenu = true;
            ResetFight();
        }

        /// <summary>The opponent is not in the menu. Call this when they have arrived, while their place is out of the picture. The
        /// fighter turns to them, and the light comes back.</summary>
        internal void LetOpponentIn()
        {
            if (IsWaiting) throw new InvalidOperationException("Somebody is still on the way.");

            _opponentView = _stage.Other;
            _opponentView.Target = _fighterView;
            _fighterView.Target = _opponentView;
            _opponentView.ResetTo(Fight, Fight.Opponent);
            var opponent = _fighters[_otherSide];
            _effects.OpponentLook = new StrikeLook(_isSameFighter ? opponent.OtherLight : opponent.Light, _opponentView.StrikeStyle);
            _sounds.OpponentSounds = _opponentView.Sounds;
            _fighterView.TurnBack();
            _roomLight.IsBehindMenu = false;
        }

        /// <summary>Starts a new match, or practice against the same opponent.</summary>
        /// <param name="withEntrance">Whether both walk in first. Practice starts at once either way.</param>
        internal void Begin(bool asPractice, bool withEntrance = false)
        {
            _practises = asPractice;
            _sounds.Hush();
            _roundSounds.Hush();
            ResetFight();
            if (withEntrance) Match.Restart(asPractice, withEntrance: true);
            StandsBy = false;
        }

        /// <summary>For somebody who does not want to watch it again. Online it is for both, so nobody can.</summary>
        internal void SkipEntrance()
        {
            if (!IsEntering || IsOnline) return;

            Match.SkipEntrance();
            _timer.Clear();
            _sounds.Hush();
            ResetViews();
        }

        /// <summary>Draws the effects and the words of a fight once, for the loading screen. <see cref="StandBy"/> clears it. The bodies
        /// do the same when they arrive.</summary>
        internal void Rehearse()
        {
            _effects.Rehearse(_sideCamera.Camera);
            _hud.Rehearse();
        }

        private void OnDisable()
        {
            if (_isMatch) _stage.Changed -= MeetFighters;
            _touchReader.Forget();
            _fighterControls.Disable();
            _testControls.Disable();
        }

        private void OnDestroy() => _vibration?.Dispose();

        private void Update() => PassTime(Time.unscaledDeltaTime, FrameRate.FitsTicks);

        /// <param name="seconds">Since the last rendered frame.</param>
        /// <param name="fitsTicks">Whether every tick is on the screen equally long.</param>
        internal void PassTime(float seconds, bool fitsTicks)
        {
            _showsBetween = !fitsTicks;
            if (StandsBy)
            {
                Stand(seconds);
                ShowBetween();
                return;
            }

            if (_isHeld) return;

            if (IsOnline && _online.Stage == RoomStage.Playing && !_online.IsMatchDone) _report?.CountFrame(seconds, Cost);
            _touchReader.Read(_hud.Panel);
            _fighterControls.Collect(_sideCamera.SeesFighterFacingLeft(Fight));

            // They would change the match on one device only.
            var ticks = _devTools && !IsOnline && ObeyTestControls() ? 1 : 0;
            if (!_paused) ticks = _timer.Advance(seconds, Speeds[_speed].Slowdown);
            for (var i = 0; i < ticks; i++) Tick();

            ShowBetween();
            _boxView.Show(Fight);
            _sideCamera.Follow(Fight, seconds, BetweenShare);
            _effects.ShowFrame(_sideCamera.Camera);
            _hud.ShowFrame(Fight, _sideCamera.Camera, _paused ? "Paused" : Speeds[_speed].Name, seconds);
        }

        /// <summary>A paused fight is looked at tick by tick.</summary>
        private float BetweenShare => _showsBetween && !_paused ? _timer.Share : 1f;

        private void ShowBetween()
        {
            var share = BetweenShare;
            if (share >= 1f)
            {
                PutBodiesBack();
                return;
            }

            if (_fighterView != null) _fighterView.ShowBetween(share);
            if (_opponentView != null) _opponentView.ShowBetween(share);
        }

        private void PutBodiesBack()
        {
            if (_fighterView != null) _fighterView.PutBack();
            if (_opponentView != null) _opponentView.PutBack();
        }

        private void TakeBodies()
        {
            if (!_showsBetween) return;

            if (_fighterView != null) _fighterView.TakeTick();
            if (_opponentView != null) _opponentView.TakeTick();
        }

        private void Stand(float seconds)
        {
            var ticks = _timer.Advance(seconds, 1);
            for (var i = 0; i < ticks; i++)
            {
                PutBodiesBack();
                // After another choice, whoever is still here goes on with their own numbers.
                if (_fighterView != null) _fighterView.ShowTick(_shownInMenu, _shownInMenu.Fighter);
                if (_opponentView != null) _opponentView.ShowTick(Fight, Fight.Opponent);
                TakeBodies();
                _roomLight.Rest();
            }
        }

        private void Tick()
        {
            var input = _fighterControls.Take();
            if (IsOnline)
            {
                PassOnline(HearsNothing ? default : input);
                return;
            }

            if (Match == null) Fight.Tick(input);
            else Match.Tick(input);
            ShowTick();
        }

        private void PassOnline(in FighterInput input)
        {
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            if (!_online.Pass(input)) return;

            if (!_online.IsMatchDone) _report?.CountPass(start, _online.Side.RoundTrip);
            _fighterView.Soften(_online.Side.FighterHop);
            _opponentView.Soften(_online.Side.OpponentHop);
            ShowTick();
        }

        /// <summary>Lets everything that is seen, heard and felt take the tick that was just played.</summary>
        internal void ShowTick()
        {
            PutBodiesBack();
            if (Match != null) ShowMatch();
            var viewPoint = _sideCamera.Camera.transform.position;
            _fighterView.ViewPoint = viewPoint;
            if (_isMatch) _opponentView.ViewPoint = viewPoint;
            var openingLeft = Match == null ? 0 : Match.OpeningTicksLeft;
            _fighterView.OpeningTicksLeft = openingLeft;
            if (_isMatch) _opponentView.OpeningTicksLeft = openingLeft;
            ShowFighters();
            var shot = openingLeft > 0 ? OpeningShot(openingLeft)
                : _isMatch && Fight.Opponent.Action == FighterAction.Finisher ? _opponentView.Shot : _fighterView.Shot;
            _sideCamera.Shot = shot;
            _roomLight.IsInSky = shot.IsInSky;
            _effects.FighterBombPoint = _fighterView.BombPoint;
            if (_isMatch) _effects.OpponentBombPoint = _opponentView.BombPoint;
            _effects.ShowTick(
                Fight, _fighterView.StrikePoint, _isMatch ? _opponentView.StrikePoint : default, _sideCamera.Camera);
            _sounds.ShowTick(Fight);
            if (OpeningScene.Shows(isOwn: true, openingLeft)) _sounds.ShowFeet(_fighterView.Footfall);
            if (_isMatch && OpeningScene.Shows(isOwn: false, openingLeft)) _sounds.ShowFeet(_opponentView.Footfall);
            if (_fighterView.GestureStrikes) _fighterView.Sounds.PlayGesture();
            if (_isMatch && _opponentView.GestureStrikes) _opponentView.Sounds.PlayGesture();
            _vibration.ShowTick(Fight);
            _roomLight.ShowTick(Fight);
            ShowCamera();
            _hud.ShowTick(Fight);
        }

        private FinisherShot OpeningShot(int ticksLeft) => OpeningScene.ShotAt(
            ticksLeft, GroundSpace.ToWorld(Fight.Fighter.Position), GroundSpace.ToWorld(Fight.Opponent.Position),
            _fighterView.MetersToWalk, _opponentView.MetersToWalk, _fighterView.FaceHeight, _opponentView.FaceHeight);

        /// <summary>Whatever goes up or far to the sides has to stay in the picture, whoever does it.</summary>
        private void ShowCamera()
        {
            var height = Mathf.Max(_fighterView.Lift, _fighterView.Headroom, _fighterView.LeapLift);
            var climb = _fighterView.Climb;
            var needsRoom = _fighterView.NeedsRoom;
            if (_isMatch)
            {
                height = Mathf.Max(height, Mathf.Max(_opponentView.Lift, _opponentView.Headroom, _opponentView.LeapLift));
                climb = Mathf.Max(climb, _opponentView.Climb);
                needsRoom |= _opponentView.NeedsRoom;
            }

            _sideCamera.ShowTick(Fight, height, climb, needsRoom);
        }

        /// <summary>Whoever is thrown hangs on the hands of the other, so those have to be in place first.</summary>
        private void ShowFighters()
        {
            var opponentFirst = _isMatch && GrabThrow.Holds(Fight.Fighter);
            if (opponentFirst) _opponentView.ShowTick(Fight, Fight.Opponent);
            _fighterView.ShowTick(Fight, Fight.Fighter);
            if (!_isMatch) _dummyView.ShowTick(Fight);
            else if (!opponentFirst) _opponentView.ShowTick(Fight, Fight.Opponent);
            _fighterView.ShowOnTarget(Fight, Fight.Fighter);
            if (_isMatch) _opponentView.ShowOnTarget(Fight, Fight.Opponent);
            TakeBodies();
        }

        private void ShowMatch()
        {
            _sounds.Announce(Match);
            _roundSounds.ShowTick(Match);
            if (Match.RoundBegins) ResetViews();
        }

        /// <returns>True when a single tick was asked for.</returns>
        private bool ObeyTestControls()
        {
            if (_testControls.FillPower) Fight.FillPower();
            if (_testControls.LoseHealth) Fight.HurtFighter(TestDamage);
            if (_testControls.ClearMarks) Fight.ClearMarks();
            if (_testControls.ShowBoxes) _boxView.Toggle();
            if (_testControls.SlowMotion) _speed = (_speed + 1) % Speeds.Length;
            if (_testControls.Reset) ResetFight();
            if (_testControls.Pause) SetPaused(!_paused);
            if (!_testControls.StepTick) return false;

            SetPaused(true);
            return true;
        }

        private void SetPaused(bool paused)
        {
            _paused = paused;
            _timer.Clear();
        }

        private void ResetFight()
        {
            StartOver();
            ResetViews();
        }

        private void StartOver()
        {
            if (Match != null) Match.Restart(_practises);
            else Fight.Reset();
            _timer.Clear();
            _fighterControls.ForgetPresses();
        }

        private void ResetViews()
        {
            // Otherwise this is done when they arrive.
            if (HasFighter)
            {
                _fighterView.ResetTo(Fight, Fight.Fighter);
                _shownInMenu = Fight;
            }

            if (_opponentView != null) _opponentView.ResetTo(Fight, Fight.Opponent);
            ResetSurroundings();
        }

        /// <summary>Everything but the two bodies.</summary>
        private void ResetSurroundings()
        {
            if (!_isMatch) _dummyView.ResetTo(Fight);
            _effects.ResetTo(Fight);
            _roomLight.ResetTo();
            _hud.ResetTo(Fight);
            _sideCamera.SnapTo(Fight);
        }
    }
}
