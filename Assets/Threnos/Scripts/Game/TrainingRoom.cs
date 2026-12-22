using Threnos.Combat;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Threnos.Game
{
    /// <summary>Runs the training fight: reads input, ticks combat, then lets the views show the result.</summary>
    [NoAutoStaticsCleanup]
    internal sealed class TrainingRoom : MonoBehaviour
    {
        private const int TestDamage = 20;

        private static readonly (int Slowdown, string Name)[] Speeds = { (1, "Full"), (2, "Half"), (4, "Quarter") };

        [SerializeField] private TextAsset _fighterFile;
        [SerializeField] private InputActionAsset _actions;
        [SerializeField] private FighterView _fighterView;
        [SerializeField] private DummyView _dummyView;
        [SerializeField] private BoxView _boxView;
        [SerializeField] private SideCamera _sideCamera;
        [SerializeField] private TrainingHud _hud;
        [SerializeField] private HitEffects _effects;
        [SerializeField] private FightSounds _sounds;
        [SerializeField] private RoomLight _roomLight;

        private readonly TickTimer _timer = new TickTimer();
        private readonly TouchPad _touchPad = new TouchPad();
        private TouchReader _touchReader;
        private FighterControls _fighterControls;
        private TestControls _testControls;
        private int _speed;
        private bool _paused;

        internal TrainingFight Fight { get; private set; }

        private void Awake()
        {
            Fight = new TrainingFight(FighterFile.Parse(_fighterFile.text));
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
            _hud.Build(Fight.Fighter.Data, KeyFor, _touchPad);
            ResetFight();
        }

        private void OnDisable()
        {
            _touchReader.Forget();
            _fighterControls.Disable();
            _testControls.Disable();
        }

        private void Update()
        {
            _touchReader.Read(_hud.Panel);
            _fighterControls.Collect(_sideCamera.SeesFighterFacingLeft(Fight));
            var ticks = ObeyTestControls() ? 1 : 0;
            if (!_paused) ticks = _timer.Advance(Time.unscaledDeltaTime, Speeds[_speed].Slowdown);
            for (var i = 0; i < ticks; i++) Tick();

            _boxView.Show(Fight);
            _sideCamera.Follow(Fight, Time.unscaledDeltaTime);
            _effects.ShowFrame(Fight, _sideCamera.Camera);
            _hud.ShowFrame(Fight, _sideCamera.Camera, _paused ? "Paused" : Speeds[_speed].Name, Time.unscaledDeltaTime);
        }

        private void Tick()
        {
            Fight.Tick(_fighterControls.Take());
            _fighterView.ShowTick(Fight);
            _dummyView.ShowTick(Fight);
            _effects.ShowTick(
                Fight, _fighterView.StrikePoint, HitEffects.TowardCamera(Fight, _sideCamera.Camera));
            _sounds.ShowTick(Fight);
            _roomLight.ShowTick(Fight);
            _sideCamera.ShowTick(Fight);
            _hud.ShowTick(Fight, _sideCamera.Camera);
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

        private string KeyFor(FighterButtons button) =>
            _actions.FindAction($"Fighter/{button}", throwIfNotFound: true).GetBindingDisplayString();

        private void SetPaused(bool paused)
        {
            _paused = paused;
            _timer.Clear();
        }

        private void ResetFight()
        {
            Fight.Reset();
            _timer.Clear();
            _fighterControls.ForgetPresses();
            _fighterView.ResetTo(Fight);
            _dummyView.ResetTo(Fight);
            _effects.ResetTo(Fight);
            _roomLight.ResetTo();
            _hud.ResetTo(Fight);
            _sideCamera.SnapTo(Fight);
        }
    }
}
