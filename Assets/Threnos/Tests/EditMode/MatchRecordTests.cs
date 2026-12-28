using System.Text.RegularExpressions;
using NUnit.Framework;
using Threnos.Game;
using UnityEngine;
using UnityEngine.TestTools;

namespace Threnos.Tests
{
    /// <summary>Checks how won and lost matches are counted and written down.</summary>
    public sealed class MatchRecordTests
    {
        [Test]
        public void EveryMatch_CountsForItsFighter_AndForEchoOrFriends()
        {
            var record = new MatchRecord();
            Assert.That(record.IsEmpty, Is.True);
            record.Count("a", againstFriend: false, isWon: true);
            record.Count("a", againstFriend: false, isWon: true);
            record.Count("a", againstFriend: true, isWon: false);
            record.Count("b", againstFriend: false, isWon: false);
            record.Count("b", againstFriend: true, isWon: true);

            var again = MatchRecord.From(record.ToText());
            Assert.That(Numbers(again.Of("a")), Is.EqualTo((2, 0, 0, 1)));
            Assert.That(Numbers(again.Of("b")), Is.EqualTo((0, 1, 1, 0)));
            Assert.That(Numbers(again.Sum()), Is.EqualTo((2, 1, 1, 1)));
            Assert.That(again.ToText(), Is.EqualTo(record.ToText()));
        }

        [Test]
        public void TwoPhones_AreAddedUp_AndNeitherIsChanged()
        {
            var (one, other, total) = (new MatchRecord(), new MatchRecord(), new MatchRecord());
            one.Count("a", againstFriend: false, isWon: true);
            other.Count("a", againstFriend: false, isWon: true);
            total.Add(one);
            total.Add(other);
            Assert.That(total.Of("a").echoWins, Is.EqualTo(2));
            Assert.That(one.Of("a").echoWins, Is.EqualTo(1));
        }

        [Test]
        public void ADamagedText_BeginsWithNothing()
        {
            LogAssert.Expect(LogType.Warning, new Regex("damaged"));
            Assert.That(MatchRecord.From("{\"fighters\":[").IsEmpty, Is.True);
            Assert.That(MatchRecord.From("").IsEmpty, Is.True);
            Assert.That(MatchRecord.From("{}").IsEmpty, Is.True);
        }

        private static (int, int, int, int) Numbers(FighterRecord record) =>
            (record.echoWins, record.echoLosses, record.friendWins, record.friendLosses);
    }
}
