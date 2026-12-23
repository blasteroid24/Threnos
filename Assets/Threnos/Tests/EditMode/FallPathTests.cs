using NUnit.Framework;
using Threnos.Game;

namespace Threnos.Tests
{
    public sealed class FallPathTests
    {
        [Test]
        public void Knockout_EndsFlat_AndStaysFlat()
        {
            Assert.That(FallPath.LyingAt(0, 0), Is.Zero);
            Assert.That(FallPath.LyingAt(FallPath.LandTick, 0), Is.EqualTo(1f).Within(0.001f));
            Assert.That(FallPath.LyingAt(500, 0), Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void AFighterWhoGetsUp_StandsOnTheLastTick()
        {
            const int Stands = 62;
            Assert.That(FallPath.LyingAt(FallPath.LandTick, Stands), Is.GreaterThan(0.9f));
            Assert.That(FallPath.LyingAt(Stands, Stands), Is.EqualTo(0f).Within(0.001f));
            Assert.That(FallPath.RiseAt(Stands, Stands), Is.EqualTo(1f));
        }
    }
}
