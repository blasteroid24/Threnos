using Threnos.Combat;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The clock, the rounds won, the words in the middle of the screen, and who won. In practice, none of them.</summary>
    internal sealed class MatchView
    {
        private const string MatchOnlyClass = "match-only";
        private const string PracticeOnlyClass = "practice-only";
        private const string PractisingClass = "practising";
        private const string WonClass = "round--won";
        private const string HurryClass = "clock--hurry";
        private const string ShownClass = "announcement--shown";
        private const string MatchOverClass = "match-over";
        private const int HurrySeconds = 10;
        private const int FightWordTicks = 45;

        private static readonly string[] RoundNames = { "ROUND 1", "ROUND 2", "ROUND 3" };

        private readonly Match _match;
        private readonly VisualElement _root;
        private readonly Label _clock;
        private readonly VisualElement _announcement;
        private readonly Label _word;
        private readonly Label _detail;
        private readonly VisualElement[] _fighterRounds;
        private readonly VisualElement[] _opponentRounds;
        private readonly string _fighterWins;
        private readonly string _opponentWins;
        private int _seconds = -1;
        private bool _isOver;
        private bool _isPractising;

        public MatchView(VisualElement root, Match match)
        {
            _match = match;
            _root = root.Q("safe-area");
            _clock = root.Q<Label>("clock");
            _announcement = root.Q("announcement");
            _word = root.Q<Label>("announcement-word");
            _detail = root.Q<Label>("announcement-detail");
            _fighterRounds = AddRounds(root.Q("fighter-rounds"));
            _opponentRounds = AddRounds(root.Q("opponent-rounds"));
            if (match.Mind != null)
            {
                root.Q<Label>("opponent-name").text = match.Mind.Name.ToUpperInvariant();
                _fighterWins = root.Q<Label>("fighter-name").text + " WINS";
                _opponentWins = root.Q<Label>("opponent-name").text + " WINS";
            }
            else
            {
                // Two people can play the same fighter, so a name would not say who it was.
                _fighterWins = "YOU WIN";
                _opponentWins = "YOU LOSE";
            }

            Remove(root, PracticeOnlyClass);
            _root.EnableInClassList(PractisingClass, false);
            _root.EnableInClassList(MatchOverClass, false);
        }

        /// <summary>Who won the match, in words.</summary>
        public string ResultText => NameOf(_match.Outcome);

        /// <summary>Takes everything about rounds off the screen, for a fight without them.</summary>
        public static void RemoveFrom(VisualElement root) => Remove(root, MatchOnlyClass);

        public void Show()
        {
            if (_match.IsPractice != _isPractising)
            {
                _isPractising = _match.IsPractice;
                _root.EnableInClassList(PractisingClass, _isPractising);
            }

            ShowClock();
            ShowRounds(_fighterRounds, _match.FighterRounds);
            ShowRounds(_opponentRounds, _match.OpponentRounds);
            Announce();
            MarkOver(_match.Phase == MatchPhase.MatchOver);
        }

        public void Reset() => _announcement.EnableInClassList(ShownClass, false);

        /// <summary>Shows every letter of the announcements once. <see cref="Reset"/> takes them away.</summary>
        public void Rehearse() => Say("ROUND FIGHT K.O. TIME 123", _fighterWins + _opponentWins);

        private void ShowClock()
        {
            if (_match.SecondsLeft == _seconds) return;

            _seconds = _match.SecondsLeft;
            _clock.text = NumberText.For(_seconds);
            _clock.EnableInClassList(HurryClass, _seconds <= HurrySeconds);
        }

        private void Announce()
        {
            if (_isPractising) return;

            switch (_match.Phase)
            {
                case MatchPhase.Intro:
                    Say(_match.IsFinalRound ? "FINAL ROUND" : RoundNames[_match.Round - 1], string.Empty);
                    break;
                case MatchPhase.Fighting when _match.PhaseTick < FightWordTicks:
                    Say("FIGHT", string.Empty);
                    break;
                case MatchPhase.RoundOver:
                    Say(_match.EndedByTime ? "TIME" : "K.O.", NameOf(_match.RoundOutcome));
                    break;
                default:
                    // The words stay as they are, so they can fade out.
                    _announcement.EnableInClassList(ShownClass, false);
                    break;
            }
        }

        private void Say(string word, string detail)
        {
            _word.text = word;
            _detail.text = detail;
            _announcement.EnableInClassList(ShownClass, true);
        }

        private void MarkOver(bool isOver)
        {
            if (isOver == _isOver) return;

            _isOver = isOver;
            _root.EnableInClassList(MatchOverClass, isOver);
        }

        private string NameOf(MatchOutcome outcome) => outcome switch
        {
            MatchOutcome.FighterWins => _fighterWins,
            MatchOutcome.OpponentWins => _opponentWins,
            _ => "DRAW",
        };

        private static void ShowRounds(VisualElement[] rounds, int won)
        {
            for (var i = 0; i < rounds.Length; i++) rounds[i].EnableInClassList(WonClass, i < won);
        }

        private static VisualElement[] AddRounds(VisualElement row)
        {
            row.Clear();
            var rounds = new VisualElement[Match.RoundsToWin];
            for (var i = 0; i < rounds.Length; i++)
            {
                rounds[i] = new VisualElement();
                rounds[i].AddToClassList("round");
                row.Add(rounds[i]);
            }

            return rounds;
        }

        private static void Remove(VisualElement root, string className) =>
            root.Query(className: className).ForEach(element => element.RemoveFromHierarchy());
    }
}
