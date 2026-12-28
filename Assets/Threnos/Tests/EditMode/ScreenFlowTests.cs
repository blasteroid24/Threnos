using NUnit.Framework;
using Threnos.Game;

namespace Threnos.Tests
{
    /// <summary>Checks every way from one screen to another.</summary>
    public sealed class ScreenFlowTests
    {
        [Test]
        public void TheApp_OpensOnLoading_ThenMenu()
        {
            var flow = new ScreenFlow(knowsControls: true);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Loading));
            Assert.That(flow.FinishLoading(), Is.True);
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
        public void ARoom_LeadsToTheFight_AndBack()
        {
            var flow = At(GameScreen.Menu);
            Assert.That(flow.EnterRoom(), Is.False);
            Assert.That(flow.PlayFriend(), Is.True);
            Assert.That((flow.Current, flow.IsOnline), Is.EqualTo((GameScreen.Friend, false)));
            Assert.That(flow.EnterRoom(), Is.True);
            Assert.That((flow.Current, flow.IsOnline), Is.EqualTo((GameScreen.Room, true)));
            Assert.That(flow.BeginOnline(), Is.True);
            Assert.That(flow.EndMatch(), Is.True);
            Assert.That(flow.Rematch(), Is.False, "One alone cannot decide that");
            Assert.That(flow.BeginOnline(), Is.True);
            flow.EndMatch();
            Assert.That(flow.Back(), Is.True);
            Assert.That((flow.Current, flow.IsOnline), Is.EqualTo((GameScreen.Room, true)));
            Assert.That(flow.Back(), Is.True);
            Assert.That((flow.Current, flow.IsOnline), Is.EqualTo((GameScreen.Friend, false)));
            Assert.That(flow.Back(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Menu));
        }

        [Test]
        public void AnOnlineFight_CannotBeStartedOver_AndLeavingItLeavesTheRoom()
        {
            var flow = InRoom();
            flow.BeginOnline();
            flow.Pause();
            Assert.That(flow.Restart(), Is.False);
            Assert.That(flow.QuitToMenu(), Is.True);
            Assert.That((flow.Current, flow.IsOnline), Is.EqualTo((GameScreen.Menu, false)));
            Assert.That(flow.BeginOnline(), Is.False);
        }

        /// <summary>The fight goes on behind these pages, so it also ends behind them.</summary>
        [Test]
        public void AnOnlineFight_ShowsItsResult_WhateverPageIsOpen(
            [Values(GameScreen.Fight, GameScreen.Pause, GameScreen.Controls, GameScreen.Settings, GameScreen.Credits)] GameScreen page)
        {
            var flow = InRoom();
            Assert.That(flow.EndMatch(), Is.False, "In the room there is no fight to end.");
            flow.BeginOnline();
            if (page != GameScreen.Fight) flow.Pause();
            if (page == GameScreen.Controls) flow.ShowControls();
            if (page is GameScreen.Settings or GameScreen.Credits) flow.OpenSettings();
            if (page == GameScreen.Credits) flow.OpenCredits();
            Assert.That(flow.Current, Is.EqualTo(page));

            Assert.That(flow.EndMatch(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Result));
            Assert.That(flow.EndMatch(), Is.False);
        }

        [Test]
        public void WhenTheRoomIsLost_EveryPageLeadsBackToTheStart()
        {
            var flow = InRoom();
            flow.BeginOnline();
            flow.Pause();
            flow.OpenSettings();
            Assert.That(flow.LoseRoom(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Friend));
            Assert.That(flow.LoseRoom(), Is.False);
        }

        [Test]
        public void WhoeverHasNotSeenTheControls_SeesThemBeforeAFriendToo()
        {
            var flow = At(GameScreen.Menu, knowsControls: false);
            flow.PlayFriend();
            Assert.That((flow.Current, flow.IsLearning, flow.LearnsForFriend), Is.EqualTo((GameScreen.Controls, true, true)));
            Assert.That(flow.StartFirstFight(), Is.True);
            Assert.That(flow.Current, Is.EqualTo(GameScreen.Friend));
        }

        [Test]
        public void TheAccount_IsReachedFromTheMenu_ButNotFromAFight()
        {
            var flow = At(GameScreen.Menu);
            Assert.That(flow.OpenAccount(), Is.False);
            flow.OpenSettings();
            Assert.That((flow.MayOpenAccount, flow.OpenAccount(), flow.OpenDeletion()), Is.EqualTo((true, true, true)));
            Assert.That((flow.Back(), flow.Current), Is.EqualTo((true, GameScreen.Account)));
            flow.OpenDeletion();
            Assert.That((flow.FinishDeletion(), flow.Current), Is.EqualTo((true, GameScreen.Account)));
            Assert.That(flow.FinishDeletion(), Is.False);
            Assert.That((flow.Back(), flow.Current), Is.EqualTo((true, GameScreen.Settings)));

            var fighting = At(GameScreen.Settings);
            Assert.That((fighting.MayOpenAccount, fighting.OpenAccount()), Is.EqualTo((false, false)));
        }

        private static ScreenFlow InRoom()
        {
            var flow = At(GameScreen.Menu);
            flow.PlayFriend();
            flow.EnterRoom();
            return flow;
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
            if (screen != GameScreen.Menu) Assert.That(flow.Practice(), Is.False);
            if (screen != GameScreen.Menu) Assert.That(flow.PlayFriend(), Is.False);
            if (screen != GameScreen.Friend) Assert.That(flow.EnterRoom(), Is.False);
            if (screen != GameScreen.Room) Assert.That(flow.BeginOnline(), Is.False);
            if (screen != GameScreen.Room) Assert.That(flow.LoseRoom(), Is.False);
            Assert.That(flow.BackToRoom(), Is.False);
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
            if (screen == GameScreen.Menu) return flow;

            if (screen is GameScreen.Friend or GameScreen.Room)
            {
                flow.PlayFriend();
                if (screen == GameScreen.Room) flow.EnterRoom();
                Assert.That(flow.Current, Is.EqualTo(screen));
                return flow;
            }

            if (screen is GameScreen.Account or GameScreen.Deletion)
            {
                flow.OpenSettings();
                flow.OpenAccount();
                if (screen == GameScreen.Deletion) flow.OpenDeletion();
                Assert.That(flow.Current, Is.EqualTo(screen));
                return flow;
            }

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
