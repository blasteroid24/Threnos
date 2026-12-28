using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Threnos.Game;
using Threnos.Online;
using UnityEngine;
using UnityEngine.TestTools;

namespace Threnos.Tests
{
    /// <summary>Checks what goes online and what comes back, with a made-up account and without the screens.</summary>
    public sealed class AccountPlayTests
    {
        private const string Fighter = "marrow-quill";
        private const string SomeoneElse = "somebody-else";

        private KeptSettings _kept;
        private MadeUpAccount _online;
        private SavedSettings _settings;
        private AccountPlay _play;

        [SetUp]
        public void Install()
        {
            _kept = new KeptSettings(knowsControls: true);
            _online = new MadeUpAccount();
            Open();
        }

        [TearDown]
        public void PutBack() => _kept.PutBack();

        [Test]
        public void ANewPlayer_HasAName_AndItGoesOnlineOnce()
        {
            var name = _play.Progress.Name;
            Assert.That(PlayerNames.Has(name), Is.True);
            Assert.That(_play.IsSaved, Is.False);
            Save();
            Assert.That(_online.Texts[AccountPlay.NameText], Is.EqualTo(name.ToString()));
            Assert.That(_online.Texts, Contains.Key(AccountPlay.SettingsText));
            Assert.That(_online.Texts, Has.Count.EqualTo(2), "There is no match yet.");
            Assert.That((_play.IsSaved, _play.Number), Is.EqualTo((true, MadeUpAccount.FirstNumber)));

            Save();
            Assert.That((_online.Loads, _online.Saves), Is.EqualTo((1, 1)), "Nothing has changed.");
        }

        [Test]
        public void AMatch_AChoice_AndANewName_AreThereAfterClosingTheApp_AndGoOnline()
        {
            Save();
            _play.Progress.CountMatch(Fighter, againstFriend: false, isWon: true);
            _play.Progress.Rename();
            _settings.Sound = 1;
            var name = _play.Progress.Name;
            Open();
            Assert.That((_play.Progress.Name, _settings.Sound), Is.EqualTo((name, 1)));
            Assert.That(_play.Progress.Total().Of(Fighter).echoWins, Is.EqualTo(1));

            Save();
            Assert.That(_play.IsSaved, Is.True);
            Assert.That(_online.Texts[AccountPlay.NameText], Is.EqualTo(name.ToString()));
            Assert.That(_online.Texts[AccountPlay.RecordPrefix + _play.Progress.Device], Is.EqualTo(_play.Progress.OwnText));
        }

        [Test]
        public void WithoutTheInternet_NothingIsLost_AndTheNextTryWorks()
        {
            _online.IsAway = true;
            _play.Progress.CountMatch(Fighter, againstFriend: true, isWon: true);
            Save();
            Assert.That((_play.IsSaved, _online.Texts.Count), Is.EqualTo((false, 0)));
            _online.IsAway = false;
            Save();
            Assert.That(_play.IsSaved, Is.True);
            Assert.That(_play.Progress.Total().Of(Fighter).friendWins, Is.EqualTo(1));
        }

        /// <summary>Two phones with the same account, each with matches of its own.</summary>
        [Test]
        public void OnASecondPhone_TheMatchesOfBothCount_AndNoneTwice()
        {
            _play.Progress.CountMatch(Fighter, againstFriend: false, isWon: true);
            _play.Progress.CountMatch(Fighter, againstFriend: false, isWon: false);
            _settings.Sound = 2;
            Save();
            var name = _play.Progress.Name;

            OpenOnANewPhone();
            _play.Progress.CountMatch(Fighter, againstFriend: false, isWon: true);
            _settings.Sound = 3;
            Save();
            var total = _play.Progress.Total().Of(Fighter);
            Assert.That((total.echoWins, total.echoLosses), Is.EqualTo((2, 1)));
            Assert.That((_play.Progress.Name, _settings.Sound), Is.EqualTo((name, 2)), "What the player had counts more than what is new here.");

            for (var i = 0; i < 3; i++)
            {
                Open();
                Save();
            }

            Assert.That(_play.Progress.Total().Of(Fighter).echoWins, Is.EqualTo(2));
            Assert.That(_play.IsSaved, Is.True);
        }

