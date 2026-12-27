using NUnit.Framework;
using Threnos.Game;

namespace Threnos.Tests
{
    public sealed class ConnectionSignTests
    {
        [TestCase(0, 4)]
        [TestCase(70, 4)]
        [TestCase(71, 3)]
        [TestCase(130, 3)]
        [TestCase(131, 2)]
        [TestCase(200, 2)]
        [TestCase(201, 1)]
        [TestCase(5000, 1)]
        public void SlowerConnections_HaveFewerBars_ButNeverNone(int milliseconds, int bars) =>
            Assert.That(ConnectionSign.BarsFor(milliseconds), Is.EqualTo(bars));
    }
}
