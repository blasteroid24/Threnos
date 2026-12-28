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

        [Test]
        public void ItSaysWhoseLineIsDown()
        {
            Assert.That(EnglishTexts.Load()[ConnectionSign.KeyFor(hasInternet: false)], Is.EqualTo("YOU HAVE NO CONNECTION"));
            Assert.That(EnglishTexts.Load()[ConnectionSign.KeyFor(hasInternet: true)], Is.EqualTo("WAITING FOR YOUR FRIEND"));
        }

        [TestCase(false, true, true, "ONLY ON THIS PHONE. SIGN IN TO KEEP IT")]
        [TestCase(false, false, true, "ONLY ON THIS PHONE")]
        [TestCase(true, true, true, "SAVED WITH YOUR GOOGLE ACCOUNT")]
        [TestCase(true, true, false, "SAVED ON THIS PHONE")]
        public void ItSaysWhereTheMatchesAreKept(bool isWithGoogle, bool canSignIn, bool isSaved, string words) =>
            Assert.That(EnglishTexts.Load()[AccountView.WhereItIsKept(isWithGoogle, canSignIn, isSaved)], Is.EqualTo(words));
    }
}
