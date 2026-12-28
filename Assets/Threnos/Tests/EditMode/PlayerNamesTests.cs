using System;
using System.Collections.Generic;
using NUnit.Framework;
using Threnos.Online;

namespace Threnos.Tests
{
    /// <summary>Checks the names that the game makes up for its players.</summary>
    public sealed class PlayerNamesTests
    {
        private const int Numbers = 1000;

        [Test]
        public void EveryPlace_HasItsOwnName()
        {
            var names = new HashSet<string>();
            for (var place = 0; place < PlayerNames.Count; place += Numbers)
                Assert.That(names.Add(PlayerNames.WordsFor(place)), Is.True, PlayerNames.WordsFor(place));
            Assert.That(PlayerNames.WordsFor(7), Is.EqualTo("SILENT BELL 007"));
            Assert.That(PlayerNames.WordsFor(PlayerNames.Count - 1), Is.EqualTo("SILVER SONG 999"));
        }

        /// <summary>A name is saved as its place. If this fails, players would be called something else after an update.</summary>
        [Test]
        public void TheLists_KeepTheirLength() => Assert.That(PlayerNames.Count, Is.EqualTo(32 * 32 * Numbers));

        [Test]
        public void APlaceThatDoesNotExist_IsNoName()
        {
            Assert.That((PlayerNames.Has(-1), PlayerNames.Has(0), PlayerNames.Has(PlayerNames.Count)), Is.EqualTo((false, true, false)));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlayerNames.WordsFor(PlayerNames.Count));
        }
    }
}
