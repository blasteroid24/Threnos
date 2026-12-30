using System.Collections.Generic;
using Threnos.Online;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The page about the player: their name, their matches and their number, and the page to delete all of it.</summary>
    internal sealed class AccountView
    {
        private const string BusyClass = "account--busy";

        private readonly Texts _texts;
        private readonly Label _name;
        private readonly Label _number;
        private readonly Label _state;
        private readonly Label _echo;
        private readonly Label _friends;
        private readonly Label _message;
        private readonly VisualElement _copy;
        private readonly VisualElement _achievements;
        private readonly VisualElement _google;
        private readonly VisualElement _signOut;
        private readonly VisualElement _page;
        private readonly VisualElement _deletion;
        private readonly List<(string Fighter, Label Echo, Label Friends)> _cells = new List<(string, Label, Label)>();

        public AccountView(VisualElement root, IReadOnlyList<PlayableFighter> fighters, Texts texts)
        {
            _texts = texts;
            _name = root.Q<Label>("player-name");
            _number = root.Q<Label>("player-number");
            _state = root.Q<Label>("account-state");
            _echo = root.Q<Label>("record-echo");
            _friends = root.Q<Label>("record-friends");
            _message = root.Q<Label>("deletion-message");
            _copy = root.Q("copy-number");
            _achievements = root.Q("open-achievements");
            _google = root.Q("use-google");
            _signOut = root.Q("sign-out");
            _page = root.Q("account");
            _deletion = root.Q("deletion");
            var columns = new List<VisualElement>();
            foreach (var fighter in fighters)
            {
                var cell = new VisualElement();
                cell.AddToClassList("record");
                var face = new SlantedPicture(fighter.Portrait);
                face.AddToClassList("record__face");
                cell.Add(face);
                _cells.Add((fighter.File.name, Line(cell), Line(cell)));
                columns.Add(cell);
            }

            Records = new RecordRow(root.Q<FilmFrame>("record-fighters"), columns);
        }

        /// <summary>One column for each fighter.</summary>
        public RecordRow Records { get; }

        /// <param name="note">What has just happened, or an empty text for what belongs there.</param>
        public void Show(AccountPlay account, bool hasAchievements, string note)
        {
            _name.text = PlayerNames.WordsFor(account.Progress.Name);
            _number.text = account.Number ?? _texts["account.no-number"];
            Show(_copy, account.Number != null);
            Show(_achievements, hasAchievements);
            Show(_google, account.OffersGoogle && !account.IsWithGoogle);
            Show(_signOut, account.IsWithGoogle);
            _state.text = note.Length > 0 ? note
                : account.Message.Length > 0 ? account.Message
                : account.IsBusy ? _texts["account.busy"]
                : _texts[WhereItIsKept(account.IsWithGoogle, account.OffersGoogle, account.IsSaved)];
            var total = account.Progress.Total();
            var sum = total.Sum();
            _echo.text = _texts.With("account.record", "won", sum.echoWins, "lost", sum.echoLosses);
            _friends.text = _texts.With("account.record", "won", sum.friendWins, "lost", sum.friendLosses);
            foreach (var (fighter, echo, friends) in _cells)
            {
                var record = total.Of(fighter);
                echo.text = $"{record.echoWins} : {record.echoLosses}";
                friends.text = $"{record.friendWins} : {record.friendLosses}";
            }

            _page.EnableInClassList(BusyClass, account.IsBusy);
            _deletion.EnableInClassList(BusyClass, account.IsBusy);
            _message.text = account.IsBusy ? _texts["deletion.busy"] : account.Message;
        }

        /// <summary>A guest's matches are lost with the phone, even if they are online too: nobody else can prove whose they are.</summary>
        /// <returns>The key of the words.</returns>
        internal static string WhereItIsKept(bool isWithGoogle, bool canSignIn, bool isSaved)
        {
            if (isWithGoogle) return isSaved ? "account.kept-with-google" : "account.kept-here";
            return canSignIn ? "account.only-here-sign-in" : "account.only-here";
        }

        private static void Show(VisualElement element, bool isShown) =>
            element.style.display = isShown ? DisplayStyle.Flex : DisplayStyle.None;

        private static Label Line(VisualElement cell)
        {
            var line = new Label();
            line.AddToClassList("record__line");
            cell.Add(line);
            return line;
        }
    }
}
