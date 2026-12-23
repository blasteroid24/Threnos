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

        private VisualElement _content;
        private SafeArea _safeArea;
        private StatusBars _bars;
        private MatchView _match;
        private Readout _readout;
        private DamageNumbers _damageNumbers;
        private ComboCounter _fighterCombo;
        private ComboCounter _opponentCombo;
        private MarkPips _fighterPips;
        private MarkPips _opponentPips;
        private TouchPadView _touchPad;
        private bool _hidden;

        public IPanel Panel => _document.rootVisualElement.panel;

        public VisualElement Root => _document.rootVisualElement;

        /// <summary>Who won the match, in words.</summary>
        public string ResultText => _match.ResultText;

        /// <param name="devTools">Without them, everything meant for testing is taken off the screen.</param>
        /// <param name="match">Null for practice, which has no rounds and no clock.</param>
        public void Build(Fight fight, TouchPad touchPad, bool devTools, Match match)
        {
            var root = _document.rootVisualElement;
            root.EnableInClassList(OverDarkClass, _overDark);
            _content = root.Q("safe-area");
            _safeArea = new SafeArea(_content);
            _bars = new StatusBars(root, fight);
            if (match != null) _match = new MatchView(root, match);
            else MatchView.RemoveFrom(root);
            if (devTools && match == null) _readout = new Readout(root);
            if (!devTools) root.Query(className: DevOnlyClass).ForEach(element => element.RemoveFromHierarchy());
            _damageNumbers = new DamageNumbers(root.Q("damage-numbers"));
            _fighterCombo = new ComboCounter(root.Q("fighter-combo"));
            _opponentCombo = new ComboCounter(root.Q("opponent-combo"));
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
            _fighterCombo.Reset();
            _opponentCombo.Reset();
            _match?.Reset();
        }

        /// <summary>Shows every letter of a fight once, for the loading screen.</summary>
        public void Rehearse()
        {
            _damageNumbers.Rehearse();
            _fighterCombo.Rehearse();
            _opponentCombo.Rehearse();
            _match?.Rehearse();
        }

        public void ShowTick(Fight fight, Camera camera)
        {
            _bars.Tick(fight);
            _readout?.ShowEvents(fight);
            _damageNumbers.Tick(fight, camera);
            _fighterCombo.Tick(fight.Opponent);
            _opponentCombo.Tick(fight.Fighter);
        }

        public void ShowFrame(Fight fight, Camera camera, string speed, float seconds)
        {
            _safeArea.Keep();
            _bars.Show(fight);
            _match?.Show();
            _readout?.Show(fight, speed);
            _readout?.CountFrame(seconds);
            _touchPad.Show(fight.Fighter);
            _damageNumbers.Place(camera);
            _fighterCombo.Show();
            _opponentCombo.Show();
            _fighterPips.Show(fight, fight.Fighter, camera);
            _opponentPips.Show(fight, fight.Opponent, camera);
            HideDuringFinisher(fight.IsInFinisher);
        }

        private void HideDuringFinisher(bool hide)
        {
            if (hide == _hidden) return;

            _hidden = hide;
            _content.EnableInClassList("safe-area--hidden", hide);
        }
    }
}
