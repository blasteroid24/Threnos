using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Online;

namespace Threnos.Tests
{
    public sealed class ShownEventsTests
    {
        private ShownEvents _events;
        private Fight _fight;
        private MoveData _jab;

        [SetUp]
        public void Make()
        {
            _events = new ShownEvents();
            var fighter = SixFighters.Load("marrow-quill");
            _fight = Fight.Duel(fighter, fighter);
            _jab = fighter.Moves[0];
        }

        [Test]
        public void PlayedAgain_AHitIsNotShownAgain()
        {
            _events.Record(10, new[] { Hit(5) });
            Assert.That(_events.TakeNew(5).Count, Is.EqualTo(1));

            _events.GoBackTo(8);
            _events.Record(10, new[] { Hit(5) });
            Assert.That(_events.TakeNew(12), Is.Empty);
        }

        [Test]
        public void AHitThatMoved_AndHurtsMore_IsTheSameHit()
        {
            _events.Record(10, new[] { Hit(5) });
            _events.TakeNew(5);
            _events.GoBackTo(8);
            _events.Record(13, new[] { Hit(9) });
            Assert.That(_events.TakeNew(30), Is.Empty);
            Assert.That(_events.False, Is.Zero);
        }

        [Test]
        public void AHitThatWasBlockedAfterAll_ShowsTheBlock_AndCountsAsFalse()
        {
            _events.Record(10, new[] { Hit(5) });
            _events.TakeNew(5);
            _events.GoBackTo(8);
            _events.Record(10, new[] { new CombatEvent(CombatEventKind.HitBlocked, _fight.Fighter, _jab, 10, 1) });
            Assert.That(_events.TakeNew(11).Single().Kind, Is.EqualTo(CombatEventKind.HitBlocked));
            Assert.That(_events.False, Is.Zero, "It could still land a few ticks later.");

            _events.TakeNew(10 + RollbackSide.MostGuessedTicks + 1);
            Assert.That(_events.False, Is.EqualTo(1));
        }

        [Test]
        public void AHitFoundWhilePlayingAgain_IsShownNow()
        {
            _events.TakeNew(5);
            _events.GoBackTo(8);
            _events.Record(9, new[] { Hit(5) });
            Assert.That(_events.TakeNew(10).Count, Is.EqualTo(1));
        }

        [Test]
        public void TwoHitsOfTheSameKind_AreBothShown()
        {
            _events.Record(10, new[] { Hit(5) });
            _events.TakeNew(5);
            _events.GoBackTo(8);
            _events.Record(10, new[] { Hit(5) });
            _events.Record(12, new[] { Hit(5) });
            Assert.That(_events.TakeNew(5).Count, Is.EqualTo(1), "The one on tick 12.");
        }

        [Test]
        public void TheSameHitOfTheOtherSide_IsAnotherHit()
        {
            _events.Record(10, new[] { Hit(5) });
            _events.TakeNew(5);
            _events.GoBackTo(8);
            _events.Record(10, new[] { new CombatEvent(CombatEventKind.HitLanded, _fight.Opponent, _jab, 10, 5) });
            Assert.That(_events.TakeNew(11).Count, Is.EqualTo(1));
        }

        private CombatEvent Hit(int damage) => new CombatEvent(CombatEventKind.HitLanded, _fight.Fighter, _jab, 10, damage);
    }
}
