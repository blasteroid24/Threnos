using NUnit.Framework;
using Threnos.Online;

namespace Threnos.Tests
{
    /// <summary>What runs is a number here, 1 or 2, instead of a move.</summary>
    public sealed class ShownFramesTests
    {
        private ShownFrames _frames;

        [SetUp]
        public void Make() => _frames = new ShownFrames();

        [Test]
        public void PlayedStraight_EveryFrameIsNewOnce()
        {
            for (var tick = 0; tick < 100; tick++)
            {
                Record(tick, 1, tick + 1);
                Assert.That(_frames.Show(tick), Is.Zero);
            }
        }

        [Test]
        public void InAFreeze_TheFrameIsNotNewAgain()
        {
            Record(0, 1, 1);
            _frames.Show(0);
            Record(1, 1, 1);
            Assert.That(_frames.Show(1), Is.EqualTo(-1));
        }

        [Test]
        public void AStartKnownLate_BringsTheFramesBeforeItToo()
        {
            Play(0, 5, kind: 1);
            // In truth another one began on tick 3.
            for (var tick = 3; tick < 6; tick++) Record(tick, 2, tick - 2);
            Assert.That(_frames.Show(5), Is.EqualTo(2), "Frames 1, 2 and 3 are new.");
        }

        [Test]
        public void SetBackByACorrection_NothingIsNewUntilItIsPastWhatWasShown()
        {
            Play(0, 5, kind: 1);
            // A freeze on ticks 3 and 4 was not known.
            Record(3, 1, 3);
            Record(4, 1, 3);
            Record(5, 1, 4);
            Assert.That(_frames.Show(5), Is.LessThan(0));
            Record(6, 1, 5);
            Assert.That(_frames.Show(6), Is.LessThan(0));
            Record(7, 1, 6);
            Assert.That(_frames.Show(7), Is.Zero);
        }

        /// <summary>It was shown twice before this test was there.</summary>
        [Test]
        public void EndedOnlyByAWrongGuess_ItGoesOnWhereItWas()
        {
            Play(0, 5, kind: 1);
            Record(5, 2, 0);
            Assert.That(_frames.Show(5), Is.Zero);
            Record(5, 1, 6);
            Record(6, 1, 7);
            Assert.That(_frames.Show(6), Is.EqualTo(1), "Only frames 6 and 7 are new.");
        }

        [Test]
        public void MovedByACorrection_ItIsStillTheSame()
        {
            Record(0, 1, 20);
            Record(1, 2, 0);
            Record(2, 2, 1);
            _frames.Show(2);
            // It began one tick later.
            Record(1, 1, 21);
            Record(2, 2, 0);
            Record(3, 2, 1);
            Assert.That(_frames.Show(3), Is.EqualTo(-1));
        }

        [Test]
        public void TheNextOneOfItsKind_IsNew()
        {
            Record(0, 1, 0);
            _frames.Show(0);
            Record(1, 1, 1);
            _frames.Show(1);
            Record(2, 1, 0);
            Assert.That(_frames.Show(2), Is.Zero, "Hit again after two ticks.");
        }

        private void Play(int from, int until, int kind)
        {
            for (var tick = from; tick < until; tick++)
            {
                Record(tick, kind, tick - from + 1);
                _frames.Show(tick);
            }
        }

        private void Record(int tick, int kind, int frame) => _frames.Record(tick, kind, null, frame);
    }
}
