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
            SavedSettings.OldFighterKey, SavedSettings.OldArenaKey, SavedSettings.KnowsControlsKey,
            SavedSettings.AreNewKey,
        };

        private static readonly string[] TextKeys = { SavedSettings.FighterKey, SavedSettings.ArenaKey };

        private readonly int?[] _before = new int?[Keys.Length];
        private readonly string[] _textsBefore = new string[TextKeys.Length];

        [SetUp]
        public void StartWithNothingSaved()
        {
            for (var i = 0; i < Keys.Length; i++)
            {
                _before[i] = PlayerPrefs.HasKey(Keys[i]) ? PlayerPrefs.GetInt(Keys[i]) : null;
                PlayerPrefs.DeleteKey(Keys[i]);
            }

            for (var i = 0; i < TextKeys.Length; i++)
            {
                _textsBefore[i] = PlayerPrefs.HasKey(TextKeys[i]) ? PlayerPrefs.GetString(TextKeys[i]) : null;
                PlayerPrefs.DeleteKey(TextKeys[i]);
            }
        }

        private static void StartOver()
        {
            foreach (var key in Keys) PlayerPrefs.DeleteKey(key);
            foreach (var key in TextKeys) PlayerPrefs.DeleteKey(key);
        }

        [TearDown]
        public void PutBack()
        {
            for (var i = 0; i < Keys.Length; i++)
            {
                if (_before[i].HasValue) PlayerPrefs.SetInt(Keys[i], _before[i].Value);
                else PlayerPrefs.DeleteKey(Keys[i]);
            }

            for (var i = 0; i < TextKeys.Length; i++)
            {
                if (_textsBefore[i] != null) PlayerPrefs.SetString(TextKeys[i], _textsBefore[i]);
                else PlayerPrefs.DeleteKey(TextKeys[i]);
            }

            PlayerPrefs.Save();
        }

        [Test]
        public void ANewPlayer_HasEverythingOn_AndHasNotSeenTheControls()
        {
            var settings = new SavedSettings();
            Assert.That((settings.Sound, settings.Shake, settings.Flashes, settings.Vibration), Is.EqualTo((4, 4, 4, 4)));
            Assert.That(settings.KnowsControls, Is.False);
            Assert.That((settings.Fighter, settings.Arena), Is.EqualTo((string.Empty, string.Empty)));
        }

        [Test]
        public void EveryChoice_IsThereTheNextTime()
        {
            var settings = new SavedSettings
            {
                Sound = 1, Shake = 2, Flashes = 0, Vibration = 3, KnowsControls = true, Fighter = "vesper-lune", Arena = "NightMarket",
            };
            Assert.That(settings.Sound, Is.EqualTo(1));

            var next = new SavedSettings();
            Assert.That((next.Sound, next.Shake, next.Flashes, next.Vibration), Is.EqualTo((1, 2, 0, 3)));
            Assert.That(next.KnowsControls, Is.True);
            Assert.That((next.Fighter, next.Arena), Is.EqualTo(("vesper-lune", "NightMarket")));
        }

        /// <summary>Until version 0.1 a choice was kept as its place in the list of that time.</summary>
        [TestCase(0, "marrow-quill", 0, "BellFoundry")]
        [TestCase(3, "isolde-kray", 1, "Amphitheater")]
        [TestCase(4, "bako-thorne", 2, "NightMarket")]
        [TestCase(5, "oriel-dace", -3, "")]
        [TestCase(99, "", 99, "")]
        public void AChoiceKeptAsAPlace_IsReadAsAName(int fighter, string fighterName, int arena, string arenaName)
        {
            PlayerPrefs.SetInt(SavedSettings.OldFighterKey, fighter);
            PlayerPrefs.SetInt(SavedSettings.OldArenaKey, arena);
            var settings = new SavedSettings();
            Assert.That((settings.Fighter, settings.Arena), Is.EqualTo((fighterName, arenaName)));
            Assert.That(settings.AreNew, Is.False);

            StartOver();
            settings = new SavedSettings();
            settings.Take($"{{\"fighter\":{fighter},\"arena\":{arena}}}");
            Assert.That((settings.Fighter, settings.Arena), Is.EqualTo((fighterName, arenaName)), "Saved online by the older version.");
        }

        [Test]
        public void ANewChoice_CountsMoreThanTheOldPlace()
        {
            PlayerPrefs.SetInt(SavedSettings.OldFighterKey, 1);
            new SavedSettings().Fighter = "tamsin-rook";
            Assert.That(new SavedSettings().Fighter, Is.EqualTo("tamsin-rook"));
        }

        /// <summary>A fighter that this version does not know yet is kept for the one that does.</summary>
        [Test]
        public void SomebodyFromANewerVersion_KeepsTheirName()
        {
            var settings = new SavedSettings();
            settings.Take("{\"fighterName\":\"somebody-new\",\"arenaName\":\"Lighthouse\"}");
            Assert.That((settings.Fighter, settings.Arena), Is.EqualTo(("somebody-new", "Lighthouse")));
            Assert.That(settings.ToText(), Does.Contain("somebody-new").And.Contain("Lighthouse"));
        }

        /// <summary>The other phone may still have the version that only knows places.</summary>
        [Test]
        public void AnOlderVersion_StillFindsThePlace()
        {
            var text = new SavedSettings { Fighter = "bako-thorne", Arena = "Amphitheater" }.ToText();
            Assert.That(text, Does.Contain("\"fighter\":4").And.Contain("\"arena\":1"));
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
            var text = new SavedSettings { Sound = 1, Shake = 0, Fighter = "bako-thorne", Arena = "NightMarket" }.ToText();
            StartOver();
            var settings = new SavedSettings();
            settings.Take(text);
            Assert.That((settings.Sound, settings.Shake, settings.Flashes), Is.EqualTo((1, 0, 4)));
            Assert.That((new SavedSettings().Fighter, settings.Arena, settings.AreNew), Is.EqualTo(("bako-thorne", "NightMarket", false)));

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
