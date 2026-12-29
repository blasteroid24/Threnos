using Threnos.Game;
using NUnit.Framework;

namespace Threnos.Tests
{
    public sealed class TickTimerTests
    {
        [TestCase(60, 1, 600)]
        [TestCase(120, 1, 600)]
        [TestCase(30, 1, 600)]
        [TestCase(60, 2, 300)]
        [TestCase(60, 4, 150)]
        public void TenSeconds_GiveTheRightNumberOfTicks(int framesPerSecond, int slowdown, int expected)
        {
            var timer = new TickTimer();
            var ticks = 0;
            for (var i = 0; i < framesPerSecond * 10; i++) ticks += timer.Advance(1.0 / framesPerSecond, slowdown);

            Assert.That(ticks, Is.EqualTo(expected).Within(1));
        }

        [Test]
        public void UnevenSixtyFps_RunsExactlyOneTickPerFrame()
        {
            var timer = new TickTimer();
            for (var i = 0; i < 100; i++)
                Assert.That(timer.Advance(1.0 / 60 + (i % 2 == 0 ? 0.0015 : -0.0015), 1), Is.EqualTo(1));
        }

        [Test]
        public void OnAScreenWithNinety_TheShareGoesOnEvenly()
        {
            var timer = new TickTimer();
            var before = 0.0;
            var ticks = 0;
            for (var i = 0; i < 90; i++)
            {
                ticks += timer.Advance(1.0 / 90, 1);
                Assert.That(ticks + timer.Share - before, Is.EqualTo(60.0 / 90).Within(1e-4));
                before = ticks + timer.Share;
            }
        }

        [Test]
        public void LongStall_DoesNotRaceToCatchUp()
        {
            var timer = new TickTimer();
            Assert.That(timer.Advance(3.0, 1), Is.EqualTo(5));
            Assert.That(timer.Advance(1.0 / 60, 1), Is.EqualTo(1));
        }
    }
}
