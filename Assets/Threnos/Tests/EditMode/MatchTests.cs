using System;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    public sealed class MatchTests
    {
        private const int KickRange = 1100;

        private Match _match;

        [SetUp]
        public void SetUp()
        {
            _match = NewMatch(seed: 1);
            _match.OpponentRests = true;
        }

        [Test]
        public void Intro_LastsNinetyTicks_AndNobodyCanActDuringIt()
        {
            var start = _match.Fight.Distance;
            for (var i = 0; i < 89; i++) Hold(FighterButtons.Forward);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.Intro));

            Hold(FighterButtons.Forward);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.Fighting));
            Assert.That(_match.Fight.Distance, Is.EqualTo(start));
            Assert.That(_match.TicksLeft, Is.EqualTo(3600));

            Hold(FighterButtons.Forward);
            Assert.That(_match.Fight.Distance, Is.LessThan(start));
            Assert.That(_match.TicksLeft, Is.EqualTo(3599));
            Assert.That(_match.SecondsLeft, Is.EqualTo(60));
        }

        [Test]
        public void TheEntrance_LastsTwoHundredFortyFourTicks_BeforeTheFirstRoundOnly_AndNobodyCanActDuringIt()
        {
            _match.Restart(asPractice: false, withEntrance: true);
            var start = _match.Fight.Distance;
            Assert.That((_match.Phase, _match.OpeningTicksLeft), Is.EqualTo((MatchPhase.Entrance, 334)));
            for (var i = 0; i < 243; i++) Hold(FighterButtons.Forward);
            Assert.That((_match.Phase, _match.OpeningTicksLeft), Is.EqualTo((MatchPhase.Entrance, 91)));

            Hold(FighterButtons.Forward);
            Assert.That((_match.Phase, _match.PhaseTick, _match.OpeningTicksLeft), Is.EqualTo((MatchPhase.Intro, 0, 90)));
            Assert.That((_match.Fight.Distance, _match.TicksLeft, _match.Round), Is.EqualTo((start, 3600, 1)));
            LoseRound();
            Assert.That((_match.Round, _match.Phase, _match.OpeningTicksLeft), Is.EqualTo((2, MatchPhase.Intro, 0)));

            _match.Restart();
            Assert.That((_match.Phase, _match.OpeningTicksLeft), Is.EqualTo((MatchPhase.Intro, 0)), "A rematch goes on at once.");
            _match.Restart(asPractice: true, withEntrance: true);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.Fighting), "Practice starts at once.");
        }

        [Test]
        public void TheEntrance_CanBeSkipped_AndNothingElse()
        {
            _match.Restart(asPractice: false, withEntrance: true);
            Wait(40);
            _match.SkipEntrance();
            Assert.That((_match.Phase, _match.PhaseTick, _match.OpeningTicksLeft), Is.EqualTo((MatchPhase.Intro, 0, 0)));

            Wait(30);
            _match.SkipEntrance();
            Assert.That((_match.Phase, _match.PhaseTick), Is.EqualTo((MatchPhase.Intro, 30)));
        }

        [Test]
        public void Round_EndsAfterExactlySixtySeconds_AndTheHealthierSideWins()
        {
            StartFighting();
            LandKick();
            while (_match.TicksLeft > 1) Wait(1);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.Fighting));
            Assert.That(_match.SecondsLeft, Is.EqualTo(1));

            Wait(1);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.RoundOver));
            Assert.That(_match.EndedByTime, Is.True);
            Assert.That(_match.RoundOutcome, Is.EqualTo(MatchOutcome.FighterWins));
        }

        [Test]
        public void ClockRunsOut_AfterThreeThousandSixHundredTicks()
        {
            StartFighting();
            Wait(3599);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.Fighting));
            Wait(1);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.RoundOver));
        }

        [Test]
        public void MoveStartedInTime_StillCounts_ButALaterPressDoesNot()
        {
            StartFighting();
            WalkIn();
            while (_match.TicksLeft > 5) Wait(1);
            Press(FighterButtons.Light);
            Wait(4);
            Assert.That(_match.TicksLeft, Is.Zero);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.Fighting));

            for (var i = 0; i < 60 && _match.Phase == MatchPhase.Fighting; i++) Press(FighterButtons.Light);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.RoundOver));
            Assert.That(_match.Fight.Opponent.TotalDamage, Is.EqualTo(5), "Only the jab was in time.");
            Assert.That(_match.RoundOutcome, Is.EqualTo(MatchOutcome.FighterWins));
        }

        [Test]
        public void EmptyHealth_EndsTheRoundOnTheTickOfTheHit_AndStaysEmpty()
        {
            StartFighting();
            for (var i = 0; i < 14; i++) LandKick();
            Assert.That(_match.Fight.Opponent.Health, Is.EqualTo(20));
            Press(FighterButtons.Heavy);
            Wait(12);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.Fighting));
            Wait(1);

            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.RoundOver));
            Assert.That(_match.EndedByTime, Is.False);
            Assert.That(_match.RoundOutcome, Is.EqualTo(MatchOutcome.FighterWins));
            Assert.That(_match.FighterRounds, Is.EqualTo(1));
            Wait(Match.RoundOverTicks - 1);
            Assert.That(_match.Fight.Opponent.Action, Is.EqualTo(FighterAction.Down));
        }

        [Test]
        public void Power_StartsFull_FallsWithASpecial_AndFillsUpAgain()
        {
            Assert.That(_match.Fight.Fighter.Power, Is.EqualTo(100));
            StartFighting();
            Press(FighterButtons.Special);
            Assert.That(_match.Fight.Fighter.Power, Is.Zero);
            Wait(60);
            Assert.That(_match.Fight.Fighter.Power, Is.EqualTo(2));
            LandKick();
            Assert.That(_match.Fight.Fighter.Power, Is.InRange(15, 18), "The kick gives 12, waiting the rest.");
        }

        [Test]
        public void NextRound_StartsFresh()
        {
            StartFighting();
            LandKick();
            foreach (var press in _match.Fight.Fighter.Data.FindMove("needle-step").Command) Press(press);
            WaitUntil(() => _match.Fight.Fighter.Move?.Id == "needle-step");
            Assert.That(_match.Fight.Fighter.Power, Is.EqualTo(75));
            _match.Fight.HurtFighter(1000);
            Wait(1);
            Assert.That(_match.RoundOutcome, Is.EqualTo(MatchOutcome.OpponentWins));
            Wait(149);
            Assert.That(_match.Round, Is.EqualTo(1));

            Wait(1);
            Assert.That(_match.RoundBegins, Is.True);
            Assert.That(_match.Round, Is.EqualTo(2));
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.Intro));
            Assert.That(_match.TicksLeft, Is.EqualTo(3600));
            Assert.That(_match.Fight.Fighter.Health, Is.EqualTo(300));
            Assert.That(_match.Fight.Fighter.Power, Is.EqualTo(100));
            Assert.That(_match.Fight.Opponent.Health, Is.EqualTo(300));
            Wait(1);
            Assert.That(_match.RoundBegins, Is.False);
        }

        [Test]
        public void TwoRounds_WinTheMatch_AndARematchStartsOver()
        {
            LoseRound();
            Assert.That(_match.Outcome, Is.EqualTo(MatchOutcome.Undecided));
            LoseRound();
            Assert.That(_match.Outcome, Is.EqualTo(MatchOutcome.OpponentWins));
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.MatchOver));
            Wait(1000);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.MatchOver));

            _match.Restart();
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.Intro));
            Assert.That(_match.Round, Is.EqualTo(1));
            Assert.That(_match.OpponentRounds, Is.Zero);
            Assert.That(_match.Outcome, Is.EqualTo(MatchOutcome.Undecided));
        }

        [Test]
        public void OneRoundEach_LeadsToAFinalRound()
        {
            LoseRound();
            Assert.That(_match.IsFinalRound, Is.False);
            StartFighting();
            LandKick();
            FinishRound();
            Assert.That(_match.Round, Is.EqualTo(3));
            Assert.That(_match.IsFinalRound, Is.True);

            StartFighting();
            LandKick();
            FinishRound();
            Assert.That(_match.Outcome, Is.EqualTo(MatchOutcome.FighterWins));
        }

        [Test]
        public void EqualHealth_GivesBothTheRound_AndTwiceIsADraw()
        {
            StartFighting();
            FinishRound();
            Assert.That((_match.FighterRounds, _match.OpponentRounds), Is.EqualTo((1, 1)));
            StartFighting();
            FinishRound();
            Assert.That(_match.Outcome, Is.EqualTo(MatchOutcome.Draw));
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.MatchOver));
        }

        [Test]
        public void LastChord_StopsTheClock_AndIsNeverCutOff()
        {
            StartFighting();
            for (var i = 0; i < 13; i++) LandKick();
            _match.Fight.FillPower();
            Press(FighterButtons.Special);
            while (_match.Fight.Fighter.Action != FighterAction.Finisher) Wait(1);
            var left = _match.TicksLeft;

            while (_match.Fight.Fighter.Action == FighterAction.Finisher)
            {
                Assert.That(_match.Phase, Is.EqualTo(MatchPhase.Fighting));
                Assert.That(_match.TicksLeft, Is.EqualTo(left));
                Wait(1);
            }

            Assert.That(_match.Fight.Opponent.TotalDamage, Is.EqualTo(320));
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.RoundOver));
        }

        [Test]
        public void SameInputs_GiveTheSameMatch()
        {
            _match.OpponentRests = false;
            var other = NewMatch(seed: 1);
            var random = new System.Random(4);
            for (var tick = 0; tick < 20000; tick++)
            {
                var input = new FighterInput((FighterButtons)random.Next(512), (FighterButtons)random.Next(512));
                _match.Tick(input);
                other.Tick(input);
                Assert.That(
                    (other.Phase, other.PhaseTick, other.TicksLeft, other.Fight.Fighter.Power, other.Fight.Opponent.Health),
                    Is.EqualTo((_match.Phase, _match.PhaseTick, _match.TicksLeft, _match.Fight.Fighter.Power,
                        _match.Fight.Opponent.Health)), $"Tick {tick}");
            }

            Assert.That(_match.Outcome, Is.Not.EqualTo(MatchOutcome.Undecided), "It never finished a match.");
        }

        private static Match NewMatch(int seed)
        {
            var marrow = FighterFile.Parse(Load("marrow-quill"));
            return new Match(marrow, marrow, new OpponentMind(SixFighters.LoadMind(), seed));
        }

        private static string Load(string name) =>
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{name}.json").text;

        private void StartFighting() => WaitUntil(() => _match.Phase == MatchPhase.Fighting);

        private void WalkIn()
        {
            while (_match.Fight.Distance > KickRange) Hold(FighterButtons.Forward);
        }

        private void LandKick()
        {
            var before = _match.Fight.Opponent.TotalDamage;
            WalkIn();
            Press(FighterButtons.Heavy);
            Wait(70);
            Assert.That(_match.Fight.Opponent.TotalDamage, Is.EqualTo(before + 20));
        }

        private void LoseRound()
        {
            StartFighting();
            _match.Fight.HurtFighter(1000);
            FinishRound();
        }

        /// <summary>Waits for the end of the round and of its announcement.</summary>
        private void FinishRound()
        {
            WaitUntil(() => _match.Phase == MatchPhase.RoundOver);
            WaitUntil(() => _match.Phase != MatchPhase.RoundOver);
        }

        private void WaitUntil(Func<bool> done)
        {
            for (var i = 0; !done(); i++)
            {
                Assert.That(i, Is.LessThan(5000), "It never happened.");
                Wait(1);
            }
        }

        private void Press(FighterButtons button) => _match.Tick(new FighterInput(button, button));

        private void Hold(FighterButtons button) => _match.Tick(new FighterInput(button, FighterButtons.None));

        private void Wait(int ticks)
        {
            for (var i = 0; i < ticks; i++) _match.Tick(default);
        }
    }
}
