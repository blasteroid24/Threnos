using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Practice against the opponent: no rounds, no clock, nobody is beaten, and everything fills up again.</summary>
    public sealed class PracticeMatchTests
    {
        private Match _match;

        private FighterState Fighter => _match.Fight.Fighter;
        private FighterState Opponent => _match.Fight.Opponent;

        [SetUp]
        public void SetUp()
        {
            var marrow = FighterFile.Parse(Load("marrow-quill"));
            _match = new Match(marrow, marrow, new OpponentMind(MindFile.Parse(Load("opponent-medium")), 1)) { OpponentRests = true };
            _match.Restart(asPractice: true);
        }

        [Test]
        public void ItStartsAtOnce_AndNeverEnds()
        {
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.Fighting));
            var time = _match.TicksLeft;
            Wait(Match.RoundTicks + 10);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.Fighting));
            Assert.That(_match.TicksLeft, Is.EqualTo(time));
            Assert.That(_match.Round, Is.EqualTo(1));
        }

        [Test]
        public void ThePlayersPower_IsAlwaysFull_ButNotTheOpponents()
        {
            for (var i = 0; i < 60; i++)
            {
                var press = i == 0 ? FighterButtons.Special : FighterButtons.None;
                _match.Tick(new FighterInput(press, press));
                Assert.That(Fighter.Power, Is.EqualTo(Fighter.Data.MaxPower), $"Tick {i}");
            }

            _match.OpponentRests = false;
            var spent = false;
            for (var i = 0; i < 3000; i++)
            {
                Wait(1);
                spent |= Opponent.Power < Opponent.Data.MaxPower;
            }

            Assert.That(spent, Is.True);
        }

        [Test]
        public void Health_IsFullAgain_OneSecondAfterTheLastHit()
        {
            Wait(1);
            _match.Fight.HurtFighter(50);
            Wait(60);
            Assert.That(Fighter.Health, Is.EqualTo(Fighter.Data.Health - 50));
            Wait(1);
            Assert.That(Fighter.Health, Is.EqualTo(Fighter.Data.Health));
        }

        [Test]
        public void ANewHit_StartsTheSecondAgain()
        {
            Wait(1);
            _match.Fight.HurtFighter(50);
            Wait(40);
            _match.Fight.HurtFighter(50);
            Wait(40);
            Assert.That(Fighter.Health, Is.EqualTo(Fighter.Data.Health - 100));
        }

        [Test]
        public void NobodyIsBeaten()
        {
            Wait(1);
            _match.Fight.HurtFighter(1000);
            Assert.That(Fighter.Health, Is.EqualTo(1));
            Wait(1);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.Fighting));
            Assert.That(Fighter.Action, Is.Not.EqualTo(FighterAction.Down));
        }

        [Test]
        public void AMatchAfterPractice_HasItsRoundsAgain()
        {
            _match.Restart(asPractice: false);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.Intro));
            Wait(Match.IntroTicks);
            _match.Fight.HurtFighter(1000);
            Wait(1);
            Assert.That(Fighter.Health, Is.Zero);
            Assert.That(_match.Phase, Is.EqualTo(MatchPhase.RoundOver));
        }

        private void Wait(int ticks)
        {
            for (var i = 0; i < ticks; i++) _match.Tick(default);
        }

        private static string Load(string name) =>
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{name}.json").text;
    }
}
