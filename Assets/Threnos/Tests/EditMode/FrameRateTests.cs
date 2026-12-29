using NUnit.Framework;
using Threnos.Game;

namespace Threnos.Tests
{
    public sealed class FrameRateTests
    {
        /// <summary>Asked for 60, a screen with 90 Hz would show 45 and one with 144 Hz only 48.</summary>
        [TestCase(60, 60)]
        [TestCase(59.94, 60)]
        [TestCase(90, 90)]
        [TestCase(120, 60)]
        [TestCase(144, 72)]
        [TestCase(165, 82)]
        [TestCase(30, 60)]
        [TestCase(0, 60)]
        public void TheRate_FitsTheScreen_AndIsNeverBelowTheFight(double screen, int pictures) =>
            Assert.That(FrameRate.For(screen), Is.EqualTo(pictures));

        [TestCase(60, true)]
        [TestCase(120, true)]
        [TestCase(90, false)]
        [TestCase(72, false)]
        public void OnlySomeRates_ShowEveryTickEquallyLong(int pictures, bool fits) => Assert.That(FrameRate.Fits(pictures), Is.EqualTo(fits));
    }
}
