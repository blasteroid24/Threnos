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

        /// <param name="knowsControls">Whether the controls page was already read before the first fight.</param>
        public ScreenFlow(bool knowsControls)
        {
            KnowsControls = knowsControls;
        }

        public GameScreen Current { get; private set; } = GameScreen.Loading;

        /// <summary>False until the player has gone past the controls page into their first fight.</summary>
        public bool KnowsControls { get; private set; }

        /// <summary>Whether the controls page is the one shown before the first fight, which leads into it.</summary>
        public bool IsLearning => Current == GameScreen.Controls && _controlsOpenedFrom == GameScreen.Menu;

        /// <summary>Whether the fight is practice, chosen in the menu. It stays so until the menu is asked again.</summary>
        public bool IsPractice { get; private set; }

        public bool FinishLoading() => Go(GameScreen.Loading, GameScreen.Title);

        public bool Begin() => Go(GameScreen.Title, GameScreen.Menu);

        /// <summary>Rounds, a clock and a winner. Opens the controls page first, if it was never read.</summary>
        public bool PlayMatch() => EnterFight(asPractice: false);

        /// <summary>No rounds and no end. Opens the controls page first, if it was never read.</summary>
        public bool Practice() => EnterFight(asPractice: true);

        /// <summary>From the controls page into the first fight.</summary>
        public bool StartFirstFight()
        {
            if (!IsLearning) return false;

            KnowsControls = true;
            return Go(GameScreen.Controls, GameScreen.Fight);
        }

        public bool Pause() => Go(GameScreen.Fight, GameScreen.Pause);

        public bool Resume() => Go(GameScreen.Pause, GameScreen.Fight);

        public bool Restart() => Go(GameScreen.Pause, GameScreen.Fight);

        public bool ShowControls() => OpenControls(GameScreen.Pause);

        public bool QuitToMenu() => Go(GameScreen.Pause, GameScreen.Menu) || Go(GameScreen.Result, GameScreen.Menu);

        public bool EndMatch() => Go(GameScreen.Fight, GameScreen.Result);

        public bool Rematch() => Go(GameScreen.Result, GameScreen.Fight);

        public bool OpenSettings()
        {
            var from = Current;
            if (!Go(GameScreen.Menu, GameScreen.Settings) && !Go(GameScreen.Pause, GameScreen.Settings)) return false;

            _settingsOpenedFrom = from;
            return true;
        }

        public bool OpenCredits() => Go(GameScreen.Settings, GameScreen.Credits);

        /// <summary>
        /// The back button of the phone, Escape, and the back buttons on the pages. False means there is nothing to go
        /// back to: the player wants to leave the app.
        /// </summary>
        public bool Back() => Current switch
        {
            GameScreen.Fight => Pause(),
            GameScreen.Pause => Resume(),
            GameScreen.Result => QuitToMenu(),
            GameScreen.Settings => Go(GameScreen.Settings, _settingsOpenedFrom),
            GameScreen.Credits => Go(GameScreen.Credits, GameScreen.Settings),
            GameScreen.Controls => Go(GameScreen.Controls, _controlsOpenedFrom),
            _ => false,
        };

        private bool EnterFight(bool asPractice)
        {
            if (Current != GameScreen.Menu) return false;

            IsPractice = asPractice;
            if (KnowsControls) return Go(GameScreen.Menu, GameScreen.Fight);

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
