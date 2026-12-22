using NUnit.Framework;
using Threnos.Game;

namespace Threnos.Tests
{
    public sealed class FrameMeterTests
    {
        [Test]
        public void ReportsTheSpeed_AndTheOneSlowFrame()
        {
            var meter = new FrameMeter();
            Assert.That(meter.Add(0.05f), Is.False);
            while (!meter.Add(1f / 60f)) { }

            Assert.That(meter.FramesPerSecond, Is.EqualTo(58));
            Assert.That(meter.SlowestMilliseconds, Is.EqualTo(50));
        }

        [Test]
        public void ASlowFrame_IsForgottenAfterItsSecond()
        {
            var meter = new FrameMeter();
            meter.Add(1f);
            while (!meter.Add(1f / 60f)) { }

            Assert.That(meter.SlowestMilliseconds, Is.EqualTo(17));
        }
    }
}
