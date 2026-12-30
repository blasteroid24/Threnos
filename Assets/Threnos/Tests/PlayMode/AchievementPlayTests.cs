using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using Threnos.Game;
using Threnos.Services;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Threnos.Tests
{
    /// <summary>Checks what the device is told about achievements, with a made-up Play Games and without the screens.</summary>
    public sealed class AchievementPlayTests
    {
        private const string Fighter = "marrow-quill";

        private KeptSettings _kept;
        private MadeUpAchievements _device;
        private SavedProgress _progress;
        private AchievementPlay _play;
        private string _markPath;

        [SetUp]
        public void Install()
        {
            _kept = new KeptSettings(knowsControls: true);
            _markPath = Path.Combine(Application.temporaryCachePath, "mark-of-a-phone-with-achievements.txt");
            File.Delete(_markPath);
            _progress = new SavedProgress(new PhoneMark(_markPath));
            _device = new MadeUpAchievements();
            _play = With(MadeUpAchievements.File);
        }

        [TearDown]
        public void PutBack()
        {
            _kept.PutBack();
            File.Delete(_markPath);
        }

        [Test]
        public void WhoeverHasWonNothing_HasReachedNothing()
        {
            _progress.CountMatch(Fighter, againstFriend: false, isWon: false);
            _play.Report();
            Assert.That(_device.Calls, Is.Zero);
        }

        [Test]
        public void TheFirstWin_ReachesOne_AndBeginsTheOther()
        {
            _progress.CountMatch(Fighter, againstFriend: false, isWon: true);
            _play.Report();
            Assert.That((_device.Unlocked, _device.Raised), Is.EqualTo(("FIRST", "TEN:1")));
        }

        [Test]
        public void MatchesFromOtherPhonesAndEarlierTimes_CountToo()
        {
            var others = new MatchRecord();
            for (var i = 0; i < 12; i++) others.Count(Fighter, againstFriend: true, isWon: true);
            _progress.Take("somebody", null, others);
            _play.Report();
            Assert.That((_device.Unlocked, _device.Raised), Is.EqualTo(("FIRST FRIEND", "TEN:10")));
        }

        [Test]
        public void WithoutPlayGames_OrBeforeTheyWereMadeThere_NothingIsToldOrOffered()
        {
            _progress.CountMatch(Fighter, againstFriend: true, isWon: true);
            _device.AreOffered = false;
            _play.Report();
            _play.Show();
            Assert.That(_play.AreOffered, Is.False);

            _device.AreOffered = true;
            _play = With(MadeUpAchievements.File.Replace("FIRST", "").Replace("TEN", "").Replace("FRIEND", ""));
            _play.Report();
            _play.Show();
            Assert.That((_play.AreOffered, _device.Calls, _device.Shows), Is.EqualTo((false, 0, 0)));
        }

        [Test]
        public void ThePage_OpensOnce_AndSaysNothing()
        {
            var opening = new TaskCompletionSource<bool>();
            _device.Page = opening.Task;
            _play.Show();
            _play.Show();
            Assert.That((_device.Shows, _play.Advance()), Is.EqualTo((1, false)));
            opening.SetResult(true);
            Assert.That((_play.Advance(), _play.Message), Is.EqualTo((false, string.Empty)));
            _play.Show();
            Assert.That(_device.Shows, Is.EqualTo(2));
        }

        [Test]
        public void WhoeverDoesNotSignIn_IsToldWhy()
        {
            _device.Page = Task.FromResult(false);
            _play.Show();
            Assert.That((_play.Advance(), _play.Message), Is.EqualTo((true, "SIGN IN TO GOOGLE PLAY GAMES FIRST")));
        }

        [Test]
        public void WhenThePageDoesNotOpen_ThePlayerIsTold()
        {
            _device.Page = Task.FromException<bool>(new AccountException(AccountProblem.Unknown, null));
            _play.Show();
            Assert.That((_play.Advance(), _play.Message), Is.EqualTo((true, "THAT DID NOT WORK, TRY AGAIN")));
        }

        [Test]
        public void AFaultInTheCode_IsLoggedToo()
        {
            _device.Page = Task.FromException<bool>(new InvalidOperationException("made up"));
            _play.Show();
            LogAssert.Expect(LogType.Exception, new Regex("made up"));
            Assert.That(_play.Advance(), Is.True);
        }

        private AchievementPlay With(string file) => new AchievementPlay(_device, Achievement.ListFrom(file), _progress,
            Texts.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Texts/en.json").text));
    }
}
