using System;
using Threnos.Combat;
using NUnit.Framework;

namespace Threnos.Tests
{
    public sealed class MoveFramesTests
    {
        [TestCase(1, MovePhase.Startup)]
        [TestCase(9, MovePhase.Startup)]
        [TestCase(10, MovePhase.Active)]
        [TestCase(11, MovePhase.Active)]
        [TestCase(12, MovePhase.Recovery)]
        [TestCase(25, MovePhase.Recovery)]
        [TestCase(26, MovePhase.Finished)]
        public void PhaseAt_ChangesOnTheExactFrame(int frame, MovePhase expected)
        {
            var move = new MoveFrames(startup: 9, active: 2, recovery: 14);

            Assert.That(move.PhaseAt(frame), Is.EqualTo(expected));
        }

        [Test]
        public void FirstActiveFrame_ComesRightAfterStartup()
        {
            Assert.That(new MoveFrames(9, 2, 14).FirstActiveFrame, Is.EqualTo(10));
        }

        [Test]
        public void Constructor_RejectsAMoveThatCanNeverHit()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new MoveFrames(9, 0, 14));
        }

        [Test]
        public void PhaseAt_RejectsFrameZero()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new MoveFrames(9, 2, 14).PhaseAt(0));
        }
    }
}
