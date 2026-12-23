using NUnit.Framework;
using Threnos.Game;

namespace Threnos.Tests
{
    /// <summary>Checks every way from one screen to another.</summary>
    public sealed class ScreenFlowTests
    {
        [Test]
        public void TheApp_OpensOnLoading_ThenTitle_ThenMenu()
        {
            var flow = new ScreenFlow(knowsControls: true);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Loading));
            Assert.That(flow.FinishLoading(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Title));
            Assert.That(flow.Begin(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Menu));
        }

        [Test]
        public void Practice_StartsTheFight()
        {
            var flow = At(GameScreen.Menu);
            Assert.That(flow.Practice(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Fight));
        }

        [Test]
        public void TheChoiceInTheMenu_LastsUntilTheMenu()
        {
            var flow = At(GameScreen.Menu, knowsControls: false);
            flow.Practice();
            Assert.That(flow.IsPractice, Is.True);
            flow.StartFirstFight();
            Assert.That(flow.PlayMatch(), Is.False, "Not from inside a fight");
            flow.Pause();
            flow.Restart();
            Assert.That(flow.IsPractice, Is.True);
            flow.Pause();
            flow.QuitToMenu();
            Assert.That(flow.PlayMatch(), Is.True);
            Assert.That(flow.IsPractice, Is.False);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Fight));
        }

        [Test]
        public void TheFirstFight_ShowsTheControlsOnce()
        {
            var flow = At(GameScreen.Menu, knowsControls: false);
            flow.Practice();
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Controls));
            Assert.That(flow.IsLearning, Is.True);
            Assert.That(flow.StartFirstFight(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Fight));
            Assert.That(flow.KnowsControls, Is.True);

            flow.Pause();
            flow.QuitToMenu();
            flow.Practice();
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Fight));
        }

        [Test]
        public void LeavingTheControls_WithoutFighting_ShowsThemAgain()
        {
            var flow = At(GameScreen.Menu, knowsControls: false);
            flow.Practice();
            flow.Back();
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Menu));
            Assert.That(flow.KnowsControls, Is.False);
            flow.Practice();
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Controls));
        }

        [Test]
        public void Pause_LeadsBackToTheFight_ToANewOne_AndToTheMenu()
        {
            var flow = At(GameScreen.Pause);
            Assert.That(flow.Resume(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Fight));

            flow = At(GameScreen.Pause);
            Assert.That(flow.Restart(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Fight));

            flow = At(GameScreen.Pause);
            Assert.That(flow.QuitToMenu(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Menu));
        }

        [Test]
        public void ControlsUnderPause_LeadBackToPause_NotIntoAFight()
        {
            var flow = At(GameScreen.Pause);
            Assert.That(flow.ShowControls(), Is.True);
            Assert.That(flow.IsLearning, Is.False);
            Assert.That(flow.StartFirstFight(), Is.False);
            Assert.That(flow.Back(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Pause));
        }

        [TestCase(GameScreen.Menu)]
        [TestCase(GameScreen.Pause)]
        public void SettingsAndCredits_LeadBackOneAtATime(GameScreen from)
        {
            var flow = At(from);
            Assert.That(flow.OpenSettings(), Is.True);
            Assert.That(flow.OpenCredits(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Credits));
            flow.Back();
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Settings));
            flow.Back();
            Assert.That(flow.Current, Is.EqualTo(from));
        }

        [Test]
        public void Result_LeadsToARematch_OrTheMenu()
        {
            var flow = At(GameScreen.Result);
            Assert.That(flow.Rematch(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Fight));

            flow = At(GameScreen.Result);
            Assert.That(flow.QuitToMenu(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Menu));
        }

        [TestCase(GameScreen.Loading)]
        [TestCase(GameScreen.Title)]
        [TestCase(GameScreen.Menu)]
        public void Back_LeavesTheApp_WhereNothingIsBehind(GameScreen screen)
        {
            var flow = At(screen);
            Assert.That(flow.Back(), Is.False);
            Assert.That(flow.Current, Is.EqualTo(screen));
        }

        [TestCase(GameScreen.Fight, GameScreen.Pause)]
        [TestCase(GameScreen.Pause, GameScreen.Fight)]
        [TestCase(GameScreen.Result, GameScreen.Menu)]
        public void Back_GoesOneScreenBack(GameScreen from, GameScreen to)
        {
            var flow = At(from);
            Assert.That(flow.Back(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(to));
        }

        /// <summary>A second tap that arrives late must not skip a screen.</summary>
        [Test]
        public void PressesThatBelongToAnotherScreen_DoNothing(
            [Values] GameScreen screen)
        {
            var flow = At(screen);
            if (screen != GameScreen.Loading) Assert.That(flow.FinishLoading(), Is.False);
            if (screen != GameScreen.Title) Assert.That(flow.Begin(), Is.False);
            if (screen != GameScreen.Menu) Assert.That(flow.Practice(), Is.False);
            if (screen != GameScreen.Fight) Assert.That(flow.Pause(), Is.False);
            if (screen != GameScreen.Fight) Assert.That(flow.EndMatch(), Is.False);
            if (screen != GameScreen.Pause) Assert.That(flow.Resume(), Is.False);
            if (screen != GameScreen.Pause) Assert.That(flow.Restart(), Is.False);
            if (screen != GameScreen.Pause) Assert.That(flow.ShowControls(), Is.False);
            if (screen != GameScreen.Result) Assert.That(flow.Rematch(), Is.False);
            if (screen != GameScreen.Settings) Assert.That(flow.OpenCredits(), Is.False);
            if (screen is not (GameScreen.Pause or GameScreen.Result)) Assert.That(flow.QuitToMenu(), Is.False);
            if (screen is not (GameScreen.Menu or GameScreen.Pause)) Assert.That(flow.OpenSettings(), Is.False);
            Assert.That(flow.StartFirstFight(), Is.False);
            Assert.That(flow.Current, Is.EqualTo(screen));
        }

        private static ScreenFlow At(GameScreen screen, bool knowsControls = true)
        {
            var flow = new ScreenFlow(knowsControls);
            if (screen == GameScreen.Loading) return flow;

            flow.FinishLoading();
            if (screen == GameScreen.Title) return flow;

            flow.Begin();
            if (screen == GameScreen.Menu) return flow;

            flow.Practice();
            if (screen == GameScreen.Fight) return flow;

            if (screen == GameScreen.Result) flow.EndMatch();
            else flow.Pause();
            if (screen == GameScreen.Controls) flow.ShowControls();
            if (screen is GameScreen.Settings or GameScreen.Credits) flow.OpenSettings();
            if (screen == GameScreen.Credits) flow.OpenCredits();
            Assert.That(flow.Current, Is.EqualTo(screen));
            return flow;
        }
    }
}
