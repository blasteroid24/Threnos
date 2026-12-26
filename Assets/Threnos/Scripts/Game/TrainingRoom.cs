using System;
using System.Collections.Generic;
using Threnos.Combat;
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
        [SerializeField, Tooltip("Only in a match.")] private FighterView _opponentView;
        [SerializeField, Tooltip("Only in a match: the opponent's numbers.")] private TextAsset _opponentFile;
        [SerializeField, Tooltip("Only in a match: how the computer plays.")] private TextAsset _mindFile;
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
        private MindData _mind;
        private FighterView _fighterView;
        private int _speed;
        private bool _paused;
        private bool _isHeld;
        private bool _devTools;
        private bool _practises;

        internal Fight Fight { get; private set; }

        internal Vibration Vibration => _vibration;

        internal IReadOnlyList<PlayableFighter> Fighters => _fighters;

        /// <summary>The chosen fighter's place in <see cref="Fighters"/>.</summary>
        internal int Chosen { get; private set; }

        /// <summary>Null in the white room.</summary>
        internal Match Match { get; private set; }

        /// <summary>True behind the menu: the player's fighter only stands there, and there is no fight.</summary>
        internal bool StandsBy { get; private set; }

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
            if (_isMatch) _mind = MindFile.Parse(_mindFile.text);
            SetUp(0);
            _vibration = new Vibration();
            _touchReader = new TouchReader(_touchPad);
            _fighterControls = new FighterControls(_actions, _touchPad);
            _testControls = new TestControls(_actions, _touchPad);
        }

        /// <summary>Puts another fighter in the player's place. Only while there is no fight.</summary>
        internal void Choose(int index)
        {
            if (!StandsBy) throw new InvalidOperationException("Nobody can be swapped during a fight.");

            SetUp(index);
            BuildHud();
            ShowOnlyTheChosen();
            _fighterView.StandAside(MenuTurnDegrees);
            ResetFight();
        }

        private void SetUp(int index)
        {
            Chosen = index;
            _fighterView = _fighters[index].View;
            _fighterView.Target = _opponentView;
            if (_isMatch) _opponentView.Target = _fighterView;
            var fighter = FighterFile.Parse(_fighters[index].File.text);
            if (_isMatch)
            {
                // The seed is the only thing that differs between two matches with the same presses.
                var mind = new OpponentMind(_mind, Environment.TickCount);
                Match = new Match(fighter, FighterFile.Parse(_opponentFile.text), mind);
            }

            Fight = _isMatch ? Match.Fight : Fight.Practice(fighter);
        }

        private void BuildHud()
        {
            _hud.Build(Fight, _touchPad, _devTools, Match);
            _effects.FighterColor = _fighters[Chosen].Light;
            _effects.FighterBurns = _fighterView.Burns;
            _effects.FighterIsElectric = _fighterView.IsElectric;
            _effects.FighterIsOfStone = _fighterView.IsOfStone;
            _effects.FighterIsOfPaper = _fighterView.IsOfPaper;
        }

        private void ShowOnlyTheChosen()
        {
            foreach (var fighter in _fighters) fighter.View.IsPresent = fighter.View == _fighterView;
        }

        private void OnEnable()
        {
            _fighterControls.Enable();
            _testControls.Enable();
        }

        private void Start()
        {
            BuildHud();

            // The arena waits for the player to choose something. The white room is only for us, and starts at once.
            if (_isMatch) StandBy();
            else ResetFight();
        }

        /// <summary>Ends whatever is going on and puts the fighters in their places.</summary>
        internal void StandBy()
        {
            StandsBy = true;
            _opponentView.IsVisible = false;
            _sounds.Hush();
            _roundSounds.Hush();
            ShowOnlyTheChosen();
            _fighterView.StandAside(MenuTurnDegrees);
            _roomLight.IsBehindMenu = true;
            ResetFight();
        }

        /// <summary>The opponent is not in the menu. Call this while their place is out of the picture. The fighter turns to
        /// them, and the light comes back.</summary>
        internal void LetOpponentIn()
        {
            _opponentView.IsVisible = true;
            _fighterView.TurnBack();
            _roomLight.IsBehindMenu = false;
        }

        /// <summary>Starts a new match, or practice against the same opponent.</summary>
        internal void Begin(bool asPractice)
        {
            _practises = asPractice;
            _sounds.Hush();
            _roundSounds.Hush();

            // Coming from the menu everybody is in place, and placing them again would interrupt how they stand.
            if (StandsBy) StartOver();
            else ResetFight();
            StandsBy = false;
        }

        /// <summary>Draws everything a fight can show once, for the loading screen. <see cref="StandBy"/> clears it.</summary>
        internal void Rehearse()
        {
            _effects.Rehearse(_sideCamera.Camera);
            foreach (var fighter in _fighters)
            {
                fighter.View.IsPresent = true;
                fighter.View.ResetTo(Fight, Fight.Fighter);
                fighter.View.Rehearse();
            }

            _opponentView.Rehearse();
            _hud.Rehearse();
        }

        private void OnDisable()
        {
            _touchReader.Forget();
            _fighterControls.Disable();
            _testControls.Disable();
        }

        private void OnDestroy() => _vibration?.Dispose();

        private void Update()
        {
            if (StandsBy)
            {
                Stand();
                return;
            }

            if (_isHeld) return;

            _touchReader.Read(_hud.Panel);
            _fighterControls.Collect(_sideCamera.SeesFighterFacingLeft(Fight));
            var ticks = _devTools && ObeyTestControls() ? 1 : 0;
            if (!_paused) ticks = _timer.Advance(Time.unscaledDeltaTime, Speeds[_speed].Slowdown);
            for (var i = 0; i < ticks; i++) Tick();

            _boxView.Show(Fight);
            _sideCamera.Follow(Fight, Time.unscaledDeltaTime);
            _effects.ShowFrame(_sideCamera.Camera);
            _hud.ShowFrame(Fight, _sideCamera.Camera, _paused ? "Paused" : Speeds[_speed].Name, Time.unscaledDeltaTime);
        }

        private void Stand()
        {
            var ticks = _timer.Advance(Time.unscaledDeltaTime, 1);
            for (var i = 0; i < ticks; i++)
            {
                _fighterView.ShowTick(Fight, Fight.Fighter);
                _opponentView.ShowTick(Fight, Fight.Opponent);
                _roomLight.Rest();
            }
        }

        private void Tick()
        {
            var input = _fighterControls.Take();
            if (Match == null) Fight.Tick(input);
            else Match.Tick(input);
            ShowTick();
        }

        /// <summary>Lets everything that is seen, heard and felt take the tick that was just played.</summary>
        internal void ShowTick()
        {
            if (Match != null) ShowMatch();
            var viewPoint = _sideCamera.Camera.transform.position;
            _fighterView.ViewPoint = viewPoint;
            if (_isMatch) _opponentView.ViewPoint = viewPoint;
            ShowFighters();
            var shot = _isMatch && Fight.Opponent.Action == FighterAction.Finisher ? _opponentView.Shot : _fighterView.Shot;
            _sideCamera.Shot = shot;
            _roomLight.IsInSky = shot.IsInSky;
            _effects.FighterBombPoint = _fighterView.BombPoint;
            _effects.ShowTick(
                Fight, _fighterView.StrikePoint, _isMatch ? _opponentView.StrikePoint : default, _sideCamera.Camera);
            _sounds.ShowTick(Fight);
            _sounds.ShowFeet(_fighterView.Footfall);
            if (_isMatch) _sounds.ShowFeet(_opponentView.Footfall);
            _vibration.ShowTick(Fight);
            _roomLight.ShowTick(Fight);
            var height = _isMatch ? Mathf.Max(_fighterView.Lift, _opponentView.Lift) : 0f;
            _sideCamera.ShowTick(
                Fight, Mathf.Max(height, _fighterView.Headroom, _fighterView.LeapLift), _fighterView.Climb,
                _fighterView.NeedsRoom);
            _hud.ShowTick(Fight);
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
            _fighterView.ResetTo(Fight, Fight.Fighter);
            if (_isMatch) _opponentView.ResetTo(Fight, Fight.Opponent);
            else _dummyView.ResetTo(Fight);
            _effects.ResetTo(Fight);
            _roomLight.ResetTo();
            _hud.ResetTo(Fight);
            _sideCamera.SnapTo(Fight);
        }
    }
}
