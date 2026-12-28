namespace Threnos.Game
{
    /// <summary>
    /// Which screen leads to which. Every method returns whether it did something: a press that does not belong to the
    /// current screen is ignored, so a late tap can never skip a step.
    /// </summary>
    public sealed class ScreenFlow
    {
        private GameScreen _settingsOpenedFrom;
        private GameScreen _controlsOpenedFrom;
        private GameScreen _learnsFor;

        /// <param name="knowsControls">Whether the controls page was already read before the first fight.</param>
        public ScreenFlow(bool knowsControls)
        {
            KnowsControls = knowsControls;
        }

        public GameScreen Current { get; private set; } = GameScreen.Loading;

        /// <summary>False until the player has gone past the controls page into their first fight.</summary>
        public bool KnowsControls { get; private set; }

        /// <summary>Whether the controls page is the one shown before the first fight, which leads on to it.</summary>
        public bool IsLearning => Current == GameScreen.Controls && _controlsOpenedFrom == GameScreen.Menu;

        /// <summary>Whether the controls page leads to the page for playing a friend, and not straight into a fight.</summary>
        public bool LearnsForFriend => IsLearning && _learnsFor == GameScreen.Friend;

        /// <summary>Whether the fight is practice, chosen in the menu. It stays so until the menu is asked again.</summary>
        public bool IsPractice { get; private set; }

        /// <summary>Whether there is a room with a friend. The fight in it cannot be stopped or started over by one of the two.</summary>
        public bool IsOnline { get; private set; }

        public bool FinishLoading() => Go(GameScreen.Loading, GameScreen.Menu);

        /// <summary>Rounds, a clock and a winner. Opens the controls page first, if it was never read.</summary>
        public bool PlayMatch() => EnterFight(asPractice: false);

        /// <summary>No rounds and no end. Opens the controls page first, if it was never read.</summary>
        public bool Practice() => EnterFight(asPractice: true);

        /// <summary>To the page for playing a friend. Opens the controls page first, if it was never read.</summary>
        public bool PlayFriend()
        {
            if (Current != GameScreen.Menu) return false;

            IsPractice = false;
            return LearnThenGo(GameScreen.Friend);
        }

        public bool EnterRoom()
        {
            if (!Go(GameScreen.Friend, GameScreen.Room)) return false;

            IsOnline = true;
            return true;
        }

        /// <summary>Both were ready.</summary>
        public bool BeginOnline() =>
            IsOnline && (Go(GameScreen.Room, GameScreen.Fight) || Go(GameScreen.Result, GameScreen.Fight));

        /// <summary>After a match, to choose something else.</summary>
        public bool BackToRoom() => IsOnline && Go(GameScreen.Result, GameScreen.Room);

        /// <summary>The room is gone, wherever the player is.</summary>
        public bool LoseRoom()
        {
            if (!IsOnline) return false;

            IsOnline = false;
            Current = GameScreen.Friend;
            return true;
        }

        /// <summary>From the controls page on to what was chosen in the menu.</summary>
        public bool StartFirstFight()
        {
            if (!IsLearning) return false;

            KnowsControls = true;
            return Go(GameScreen.Controls, _learnsFor);
        }

        public bool Pause() => Go(GameScreen.Fight, GameScreen.Pause);

        public bool Resume() => Go(GameScreen.Pause, GameScreen.Fight);

        public bool Restart() => !IsOnline && Go(GameScreen.Pause, GameScreen.Fight);

        public bool ShowControls() => OpenControls(GameScreen.Pause);

        /// <summary>Out of a fight, and out of the room if there is one.</summary>
        public bool QuitToMenu()
        {
            if (!Go(GameScreen.Pause, GameScreen.Menu) && !Go(GameScreen.Result, GameScreen.Menu)) return false;

            IsOnline = false;
            return true;
        }

        /// <summary>An online fight goes on behind the pause page and what it leads to, so it can end there too.</summary>
        public bool EndMatch() =>
            Go(GameScreen.Fight, GameScreen.Result) || (IsOnline && (Go(GameScreen.Pause, GameScreen.Result) ||
            Go(GameScreen.Controls, GameScreen.Result) || Go(GameScreen.Settings, GameScreen.Result) ||
            Go(GameScreen.Credits, GameScreen.Result)));

        public bool Rematch() => !IsOnline && Go(GameScreen.Result, GameScreen.Fight);

        public bool OpenSettings()
        {
            var from = Current;
            if (!Go(GameScreen.Menu, GameScreen.Settings) && !Go(GameScreen.Pause, GameScreen.Settings)) return false;

            _settingsOpenedFrom = from;
            return true;
        }

        public bool OpenCredits() => Go(GameScreen.Settings, GameScreen.Credits);

        /// <summary>Not from a fight: a friend in the room would be left standing if the account was deleted.</summary>
        public bool MayOpenAccount => Current == GameScreen.Settings && _settingsOpenedFrom == GameScreen.Menu;

        public bool OpenAccount() => MayOpenAccount && Go(GameScreen.Settings, GameScreen.Account);

        public bool OpenDeletion() => Go(GameScreen.Account, GameScreen.Deletion);

        /// <summary>The account is gone.</summary>
        public bool FinishDeletion() => Go(GameScreen.Deletion, GameScreen.Account);

        /// <summary>
        /// The back button of the phone, Escape, and the back buttons on the pages. False means there is nothing to go
        /// back to: the player wants to leave the app.
        /// </summary>
        public bool Back() => Current switch
        {
            GameScreen.Fight => Pause(),
            GameScreen.Pause => Resume(),
            GameScreen.Result => BackToRoom() || QuitToMenu(),
            GameScreen.Friend => Go(GameScreen.Friend, GameScreen.Menu),
            GameScreen.Room => LoseRoom(),
            GameScreen.Settings => Go(GameScreen.Settings, _settingsOpenedFrom),
            GameScreen.Credits => Go(GameScreen.Credits, GameScreen.Settings),
            GameScreen.Account => Go(GameScreen.Account, GameScreen.Settings),
            GameScreen.Deletion => Go(GameScreen.Deletion, GameScreen.Account),
            GameScreen.Controls => Go(GameScreen.Controls, _controlsOpenedFrom),
            _ => false,
        };

        private bool EnterFight(bool asPractice)
        {
            if (Current != GameScreen.Menu) return false;

            IsPractice = asPractice;
            return LearnThenGo(GameScreen.Fight);
        }

        private bool LearnThenGo(GameScreen to)
        {
            if (KnowsControls) return Go(GameScreen.Menu, to);

            _learnsFor = to;
            return OpenControls(GameScreen.Menu);
        }

        private bool OpenControls(GameScreen from)
        {
            if (!Go(from, GameScreen.Controls)) return false;

            _controlsOpenedFrom = from;
            return true;
        }

        private bool Go(GameScreen from, GameScreen to)
        {
            if (Current != from) return false;

            Current = to;
            return true;
        }
    }
}
