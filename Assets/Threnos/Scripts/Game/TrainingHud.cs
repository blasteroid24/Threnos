using System;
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
        [SerializeField, Tooltip("Every word a player can read.")] private TextAsset _textFile;
        [SerializeField, Tooltip("Light text and dark panels, for a scene that is not white.")]
        private bool _overDark;

        private VisualElement _content;
        private SafeArea _safeArea;
        private StatusBars _bars;
        private MatchView _match;
        private Readout _readout;
        private Match _rounds;
        private ComboCounter _fighterCombo;
        private ComboCounter _opponentCombo;
        private MarkPips _fighterPips;
        private MarkPips _opponentPips;
        private TouchPadView _touchPad;
        private VisualElement _signElement;
        private IFighterSign _sign;
        private bool _hidden;
        private Texts _texts;

        public IPanel Panel => _document.rootVisualElement.panel;

        public VisualElement Root => _document.rootVisualElement;

        /// <summary>Every word a player can read. The screens around the fight take theirs from here too.</summary>
        public Texts Texts => _texts ??= Texts.Parse(_textFile.text);

        /// <summary>Who won the match, in words.</summary>
        public string ResultText => _match.ResultText;

        /// <summary>Call it again when another fighter is chosen.</summary>
        /// <param name="devTools">Without them, everything meant for testing is taken off the screen.</param>
        /// <param name="match">Null in the white room, which has no opponent, no rounds and no clock.</param>
        public void Build(Fight fight, TouchPad touchPad, bool devTools, Match match)
        {
            var root = _document.rootVisualElement;
            Texts.WriteInto(root);
            root.EnableInClassList(OverDarkClass, _overDark);
            _content = root.Q("safe-area");
            _safeArea = new SafeArea(_content);
            _bars = new StatusBars(root, fight, Texts);
            if (match != null) _match = new MatchView(root, match, Texts);
            else MatchView.RemoveFrom(root);
            if (devTools && match == null) _readout = new Readout(root);
            if (!devTools) root.Query(className: DevOnlyClass).ForEach(element => element.RemoveFromHierarchy());

            // They would change an online match on one device only, so they do nothing there.
            var isOnline = match != null && match.Mind == null;
            root.Query(className: DevOnlyClass).ForEach(
                element => element.style.display = isOnline ? DisplayStyle.None : StyleKeyword.Null);
            _rounds = match;
            _fighterCombo = new ComboCounter(root.Q("fighter-combo"), Texts);
            _opponentCombo = new ComboCounter(root.Q("opponent-combo"), Texts);
            _fighterPips = new MarkPips(root.Q("fighter-pips"));
            _opponentPips = new MarkPips(root.Q("opponent-pips"));
            _touchPad = new TouchPadView(root, fight.Fighter.Data, touchPad, devTools, Texts);
        }

        /// <summary>Puts what only this fighter has beside the power bar, in place of the last one.</summary>
        /// <param name="sign">A layout with one element at its top. Null for a fighter who needs nothing there.</param>
        public void ShowSign(VisualTreeAsset sign, FighterState side)
        {
            _signElement?.RemoveFromHierarchy();
            (_signElement, _sign) = (null, null);
            if (sign == null) return;

            _signElement = sign.Instantiate()[0];
            _sign = _signElement as IFighterSign ??
                throw new InvalidOperationException($"The first element of \"{sign.name}\" is no sign of a fighter.");
            var power = Root.Q("fighter-power");
            power.parent.Insert(power.parent.IndexOf(power) + 1, _signElement);
            _sign.Reset(side);
        }

        public void ResetTo(Fight fight)
        {
            _bars.Reset(fight);
            _bars.Show(fight);
            _readout?.Reset();
            _fighterCombo.Reset();
            _opponentCombo.Reset();
            _match?.Reset();
            _sign?.Reset(fight.Fighter);
        }

        /// <summary>Shows every letter of a fight once, for the loading screen.</summary>
        public void Rehearse()
        {
            _fighterCombo.Rehearse();
            _opponentCombo.Rehearse();
            _match?.Rehearse();
        }

        public void ShowTick(Fight fight)
        {
            _bars.Tick(fight);
            _sign?.Tick(fight.Fighter);
            _readout?.ShowEvents(fight);
            _fighterCombo.Tick(fight.Opponent, countsSingleHits: _rounds == null || _rounds.IsPractice);
            _opponentCombo.Tick(fight.Fighter, countsSingleHits: false);
        }

        public void ShowFrame(Fight fight, Camera camera, string speed, float seconds)
        {
            _safeArea.Keep();
            _bars.Show(fight);
            _match?.Show();
            _readout?.Show(fight, speed);
            _readout?.CountFrame(seconds);
            _touchPad.Show(fight.Fighter);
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
