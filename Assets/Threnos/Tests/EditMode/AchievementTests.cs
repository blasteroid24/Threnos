using System;
using System.Linq;
using NUnit.Framework;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    public sealed class AchievementTests
    {
        [Test]
        public void TheFileOfTheGame_CanBeRead()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/achievements.json");
            var all = Achievement.ListFrom(file.text);
            Assert.That(all.Select(one => (one.Key, one.Steps)), Is.EqualTo(new[] { ("first-win", 1), ("ten-wins", 10), ("friend-win", 1) }));
        }

        [Test]
        public void Wins_CountAgainstEverybody_AndStopAtTheGoal()
        {
            var ten = One("\"counts\": \"Wins\", \"steps\": 10");
            Assert.That(ten.DoneIn(new FighterRecord()), Is.Zero);
            Assert.That(ten.DoneIn(new FighterRecord { echoWins = 4, friendWins = 3, echoLosses = 50, friendLosses = 50 }), Is.EqualTo(7));
            Assert.That(ten.DoneIn(new FighterRecord { echoWins = 9, friendWins = 9 }), Is.EqualTo(10));
        }

        [Test]
        public void FriendWins_CountOnlyAgainstFriends()
        {
            var friend = One("\"counts\": \"FriendWins\", \"steps\": 1");
            Assert.That(friend.DoneIn(new FighterRecord { echoWins = 5 }), Is.Zero);
            Assert.That(friend.DoneIn(new FighterRecord { friendWins = 1 }), Is.EqualTo(1));
        }

        [TestCase("{ }", TestName = "NoList")]
        [TestCase("{ \"achievements\": [{ \"key\": \"\", \"counts\": \"Wins\", \"steps\": 1 }] }", TestName = "NoKey")]
        [TestCase("{ \"achievements\": [{ \"key\": \"a\", \"counts\": \"Wins\", \"steps\": 0 }] }", TestName = "NoSteps")]
        [TestCase("{ \"achievements\": [{ \"key\": \"a\", \"counts\": \"Jokes\", \"steps\": 1 }] }", TestName = "CountsNothing")]
        [TestCase("{ \"achievements\": [{ \"key\": \"a\", \"counts\": \"Wins\", \"steps\": 1 }, { \"key\": \"a\", \"counts\": \"Wins\", \"steps\": 2 }] }",
            TestName = "SameKey")]
        [TestCase("{ \"achievements\": [{ \"key\": \"a\", \"playGames\": \"X\", \"counts\": \"Wins\", \"steps\": 1 }, " +
            "{ \"key\": \"b\", \"playGames\": \"X\", \"counts\": \"Wins\", \"steps\": 2 }] }", TestName = "SamePlayGamesNumber")]
        public void AMistakeInTheFile_IsSaidAtOnce(string json) =>
            Assert.That(() => Achievement.ListFrom(json), Throws.InstanceOf<ArgumentException>());

        private static Achievement One(string rest) => Achievement.ListFrom($"{{ \"achievements\": [{{ \"key\": \"one\", {rest} }}] }}")[0];
    }
}