        [Test]
        public void WhatIsChangedWhileItIsSaved_IsStillNew()
        {
            _online.IsSlow = true;
            _play.Save();
            _online.Answer();
            _play.Advance(true);
            _play.Progress.CountMatch(Fighter, againstFriend: false, isWon: true);
            _settings.Shake = 0;
            _online.Answer();
            _play.Advance(true);
            Assert.That(_play.IsSaved, Is.False);
            _online.IsSlow = false;
            Save();
            Assert.That(_play.IsSaved, Is.True);
            Assert.That(_online.Texts[AccountPlay.SettingsText], Is.EqualTo(_settings.ToText()));
        }

        [Test]
        public void DuringAFight_NothingFromAnotherPhoneIsUsed()
        {
            Save();
            _online.Texts[AccountPlay.SettingsText] = new SavedSettings { Sound = 0 }.ToText();
            PlayerPrefs.DeleteKey(SavedSettings.SoundKey);
            PlayerPrefs.DeleteKey(SavedSettings.AreNewKey);
            Open();
            _play.Save();
            Assert.That(_play.Advance(mayChange: false), Is.False);
            Assert.That(_settings.Sound, Is.EqualTo(4));
            Assert.That(_play.Advance(mayChange: true), Is.True);
            Assert.That(_settings.Sound, Is.Zero);
        }

        /// <summary>Unity has forgotten the guest, or their account was deleted from another phone.</summary>
        [Test]
        public void WhenTheGuestIsAnotherOne_ThePhoneKeepsItsMatches_AndSavesThemThere()
        {
            _play.Progress.CountMatch(Fighter, againstFriend: false, isWon: true);
            Save();
            var name = _play.Progress.Name;
            _online = new MadeUpAccount { Number = SomeoneElse };
            Open();
            Save();
            Assert.That((_play.Progress.Name, _play.IsSaved), Is.EqualTo((name, true)));
            Assert.That(_online.Texts, Has.Count.EqualTo(3));
        }

        [Test]
        public void NonsenseOnline_ChangesNothing()
        {
            LogAssert.Expect(LogType.Warning, new Regex("damaged"));
            LogAssert.Expect(LogType.Warning, new Regex("damaged"));
            _online.Number = MadeUpAccount.FirstNumber;
            _online.Texts[AccountPlay.NameText] = "Somebody typed this";
            _online.Texts[AccountPlay.SettingsText] = "{";
            _online.Texts[AccountPlay.RecordPrefix + "x"] = "[[";
            var name = _play.Progress.Name;
            Save();
            Assert.That((_play.Progress.Name, _settings.Sound), Is.EqualTo((name, 4)));
            Assert.That(_online.Texts[AccountPlay.NameText], Is.EqualTo(name.ToString()));
        }

        [Test]
        public void Deleting_TakesEverythingAway_HereAndOnline()
        {
            _play.Progress.CountMatch(Fighter, againstFriend: false, isWon: true);
            _settings.Sound = 1;
            Save();
            var (device, sound) = (_play.Progress.Device, _settings.Sound);
            Delete();
            Assert.That((_play.IsGone, _play.Number, _online.Texts.Count), Is.EqualTo((true, (string)null, 0)));
            Assert.That(_play.Progress.Total().IsEmpty, Is.True);
            Assert.That(_play.Progress.Device, Is.Not.EqualTo(device));
            Assert.That(_settings.Sound, Is.EqualTo(sound), "The game does not become loud.");

            Save();
            Assert.That(_online.Number, Is.Null, "The menu does not make another account at once.");
            Open();
            Save();
            Assert.That(_play.Progress.Total().IsEmpty, Is.True);
            Assert.That(_play.IsSaved, Is.True);
        }

        [Test]
        public void DeletingWithoutTheInternet_SaysSo_AndKeepsEverything()
        {
            _play.Progress.CountMatch(Fighter, againstFriend: false, isWon: true);
            Save();
            _online.IsAway = true;
            Delete();
            Assert.That((_play.IsGone, _play.Message), Is.EqualTo((false, "NO CONNECTION TO THE INTERNET")));
            Assert.That(_play.Progress.Total().Of(Fighter).echoWins, Is.EqualTo(1));
            _online.IsAway = false;
            Delete();
            Assert.That((_play.IsGone, _play.Message), Is.EqualTo((true, "YOUR ACCOUNT IS DELETED")));
        }

