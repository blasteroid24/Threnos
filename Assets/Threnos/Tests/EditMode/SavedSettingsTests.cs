using NUnit.Framework;
using Threnos.Game;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Checks that choices outlive the app. Leaves the settings of the person at this computer as they were.</summary>
    public sealed class SavedSettingsTests
    {
        private static readonly string[] Keys =
        {
            SavedSettings.SoundKey, SavedSettings.MusicKey, SavedSettings.ShakeKey, SavedSettings.FlashesKey, SavedSettings.VibrationKey,
            SavedSettings.FighterKey, SavedSettings.ArenaKey, SavedSettings.KnowsControlsKey,
            SavedSettings.AreNewKey,
        };

        private readonly int?[] _before = new int?[Keys.Length];

        [SetUp]
        public void StartWithNothingSaved()
        {
            for (var i = 0; i < Keys.Length; i++)
            {
                _before[i] = PlayerPrefs.HasKey(Keys[i]) ? PlayerPrefs.GetInt(Keys[i]) : null;
                PlayerPrefs.DeleteKey(Keys[i]);
            }
        }

        private static void StartOver()
        {
            foreach (var key in Keys) PlayerPrefs.DeleteKey(key);
        }

        [TearDown]
        public void PutBack()
        {
            for (var i = 0; i < Keys.Length; i++)
            {
                if (_before[i].HasValue) PlayerPrefs.SetInt(Keys[i], _before[i].Value);
                else PlayerPrefs.DeleteKey(Keys[i]);
            }

            PlayerPrefs.Save();
        }

        [Test]
        public void ANewPlayer_HasEverythingOn_AndHasNotSeenTheControls()
        {
            var settings = new SavedSettings();
            Assert.That((settings.Sound, settings.Shake, settings.Flashes, settings.Vibration), Is.EqualTo((4, 4, 4, 4)));
            Assert.That(settings.KnowsControls, Is.False);
            Assert.That(settings.Fighter, Is.Zero);
            Assert.That(settings.Arena, Is.Zero);
        }

        [Test]
        public void EveryChoice_IsThereTheNextTime()
        {
            var settings = new SavedSettings
            {
                Sound = 1, Shake = 2, Flashes = 0, Vibration = 3, KnowsControls = true, Fighter = 1, Arena = 2,
            };
            Assert.That(settings.Sound, Is.EqualTo(1));

            var next = new SavedSettings();
            Assert.That((next.Sound, next.Shake, next.Flashes, next.Vibration), Is.EqualTo((1, 2, 0, 3)));
            Assert.That(next.KnowsControls, Is.True);
            Assert.That(next.Fighter, Is.EqualTo(1));
            Assert.That(next.Arena, Is.EqualTo(2));
        }

        [Test]
        public void AnArenaBeforeTheFirst_BecomesTheFirst()
        {
            PlayerPrefs.SetInt(SavedSettings.ArenaKey, -3);
            Assert.That(new SavedSettings().Arena, Is.Zero);
        }

        [Test]
        public void OnlyAChange_IsNew_UntilItWasSaved()
        {
            var settings = new SavedSettings();
            settings.Sound = settings.Sound;
            Assert.That(settings.AreNew, Is.False);
            settings.Sound = 2;
            var sent = settings.ToText();
            settings.Shake = 1;
            settings.WereSaved(sent);
            Assert.That(settings.AreNew, Is.True, "The second change was not in there.");
            Assert.That(new SavedSettings().AreNew, Is.True, "Also after the app was closed.");
            settings.WereSaved(settings.ToText());
            Assert.That(new SavedSettings().AreNew, Is.False);
        }

        [Test]
        public void TheSettingsOfAnotherPhone_ReplaceTheOwn()
        {
            var text = new SavedSettings { Sound = 1, Shake = 0, Fighter = 4, Arena = 2 }.ToText();
            StartOver();
            var settings = new SavedSettings();
            settings.Take(text);
            Assert.That((settings.Sound, settings.Shake, settings.Flashes), Is.EqualTo((1, 0, 4)));
            Assert.That((new SavedSettings().Fighter, settings.Arena, settings.AreNew), Is.EqualTo((4, 2, false)));

            settings.Take("{\"sound\":3}");
            Assert.That((settings.Sound, settings.Flashes), Is.EqualTo((3, 4)), "What is not in there is on, as for a new player.");
        }

        /// <summary>Until version 0.1 there was one setting for both.</summary>
        [Test]
        public void WhoeverHadTheGameQuiet_HasTheMusicQuietToo()
        {
            PlayerPrefs.SetInt(SavedSettings.SoundKey, 1);
            var settings = new SavedSettings();
            Assert.That(settings.Music, Is.EqualTo(1));
            settings.Sound = 4;
            Assert.That((new SavedSettings().Sound, new SavedSettings().Music), Is.EqualTo((4, 1)));

            settings.Take("{\"sound\":2}");
            Assert.That((settings.Sound, settings.Music), Is.EqualTo((2, 2)), "Saved online by the older version.");

            settings.Music = 0;
            var text = settings.ToText();
            StartOver();
            settings = new SavedSettings();
            settings.Take(text);
            Assert.That((settings.Sound, settings.Music), Is.EqualTo((2, 0)));
        }

        [TestCase(-3, 0)]
        [TestCase(99, 4)]
        public void AStepOutsideTheRow_IsMovedToItsEnd(int saved, int used)
        {
            PlayerPrefs.SetInt(SavedSettings.SoundKey, saved);
            Assert.That(new SavedSettings { Shake = saved }.Sound, Is.EqualTo(used));
            Assert.That(new SavedSettings().Shake, Is.EqualTo(used));
        }

        [TestCase(0, 0f)]
        [TestCase(2, 0.5f)]
        [TestCase(4, 1f)]
        public void ShareOf_TurnsStepsIntoAPart(int steps, float share) =>
            Assert.That(SavedSettings.ShareOf(steps), Is.EqualTo(share));
    }
}
