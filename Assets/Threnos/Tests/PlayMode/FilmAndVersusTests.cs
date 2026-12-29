using System.Collections;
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
    /// <summary>Chooses fighters on the strip of film, with six and with more, and looks at the versus screen before a fight.</summary>
    public sealed class FilmAndVersusTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const int Finger = 1;
        private const int Many = 15;
        private const float Picture = 146f;
        private const float Settled = 0.9f;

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
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _screen = InputSystem.AddDevice<Touchscreen>();
            _settings = new KeptSettings(knowsControls: true);
        }

        [TearDown]
        public void UnPlug()
        {
            SceneManager.sceneLoaded -= Multiply;
            _settings.PutBack();
            DevTools.AreOn = _devTools;
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_screen);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        [UnityTest]
        public IEnumerator PushingTheFilm_ChoosesWhoeverStopsInTheMiddle()
        {
            yield return OpenMenu();
            Send(TouchPhase.Began, Middle("menu-fighters"));
            yield return null;
            for (var i = 1; i <= 10; i++)
            {
                Send(TouchPhase.Moved, Middle("menu-fighters") + Vector2.left * (0.1f * i * (2f * Picture + 24f) * PixelsPerUnit));
                yield return null;
            }

            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(_room.Chosen, Is.Zero, "Nothing changes under the finger.");
            Send(TouchPhase.Ended, Middle("menu-fighters") + Vector2.left * ((2f * Picture + 24f) * PixelsPerUnit));
            yield return new WaitForSecondsRealtime(Settled);
            Assert.That(_room.Chosen, Is.EqualTo(2));
            Assert.That(_panel.Q<Label>("menu-fighter-name").text, Is.EqualTo("TAMSIN ROOK"));
            Assert.That(_panel.Q<Label>("menu-fighters-count").text, Is.EqualTo("3 / 6"));
            ExpectInTheMiddle("fighter-2");
        }

        [UnityTest]
        public IEnumerator ATapOnAPicture_BringsItToTheMiddle_AndTheKeysGoOneFurther()
        {
            yield return OpenMenu();
            yield return Tap("fighter-1");
            yield return new WaitForSecondsRealtime(Settled);
            Assert.That(_room.Chosen, Is.EqualTo(1));
            ExpectInTheMiddle("fighter-1");
            yield return Arena.Press(_keyboard, Key.LeftArrow);
            yield return Arena.Press(_keyboard, Key.LeftArrow);
            yield return new WaitForSecondsRealtime(Settled);
            Assert.That(_room.Chosen, Is.EqualTo(5), "The film is a loop.");
            ExpectInTheMiddle("fighter-5");
        }

        [UnityTest]
        public IEnumerator MatchWhileTheFilmStillRolls_TakesTheOneItRollsTo()
        {
            yield return OpenMenu();
            yield return Arena.Press(_keyboard, Key.RightArrow);
            Assert.That(_room.Chosen, Is.Zero);
            yield return Arena.Press(_keyboard, Key.Enter);
            Assert.That(_room.Chosen, Is.EqualTo(1));
            yield return Arena.Until(GameScreen.Fight);
            Assert.That(_room.FighterView.name, Is.EqualTo("Vesper"));
        }

        [UnityTest]
        public IEnumerator WithFifteen_EverybodyIsOnTheFilm_AndCanBeChosenAndFought()
        {
            SceneManager.sceneLoaded += Multiply;
            yield return OpenMenu(opponent: 13);
            Assert.That(_panel.Q<Label>("menu-fighters-count").text, Is.EqualTo("1 / 15"));
            Assert.That(_panel.Query(className: "tile").ToList().Count(tile => tile.name.StartsWith("fighter-")), Is.EqualTo(Many));
            var film = _panel.Q("menu-fighters").worldBound;
            Assert.That(film.xMax, Is.LessThan(_panel.Q("arena-0").worldBound.xMin), "It never grows.");

            // As many as fit, and one cut off at each end.
            var seen = _panel.Query(className: "tile").ToList()
                .Where(tile => tile.parent.name == "menu-fighters" && tile.worldBound.Overlaps(film)).ToArray();
            Assert.That(seen, Has.Length.EqualTo(7));
            Assert.That(seen.Count(tile => tile.worldBound.xMin < film.xMin || tile.worldBound.xMax > film.xMax), Is.EqualTo(2));
            for (var i = 0; i < 4; i++) yield return Arena.Press(_keyboard, Key.LeftArrow);
            yield return new WaitForSecondsRealtime(Settled);
            Assert.That(_room.Chosen, Is.EqualTo(11));
            ExpectInTheMiddle("fighter-11");
            yield return Arena.Press(_keyboard, Key.Enter);
            yield return Arena.Until(GameScreen.Fight);
            Assert.That((_room.Chosen, _room.Opponent), Is.EqualTo((11, 13)));
        }

        [UnityTest]
        public IEnumerator WithFifteen_TheAccountPage_CanBePushedToTheLastOne()
        {
            SceneManager.sceneLoaded += Multiply;
            yield return OpenMenu();
            yield return Tap("open-settings");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Tap("open-account");
            yield return new WaitForSecondsRealtime(0.5f);
            var columns = _panel.Query(className: "record").ToList();
            var row = _panel.Q("record-fighters").worldBound;
            Assert.That(columns, Has.Count.EqualTo(Many));
            Assert.That(columns[Many - 1].worldBound.xMin, Is.GreaterThan(row.xMax));
            for (var push = 0; push < 3; push++)
            {
                Send(TouchPhase.Began, Middle("record-fighters"));
                yield return null;
                for (var i = 1; i <= 5; i++)
                {
                    Send(TouchPhase.Moved, Middle("record-fighters") + Vector2.left * (i * 100f * PixelsPerUnit));
                    yield return null;
                }

                Send(TouchPhase.Ended, Middle("record-fighters") + Vector2.left * (500f * PixelsPerUnit));
                yield return new WaitForSecondsRealtime(Settled);
            }

            Assert.That(columns[Many - 1].worldBound.xMax, Is.EqualTo(row.xMax).Within(OnePixel));
            Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Account));
        }

        [UnityTest]
        public IEnumerator TheVersusScreen_ShowsBoth_AndTheOpponentArrivesBehindIt([Values("match", "practice")] string way)
        {
            yield return OpenMenu(opponent: 4);
            yield return Tap("fighter-1");
            yield return new WaitForSecondsRealtime(Settled);
            yield return Tap(way);
            while (!Versus.IsClosed)
            {
                Assert.That(_room.OpponentView == null, Is.True, "Nobody may see them arrive.");
                yield return null;
            }

            var closed = Time.realtimeSinceStartup;
            Assert.That(Words("versus-own"), Is.EqualTo(new[] { "YOU", "VESPER LUNE", "Counter fighter" }));
            Assert.That(Words("versus-other"), Is.EqualTo(new[] { "COMPUTER", "BAKO THORNE", "Stone-armor grappler" }));
            Assert.That(_panel.Q<Label>("versus-arena").text, Is.EqualTo("BELL FOUNDRY"));
            while (Versus.IsShown) yield return null;
            Assert.That(Time.realtimeSinceStartup - closed, Is.InRange(1.1f, 5f), "Long enough to read, and not longer than it has to be.");
            Assert.That(_room.OpponentView.name, Is.EqualTo("Bako"));
            yield return Arena.Until(GameScreen.Fight);
            Assert.That(_room.Match.PhaseTick, Is.LessThan(5));
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(_panel.Q("versus").resolvedStyle.display, Is.EqualTo(DisplayStyle.None), "The frames have opened.");
        }

        [UnityTest]
        public IEnumerator TheVersusScreen_LeavesNoGap_AndItsWordsFit([Values(2400, 1920, 1440)] int width)
        {
            yield return OpenMenu();
            var settings = Object.FindAnyObjectByType<UIDocument>().panelSettings;
            var picture = new RenderTexture(width, 1080, 24);
            settings.targetTexture = picture;
            _screens.enabled = false;
            try
            {
                for (var own = 0; own < _room.Fighters.Count; own++)
                {
                    Versus.Fill(own, (own + 1) % _room.Fighters.Count, 0, "WANDERING LANTERN 999", "MIDNIGHT LANTERN 999");
                    Versus.IsShown = true;
                    while (!Versus.IsClosed) Versus.Advance(0.1f);
                    for (var i = 0; i < 3; i++) yield return null;
                    var half = 0.5f * _panel.layout.width;
                    foreach (var label in _panel.Q("versus-own").Query<Label>().ToList())
                        Assert.That((label.worldBound.xMin > 0f, label.worldBound.xMax < half), Is.EqualTo((true, true)), label.text);
                    foreach (var label in _panel.Q("versus-other").Query<Label>().ToList())
                        Assert.That(
                            (label.worldBound.xMin > half - 97f, label.worldBound.xMax < 2f * half), Is.EqualTo((true, true)), label.text);
                    foreach (var side in new[] { "versus-own", "versus-other" })
                        Assert.That(_panel.Q(side).worldBound.xMin, Is.Zero.Within(0.5f), "Both meet in the middle.");
                }
            }
            finally
            {
                settings.targetTexture = null;
                Object.Destroy(picture);
            }
        }

        [UnityTest]
        public IEnumerator APauseBehindTheVersusScreen_OpensIt_AndGoingOnShowsItAgain()
        {
            yield return OpenMenu(opponent: 2);
            yield return Tap("match");
            while (!Versus.IsClosed) yield return null;
            _screens.SendMessage("OnApplicationFocus", false);
            yield return new WaitForSecondsRealtime(1f);
            Assert.That((_screens.Flow.Current, _panel.Q("versus").resolvedStyle.display), Is.EqualTo((GameScreen.Pause, DisplayStyle.None)));
            yield return Tap("resume");
            Assert.That(Versus.IsShown, Is.True);
            yield return Arena.Until(GameScreen.Fight);
            Assert.That(_room.OpponentView.name, Is.EqualTo("Tamsin"));
        }

        /// <summary>The restart comes before the opponent was even called. It must still be the one that was announced.</summary>
        [UnityTest]
        public IEnumerator ARestartOrTheWayBack_DuringTheVersusScreen_MixesNothingUp([Values("restart", "quit")] string way)
        {
            yield return OpenMenu(opponent: 3);
            Press("match");
            yield return null;
            Press("pause-button");
            Press(way);
            if (way == "quit")
            {
                yield return Arena.Until(GameScreen.Menu);
                yield return new WaitForSecondsRealtime(Settled);
                Assert.That((_panel.Q("versus").resolvedStyle.display, _room.OpponentView == null), Is.EqualTo((DisplayStyle.None, true)));
                yield break;
            }

            yield return Arena.Until(GameScreen.Fight);
            Assert.That((_room.Opponent, _room.OpponentView.name), Is.EqualTo((3, "Isolde")));
        }

        [UnityTest]
        public IEnumerator ARematch_GoesOnAtOnce_AndAnotherFighterIsAnnounced([Values] bool changes)
        {
            yield return OpenMenu(opponent: 3);
            Press("match");
            yield return Arena.Until(GameScreen.Fight);
            _room.Match.OpponentRests = true;
            for (var round = 0; round < Match.RoundsToWin; round++)
            {
                while (_room.Match.Phase != MatchPhase.Fighting) yield return null;
                _room.Fight.HurtFighter(1000);
                while (_room.Match.Phase == MatchPhase.Fighting) yield return null;
            }

            yield return Arena.Until(GameScreen.Result);
            yield return new WaitForSecondsRealtime(0.5f);
            if (changes) Press("change-fighter");
            Press(changes ? "again-5" : "rematch");
            yield return null;
            yield return null;
            Assert.That(Versus.IsShown, Is.EqualTo(changes));
            if (changes) Assert.That(Words("versus-own")[1], Is.EqualTo("ORIEL DACE"));
            while (_screens.IsChanging) yield return null;
            Assert.That(_room.IsEntering, Is.EqualTo(changes), "Only somebody new walks in.");
            yield return Arena.Until(GameScreen.Fight);
            Assert.That((_room.Chosen, _room.OpponentView.name), Is.EqualTo((changes ? 5 : 0, "Isolde")));
        }

        private VersusView Versus => ((ScreensView)typeof(GameScreens).GetField("_view", Hidden).GetValue(_screens)).Versus;

        private float PixelsPerUnit => Screen.height / _panel.layout.height;

        /// <summary>Everything is drawn on whole pixels, and the window of the tests is small.</summary>
        private float OnePixel => 1f / PixelsPerUnit;

        private string[] Words(string side) => _panel.Q(side).Query<Label>().ToList().Select(label => label.text).ToArray();

        /// <summary>As if more of them were built already.</summary>
        private static void Multiply(Scene scene, LoadSceneMode mode)
        {
            var room = Object.FindAnyObjectByType<TrainingRoom>();
            if (room == null || room.Fighters.Count == Many) return;

            var six = room.Fighters.ToArray();
            typeof(TrainingRoom).GetField("_fighters", Hidden)
                .SetValue(room, Enumerable.Range(0, Many).Select(index => six[index % six.Length]).ToArray());
        }

        private IEnumerator OpenMenu(int opponent = 0)
        {
            yield return Arena.OpenMenu(_keyboard, opponent);
            _screens = Object.FindAnyObjectByType<GameScreens>();
            _room = Object.FindAnyObjectByType<TrainingRoom>();
            _panel = Object.FindAnyObjectByType<UIDocument>().rootVisualElement.panel.visualTree;
        }

        private void ExpectInTheMiddle(string picture)
        {
            Assert.That(_panel.Q(picture).worldBound.center.x, Is.EqualTo(_panel.Q("menu-fighters").worldBound.center.x).Within(OnePixel));
            Assert.That(_panel.Q(picture).ClassListContains("tile--chosen"), Is.True);
        }

        private void Press(string button) => typeof(GameScreens).GetMethod("Press", Hidden).Invoke(_screens, new object[] { button });

        private IEnumerator Tap(string button)
        {
            Send(TouchPhase.Began, Middle(button));
            yield return null;
            Send(TouchPhase.Ended, Middle(button));
            yield return null;
            yield return null;
        }

        private void Send(TouchPhase phase, Vector2 at) =>
            InputSystem.QueueStateEvent(_screen, new TouchState { touchId = Finger, phase = phase, position = at });

        private Vector2 Middle(string name)
        {
            var center = _panel.Q(name).worldBound.center;
            return new Vector2(center.x * PixelsPerUnit, Screen.height - center.y * PixelsPerUnit);
        }
    }
}