        /// <summary>Otherwise it could save something again after it was deleted.</summary>
        [Test]
        public void Deleting_WaitsUntilTheSavingIsDone()
        {
            _online.IsSlow = true;
            _play.Save();
            _play.Begin(AccountErrand.Delete);
            for (var i = 0; i < 6; i++)
            {
                _online.Answer();
                _play.Advance(false);
            }

            Assert.That((_play.IsGone, _online.Texts.Count, _online.Saves), Is.EqualTo((true, 0, 0)));
        }

        [Test]
        public void AGuest_WhoSignsInWithGoogle_StaysTheSamePlayer()
        {
            _play.Progress.CountMatch(Fighter, againstFriend: false, isWon: true);
            Save();
            var name = _play.Progress.Name;
            Run(AccountErrand.UseGoogle);
            Assert.That((_play.Number, _play.IsWithGoogle, _play.IsSaved), Is.EqualTo((MadeUpAccount.FirstNumber, true, true)));
            Assert.That((_play.Progress.Name, _play.Message), Is.EqualTo((name, "SIGNED IN WITH GOOGLE")));
            Assert.That(_online.Texts, Has.Count.EqualTo(3));
        }

        /// <summary>What step 4 of the plan asks for: a new phone, the same progress.</summary>
        [Test]
        public void OnANewPhone_GoogleBringsEverythingBack_AndAddsWhatTheGuestHasFought()
        {
            _play.Progress.CountMatch(Fighter, againstFriend: true, isWon: true);
            _settings.Sound = 1;
            Save();
            Run(AccountErrand.UseGoogle);
            var name = _play.Progress.Name;

            _online.ForgetThePhone();
            OpenOnANewPhone();
            _play.Progress.CountMatch(Fighter, againstFriend: true, isWon: true);
            Save();
            Assert.That(_play.Number, Is.Not.EqualTo(MadeUpAccount.FirstNumber));
            Run(AccountErrand.UseGoogle);
            Assert.That((_play.Number, _play.Progress.Name, _settings.Sound), Is.EqualTo((MadeUpAccount.FirstNumber, name, 1)));
            Assert.That(_play.Progress.Total().Of(Fighter).friendWins, Is.EqualTo(2));
            Assert.That(_play.IsSaved, Is.True);
        }

        [Test]
        public void WhoeverClosesGooglesList_StaysAGuest_AndIsNotTold()
        {
            Save();
            _online.IsGoogleClosed = true;
            Run(AccountErrand.UseGoogle);
            Assert.That((_play.IsWithGoogle, _play.IsBusy, _play.Message), Is.EqualTo((false, false, string.Empty)));
            Assert.That(_play.IsSaved, Is.True);
        }

        [Test]
        public void SigningOut_SavesFirst_AndTheNextPlayerBeginsWithNothing()
        {
            Save();
            Run(AccountErrand.UseGoogle);
            _play.Progress.CountMatch(Fighter, againstFriend: false, isWon: true);
            _online.IsAway = true;
            Run(AccountErrand.SignOut);
            Assert.That((_play.IsWithGoogle, _play.Message), Is.EqualTo((true, "NO CONNECTION TO THE INTERNET")));
            Assert.That(_play.Progress.HasOwn, Is.True, "It would be lost.");

            _online.IsAway = false;
            Run(AccountErrand.SignOut);
            Assert.That((_play.Number, _play.Message, _play.IsGone), Is.EqualTo(((string)null, "SIGNED OUT", true)));
            Assert.That(_play.Progress.Total().IsEmpty, Is.True);
            Run(AccountErrand.UseGoogle);
            Assert.That(_play.Progress.Total().Of(Fighter).echoWins, Is.EqualTo(1));
        }

        [Test]
        public void WithNothingToDo_AFrameAllocatesNoMemory()
        {
            Save();
            _play.Advance(false);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 100; i++) _play.Advance(false);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        private void Save()
        {
            _play.Save();
            for (var i = 0; i < 4; i++) _play.Advance(true);
        }

        private void Delete() => Run(AccountErrand.Delete);

        private void Run(AccountErrand errand)
        {
            Assert.That(_play.Begin(errand), Is.True);
            for (var i = 0; i < 6; i++) _play.Advance(true);
        }

        /// <summary>As after closing the app.</summary>
        private void Open()
        {
            _settings = new SavedSettings();
            _play = new AccountPlay(_online, _settings);
        }

        private void OpenOnANewPhone()
        {
            _kept.StartOver();
            Open();
        }
    }
}
