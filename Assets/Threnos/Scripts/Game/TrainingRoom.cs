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

        private static readonly (int Slowdown, string Name)[] Speeds = { (1, "Full"), (2, "Half"), (4, "Quarter") };

        [SerializeField, Tooltip("On: rounds, a clock and a winner. Off: the white room with its dummy.")] private bool _isMatch;
        [SerializeField] private TextAsset _fighterFile;
        [SerializeField] private InputActionAsset _actions;
        [SerializeField] private FighterView _fighterView;
        [SerializeField, Tooltip("Only in the white room.")] private DummyView _dummyView;
        [SerializeField, Tooltip("Only in a match.")] private FighterView _opponentView;
        [SerializeField, Tooltip("Only in a match: how the computer plays.")] private TextAsset _mindFile;
        [SerializeField] private BoxView _boxView;
        [SerializeField] private SideCamera _sideCamera;
        [SerializeField] private TrainingHud _hud;
        [SerializeField] private HitEffects _effects;
        [SerializeField] private FightSounds _sounds;
        [SerializeField] private RoomLight _roomLight;

        private readonly TickTimer _timer = new TickTimer();
        private readonly TouchPad _touchPad = new TouchPad();
        private Vibration _vibration;
        private TouchReader _touchReader;
        private FighterControls _fighterControls;
        private TestControls _testControls;
        private int _speed;
        private bool _paused;
        private bool _isHeld;
        private bool _devTools;
        private bool _practises;

        internal Fight Fight { get; private set; }

        internal Vibration Vibration => _vibration;

        /// <summary>Null in the white room.</summary>
        internal Match Match { get; private set; }

        /// <summary>True behind the title and the menu: the player's fighter only stands there, and there is no fight.</summary>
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
            var fighter = FighterFile.Parse(_fighterFile.text);
            if (_isMatch)
            {
                // The seed is the only thing that differs between two matches with the same presses.
                var mind = new OpponentMind(MindFile.Parse(_mindFile.text), System.Environment.TickCount);
                Match = new Match(fighter, fighter, mind);
            }

            Fight = _isMatch ? Match.Fight : Fight.Practice(fighter);
            _vibration = new Vibration();
            _touchReader = new TouchReader(_touchPad);
            _fighterControls = new FighterControls(_actions, _touchPad);
            _testControls = new TestControls(_actions, _touchPad);
        }

        private void OnEnable()
        {
            _fighterControls.Enable();
            _testControls.Enable();
        }

        private void Start()
        {
            _hud.Build(Fight, _touchPad, _devTools, Match);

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
            ResetFight();
        }

        /// <summary>The opponent is not in the title and the menu. Call this while their place is out of the picture.</summary>
        internal void LetOpponentIn() => _opponentView.IsVisible = true;

        /// <summary>Starts a new match, or practice against the same opponent.</summary>
        internal void Begin(bool asPractice)
        {
            _practises = asPractice;
            _sounds.Hush();

            // Coming from the menu everybody is in place, and placing them again would interrupt how they stand.
            if (StandsBy) StartOver();
            else ResetFight();
            StandsBy = false;
        }

        /// <summary>Draws everything a fight can show once, for the loading screen. <see cref="StandBy"/> clears it.</summary>
        internal void Rehearse()
        {
            _effects.Rehearse(_sideCamera.Camera);
            _fighterView.Rehearse();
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
            _effects.ShowFrame(Fight, _fighterView, _isMatch ? _opponentView : null, _sideCamera.Camera);
            _hud.ShowFrame(Fight, _sideCamera.Camera, _paused ? "Paused" : Speeds[_speed].Name, Time.unscaledDeltaTime);
        }

        private void Stand()
        {
            var ticks = _timer.Advance(Time.unscaledDeltaTime, 1);
            for (var i = 0; i < ticks; i++)
            {
                _fighterView.ShowTick(Fight, Fight.Fighter);
                _opponentView.ShowTick(Fight, Fight.Opponent);
            }
        }

        private void Tick()
        {
            TickFight(_fighterControls.Take());
            _fighterView.ShowTick(Fight, Fight.Fighter);
            if (_isMatch) _opponentView.ShowTick(Fight, Fight.Opponent);
            else _dummyView.ShowTick(Fight);
            _effects.ShowTick(
                Fight, _fighterView.StrikePoint, _isMatch ? _opponentView.StrikePoint : default, _sideCamera.Camera);
            _sounds.ShowTick(Fight);
            _vibration.ShowTick(Fight);
            _roomLight.ShowTick(Fight);
            _sideCamera.ShowTick(Fight);
            _hud.ShowTick(Fight);
        }

        private void TickFight(in FighterInput input)
        {
            if (Match == null)
            {
                Fight.Tick(input);
                return;
            }

            Match.Tick(input);
            _sounds.Announce(Match);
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
