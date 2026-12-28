using System.Collections.Generic;
using System.Linq;
using Threnos.Combat;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The page after a match: who won, what both did, and what comes next.</summary>
    internal sealed class ResultView
    {
        private const string ChoosingClass = "result--choosing";
        private const string OnTheRightClass = "numbers--right";

        private readonly Texts _texts;
        private readonly VisualElement _root;
        private readonly Label _title;
        private readonly Label _note;
        private readonly Label _report;
        private readonly VisualElement _numbers;
        private readonly Label _otherName;
        private readonly Label[] _own;
        private readonly Label[] _other;
        private readonly VisualElement _change;
        private readonly Label _changeWord;
        private readonly Label _rematchWord;
        private readonly Label _toMenuWord;
        private bool _isChoosing;

        public ResultView(VisualElement root, IReadOnlyList<PlayableFighter> fighters, Texts texts)
        {
            _texts = texts;
            _root = root.Q("result");
            _title = root.Q<Label>("result-title");
            _note = root.Q<Label>("result-note");
            _report = root.Q<Label>("result-report");
            _numbers = root.Q("result-numbers");
            _otherName = root.Q<Label>("result-other");
            _own = new[] { root.Q<Label>("own-combo"), root.Q<Label>("own-damage"), root.Q<Label>("own-guarded") };
            _other = new[] { root.Q<Label>("other-combo"), root.Q<Label>("other-damage"), root.Q<Label>("other-guarded") };
            _change = root.Q("change-fighter");
            _changeWord = root.Q<Label>("change-fighter-word");
            _rematchWord = root.Q<Label>("rematch-word");
            _toMenuWord = root.Q<Label>("to-menu-word");
            Fighters = new FilmStrip(
                root.Q<FilmFrame>("result-fighters"), "again-", fighters.Select(fighter => fighter.Portrait).ToArray());
        }

        /// <summary>The faces to go on with, shown while <see cref="IsChoosing"/>.</summary>
        public FilmStrip Fighters { get; }

        /// <summary>Whether the player is choosing the fighter for the next match.</summary>
        public bool IsChoosing
        {
            get => _isChoosing;
            set
            {
                _isChoosing = value;
                _root.EnableInClassList(ChoosingClass, value);
                _changeWord.text = _texts[value ? "button.back" : "result.change-fighter"];
            }
        }

        /// <summary>In a room, fighters are changed on its own page, where the friend sees it.</summary>
        public bool IsOnline
        {
            set
            {
                _toMenuWord.text = _texts[value ? "result.room" : "result.menu"];
                _change.style.display = value ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        /// <param name="match">Null when nobody knows what really happened.</param>
        /// <param name="chosen">The player's fighter.</param>
        public void Show(string words, Match match, int chosen)
        {
            _title.text = words;
            _report.style.display = DisplayStyle.None;
            _numbers.style.display = match == null ? DisplayStyle.None : DisplayStyle.Flex;
            Fighters.Choose(chosen);
            IsChoosing = false;
            ShowRematch(isWanted: false, string.Empty);
            if (match == null) return;

            // The loser lies on the floor, so there is room above them. The winner stays in sight.
            _numbers.EnableInClassList(OnTheRightClass, match.Outcome == MatchOutcome.FighterWins);
            _otherName.text = match.Mind == null ? _texts["result.friend"] : _texts.NameOf(match.Fight.Opponent.Data).ToUpperInvariant();
            Write(_own, match.FighterTally);
            Write(_other, match.OpponentTally);
        }

        /// <summary>Only for us, below the result of an online match.</summary>
        public void ShowReport(string words)
        {
            _report.text = words;
            _report.style.display = DisplayStyle.Flex;
        }

        /// <param name="isWanted">Whether this player has asked for another match and waits for the other one.</param>
        /// <param name="note">Under the result.</param>
        public void ShowRematch(bool isWanted, string note)
        {
            _rematchWord.text = _texts[isWanted ? "result.waiting" : "result.rematch"];
            _note.text = note;
        }

        private static void Write(Label[] labels, SideTally tally)
        {
            labels[0].text = NumberText.For(tally.LongestCombo);
            labels[1].text = NumberText.For(tally.Damage);
            labels[2].text = NumberText.For(tally.HitsGuarded);
        }
    }
}
