using NUnit.Framework;
using Threnos.Game;

namespace Threnos.Tests
{
    public sealed class SharpnessTests
    {
        private const float Frame = 1f / 60f;
        private const float SlowFrame = 1f / 50f;

        [Test]
        public void WhenDrawingTakesTooLong_ThereAreFewerLines_StepByStep()
        {
            var sharpness = new Sharpness();
            Assert.That(sharpness.Lines, Is.EqualTo(1080));
            Assert.That(Look(sharpness, 0.020, SlowFrame, seconds: 1.9f), Is.Zero, "One slow moment is not enough.");
            Assert.That(Look(sharpness, 0.020, SlowFrame, seconds: 0.3f), Is.EqualTo(1));
            Assert.That(sharpness.Lines, Is.EqualTo(900));
            Assert.That(Look(sharpness, 0.020, SlowFrame, seconds: 20f), Is.EqualTo(1));
            Assert.That(sharpness.Lines, Is.EqualTo(720), "Fewer are clearly seen.");
        }

        [TestCase(0.012, SlowFrame, Description = "Something else is slow.")]
        [TestCase(0.016, Frame, Description = "It takes its time, and every picture still comes.")]
        [TestCase(0, SlowFrame, Description = "The phone does not say.")]
        public void WhenDrawingIsNotWhatIsSlow_NothingChanges(double drawing, float frame)
        {
            var sharpness = new Sharpness();
            Assert.That(Look(sharpness, drawing, frame, seconds: 20f), Is.Zero);
            Assert.That(sharpness.Lines, Is.EqualTo(1080));
        }

        private static int Look(Sharpness sharpness, double drawing, float frame, float seconds)
        {
            var changes = 0;
            for (var time = 0f; time < seconds; time += frame)
                if (sharpness.Look(frame, drawing)) changes++;
            return changes;
        }
    }
}
