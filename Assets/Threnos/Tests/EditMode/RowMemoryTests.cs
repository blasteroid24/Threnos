using NUnit.Framework;
using Threnos.Combat;

namespace Threnos.Tests
{
    /// <summary>How the opponent notices that the player keeps doing the same.</summary>
    public sealed class RowMemoryTests
    {
        private FighterData _marrow;
        private RowMemory _rows;
        private int _attacks;

        [SetUp]
        public void SetUp()
        {
            _marrow = SixFighters.Load("marrow-quill");
            _rows = new RowMemory();
            _rows.Forget(_marrow);
            _attacks = 0;
        }

        [Test]
        public void TheSameRow_IsCounted_AndItKnowsWhereItEnds()
        {
            for (var i = 0; i < 3; i++) See("jab", "cross", "knee");
            Assert.That(_rows.Times, Is.EqualTo(3));
            Assert.That(_rows.GoesOnAfter(Move("jab")) && _rows.GoesOnAfter(Move("cross")), Is.True);
            Assert.That(_rows.GoesOnAfter(Move("knee")), Is.False);
            Assert.That(_rows.EndsWith(Move("knee")) && !_rows.EndsWith(Move("cross")), Is.True);
            Assert.That(_rows.Reach, Is.EqualTo(1150), "The one that reaches farthest counts, here the cross's.");
        }

        [Test]
        public void ARowCutShort_IsStillTheSame_ButOneStrikeAloneSaysNothing()
        {
            See("jab", "cross");
            See("jab", "cross", "knee");
            Assert.That((_rows.Times, _rows.EndsWith(Move("knee"))), Is.EqualTo((2, true)), "It turned out to be longer.");
            See("cross", "knee");
            Assert.That(_rows.Times, Is.EqualTo(3));
            See("jab");
            Assert.That(_rows.Times, Is.EqualTo(3));
        }

        [Test]
        public void AnotherRow_TakesOneOff_UntilTheOldOneIsForgotten()
        {
            See("jab", "cross", "knee");
            See("jab", "cross", "knee");
            See("jab", "cross", "elbow");
            Assert.That((_rows.Times, _rows.Has(Move("knee"))), Is.EqualTo((1, true)));
            See("leg-sweep");
            Assert.That((_rows.Times, _rows.Has(Move("knee")), _rows.Has(Move("leg-sweep"))), Is.EqualTo((1, false, true)));
        }

        /// <summary>Three other rows are enough to be unknown again.</summary>
        [Test]
        public void ManyTimes_CountNoMoreThanFour()
        {
            for (var i = 0; i < 9; i++) See("jab", "cross", "knee");
            Assert.That(_rows.Times, Is.EqualTo(4));
        }

        [Test]
        public void ANewRound_KeepsIt_AndANewMatchDoesNot()
        {
            See("jab", "cross", "knee");
            See("jab", "cross", "knee");
            _rows.StartRound();
            _attacks = 0;
            Assert.That(_rows.Times, Is.EqualTo(2));
            See("jab", "cross", "knee");
            Assert.That(_rows.Times, Is.EqualTo(3));

            _rows.Forget(_marrow);
            Assert.That((_rows.Times, _rows.Has(Move("jab")), _rows.Reach), Is.EqualTo((0, false, 0)));
        }

        /// <summary>Each strike is seen for a few ticks, and nothing after the last.</summary>
        private void See(params string[] row)
        {
            foreach (var id in row)
            {
                _attacks++;
                for (var tick = 0; tick < 5; tick++) _rows.See(Move(id), _attacks);
            }

            _rows.See(null, _attacks);
        }

        private MoveData Move(string id) => _marrow.FindMove(id);
    }
}
