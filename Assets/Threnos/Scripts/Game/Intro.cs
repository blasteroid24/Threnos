using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// The first thing the app shows: the name, who made it, then the menu. The game loads behind it. It outlives its own
    /// scene, so nothing jumps when the fight's scene takes its place.
    /// </summary>
    internal sealed class Intro : MonoBehaviour
    {
        /// <summary>A long frame while something loads must not swallow a fade.</summary>
        private const float LongestStep = 0.05f;

        [SerializeField] private UIDocument _document;
        [SerializeField, Tooltip("Every word a player can read.")] private TextAsset _textFile;
        [SerializeField] private string _fightScene = "Fight";
        [SerializeField, Tooltip("Struck once, as the bell cracks.")] private AudioSource _toll;
        [SerializeField] private LoadingSound _sound;

        private readonly IntroTimeline _timeline = new IntroTimeline();
        private IntroView _view;
        private InputAction _skip;
        private AsyncOperation _loading;
        private GameScreens _screens;

        internal IntroStep Step => _timeline.Step;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            _skip = new InputAction(type: InputActionType.Button);
            _skip.AddBinding("<Pointer>/press");
            _skip.AddBinding("<Keyboard>/enter");
            _skip.AddBinding("<Gamepad>/buttonSouth");
        }

        private void OnEnable()
        {
            _skip.Enable();
            SceneManager.sceneLoaded += MeetTheGame;
        }

        private void Start()
        {
            _view = new IntroView(_document.rootVisualElement, Texts.Parse(_textFile.text));
            _view.Show(_timeline, 0f);
            _loading = SceneManager.LoadSceneAsync(_fightScene);

            // The frame that opens it is long, so it waits for the dark.
            _loading.allowSceneActivation = false;
        }

        private void OnDisable()
        {
            _skip.Disable();
            SceneManager.sceneLoaded -= MeetTheGame;
        }

        private void OnDestroy() => _skip.Dispose();

        private void Update()
        {
            if (_skip.WasPressedThisFrame()) _timeline.Skip();
            var seconds = Mathf.Min(Time.unscaledDeltaTime, LongestStep);
            _timeline.Advance(seconds, _screens != null, _screens != null && _screens.IsLoaded);
            if (_timeline.Tolls) _toll.Play();
            if (_timeline.Step == IntroStep.Dark) _loading.allowSceneActivation = true;
            _view.Show(_timeline, _screens != null ? _screens.LoadedShare : 0f);
            if (_timeline.Step < IntroStep.Lifting) return;

            _screens.WaitsForIntro = false;
            _sound.FadeOut();
            if (_timeline.Step == IntroStep.Over) Destroy(gameObject);
        }

        private void MeetTheGame(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.TryGetComponent<GameScreens>(out var screens)) continue;

                _screens = screens;
                _screens.WaitsForIntro = true;
            }
        }
    }
}
