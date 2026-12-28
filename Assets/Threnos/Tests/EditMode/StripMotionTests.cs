using NUnit.Framework;
using Threnos.Game;

namespace Threnos.Tests
{
    /// <summary>How a strip of pictures runs under a finger and where it stops.</summary>
    public sealed class StripMotionTests
    {
        private const float Frame = 1f / 60f;

        [Test]
        public void ItAlwaysStopsOnAPicture([Values(0.3f, 0.6f, -1.4f, 3.7f)] float pushed)
        {
            var motion = new StripMotion(15, isRing: true);
            motion.Grab();
            motion.Drag(pushed);
            motion.LetGo();
            Rest(motion);
            Assert.That(motion.Position, Is.EqualTo(motion.Goal));
            Assert.That(motion.Position % 1f, Is.Zero);
        }

        [Test]
        public void ASlowPush_StopsOnTheNearestPicture()
        {
            var motion = new StripMotion(15, isRing: true);
            Push(motion, pictures: 2.2f, frames: 40, restFrames: 20);
            Assert.That(motion.Goal, Is.EqualTo(2));
        }

        [Test]
        public void AFastPush_RollsOn_ButNeverRoundTheWholeStrip()
        {
            var motion = new StripMotion(15, isRing: true);
            Push(motion, pictures: 2f, frames: 8, restFrames: 0);
            Assert.That(motion.Goal, Is.InRange(4, 6));
            motion.Jump(0);
            Push(motion, pictures: 2f, frames: 1, restFrames: 0);
            Assert.That(motion.Goal, Is.EqualTo(7));
        }

        [Test]
        public void ARing_GoesTheShortWay_AndHasNoEnd()
        {
            var motion = new StripMotion(15, isRing: true);
            motion.RollTo(14);
            motion.Advance(Frame);
            Assert.That(motion.Position, Is.LessThan(0f), "Back over the start, not past everybody.");
            Rest(motion);
            Assert.That((motion.Goal, motion.Position), Is.EqualTo((14, 14f)));
            motion.Step(1);
            Rest(motion);
            Assert.That(motion.Goal, Is.Zero);
            motion.Step(-1);
            motion.Step(-1);
            Assert.That(motion.Goal, Is.EqualTo(13), "Two quick presses are two pictures.");
        }

        [Test]
        public void TheOthers_StandOnTheNearerSideOfTheMiddle()
        {
            var motion = new StripMotion(6, isRing: true);
            Assert.That(new[] { 0, 1, 2, 3, 4, 5 }, Has.Exactly(1).Matches<int>(index => motion.FromMiddle(index) == 0f));
            Assert.That((motion.FromMiddle(2), motion.FromMiddle(3), motion.FromMiddle(5)), Is.EqualTo((2f, -3f, -1f)));
        }

        [Test]
        public void ARow_StopsAtItsEnds()
        {
            var motion = new StripMotion(15, isRing: false) { End = 8.3f };
            Push(motion, pictures: 30f, frames: 10, restFrames: 0);
            Rest(motion);
            Assert.That(motion.Position, Is.EqualTo(8.3f), "The last one is whole.");
            Push(motion, pictures: -30f, frames: 10, restFrames: 0);
            Rest(motion);
            Assert.That(motion.Position, Is.Zero);
        }

        [Test]
        public void ARow_PushedGentlyToItsEnd_StaysThere()
        {
            var motion = new StripMotion(15, isRing: false) { End = 8.3f };
            Push(motion, pictures: 9f, frames: 90, restFrames: 30);
            Rest(motion);
            Assert.That(motion.Position, Is.EqualTo(8.3f));
        }

        [Test]
        public void ARow_InWhichEverythingFits_DoesNotMove()
        {
            var motion = new StripMotion(6, isRing: false) { End = -0.7f };
            Push(motion, pictures: 3f, frames: 10, restFrames: 0);
            Assert.That(motion.Position, Is.Zero);
            Assert.That(motion.IsStill, Is.True);
        }

        [Test]
        public void ALongFrame_BringsItThere_NotBeyond()
        {
            var motion = new StripMotion(15, isRing: true);
            motion.RollTo(3);
            motion.Advance(2f);
            Assert.That((motion.Position, motion.IsStill), Is.EqualTo((3f, true)));
        }

        private static void Push(StripMotion motion, float pictures, int frames, int restFrames)
        {
            motion.Grab();
            for (var i = 0; i < frames; i++)
            {
                motion.Drag(pictures / frames);
                motion.Advance(Frame);
            }

            for (var i = 0; i < restFrames; i++) motion.Advance(Frame);
            motion.LetGo();
        }

        private static void Rest(StripMotion motion)
        {
            for (var i = 0; i < 300 && !motion.IsStill; i++) motion.Advance(Frame);
            Assert.That(motion.IsStill, Is.True);
        }
    }
}
