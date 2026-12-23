using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Everything drawn on top of the training room or the arena.</summary>
    internal sealed class TrainingHud : MonoBehaviour
    {
        private const string OverDarkClass = "over-dark";
        private const string DevOnlyClass = "dev-only";

        [SerializeField] private UIDocument _document;
        [SerializeField, Tooltip("Light text and dark panels, for a scene that is not white.")]
        private bool _overDark;

        private VisualElement _safeArea;
        private Rect _shownSafeArea;
        private Vector2Int _shownScreen;
        private StatusBars _bars;
        private MatchView _match;
        private Readout _readout;
        private DamageNumbers _damageNumbers;
        private MarkPips _fighterPips;
        private MarkPips _opponentPips;
        private TouchPadView _touchPad;
        private bool _hidden;

        public IPanel Panel => _document.rootVisualElement.panel;

        /// <summary>Null in practice.</summary>
        public VisualElement RematchButton => _match?.RematchButton;

        /// <param name="devTools">Without them, everything meant for testing is taken off the screen.</param>
        /// <param name="match">Null for practice, which has no rounds and no clock.</param>
        public void Build(Fight fight, TouchPad touchPad, bool devTools, Match match)
        {
            var root = _document.rootVisualElement;
            root.EnableInClassList(OverDarkClass, _overDark);
            _safeArea = root.Q("safe-area");
            _bars = new StatusBars(root, fight);
            if (match != null) _match = new MatchView(root, match);
            else MatchView.RemoveFrom(root);
            if (devTools) _readout = new Readout(root);
            else root.Query(className: DevOnlyClass).ForEach(element => element.RemoveFromHierarchy());
            _damageNumbers = new DamageNumbers(root.Q("damage-numbers"));
            _fighterPips = new MarkPips(root.Q("fighter-pips"));
            _opponentPips = new MarkPips(root.Q("opponent-pips"));
            _touchPad = new TouchPadView(root, fight.Fighter.Data, touchPad, devTools);
        }

        public void ResetTo(Fight fight)
        {
            _bars.Reset(fight);
            _bars.Show(fight);
            _readout?.Reset();
            _damageNumbers.Reset();
        }

        public void ShowTick(Fight fight, Camera camera)
        {
            _bars.Tick(fight);
            _readout?.ShowEvents(fight);
            _damageNumbers.Tick(fight, camera);
        }

        public void ShowFrame(Fight fight, Camera camera, string speed, float seconds)
        {
            KeepInsideSafeArea();
            _bars.Show(fight);
            _match?.Show();
            _readout?.Show(fight, speed);
            _readout?.CountFrame(seconds);
            _touchPad.Show(fight.Fighter);
            _damageNumbers.Place(camera);
            _fighterPips.Show(fight, fight.Fighter, camera);
            _opponentPips.Show(fight, fight.Opponent, camera);
            HideDuringFinisher(fight.IsInFinisher);
        }

        private void HideDuringFinisher(bool hide)
        {
            if (hide == _hidden) return;

            _hidden = hide;
            _safeArea.EnableInClassList("safe-area--hidden", hide);
        }

        private void KeepInsideSafeArea()
        {
            var area = Screen.safeArea;
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (area == _shownSafeArea && screen == _shownScreen) return;

            _shownSafeArea = area;
            _shownScreen = screen;
            _safeArea.style.left = Length.Percent(100f * area.xMin / screen.x);
            _safeArea.style.right = Length.Percent(100f * (screen.x - area.xMax) / screen.x);
            _safeArea.style.top = Length.Percent(100f * (screen.y - area.yMax) / screen.y);
            _safeArea.style.bottom = Length.Percent(100f * area.yMin / screen.y);
        }
    }
}
