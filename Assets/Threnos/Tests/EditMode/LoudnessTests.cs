using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Threnos.Game;

namespace Threnos.Tests
{
    /// <summary>
    /// Keeps the sounds equally loud, also those of new fighters. Nobody has to listen for that. Whether they are good is
    /// still for ears to say.
    /// </summary>
    public sealed class LoudnessTests
    {
        /// <summary>The volume of every group of sounds in the fight scene.</summary>
        private const float Volume = 0.8f;

        /// <summary>A little over the limit for a moment cannot be heard. More than this crackles.</summary>
        private const double MostOver = 1.0;

        private static IEnumerable<string[]> Versions() =>
            Directory.GetFiles("Assets/Threnos/Audio", "*.wav").Select(Path.GetFileNameWithoutExtension)
                .Where(name => char.IsDigit(name[name.Length - 1]) && Families().Contains(FamilyOf(name)))
                .GroupBy(FamilyOf).Select(family => family.OrderBy(name => name).ToArray());

        /// <summary>Played in turn, so none may stick out. Others climb on purpose.</summary>
        private static string[] Families() => new[]
        {
            "punch-light", "punch-heavy", "kick-light", "kick-heavy", "block", "thud", "whoosh-quick", "whoosh-light", "whoosh-heavy", "dash",
        };

        private static object[] FinisherEnds() => new object[]
        {
            new object[] { "Marrow", new[] { ("special-final", MarkSounds.LastBlowVolume), ("kick-heavy-1", MarkSounds.HitUnderLastBlowVolume), ("thud-1", 1f) } },
            new object[] { "Vesper", new[] { ("vesper-moonburst", MoonSounds.OwnVolume), ("thud-1", 1f) } },
            new object[] { "Tamsin", new[] { ("tamsin-every-lamp", LanternSounds.BurstVolume), ("thud-1", FightSounds.UnderOwnSound) } },
            new object[] { "Bako", new[] { ("bako-keystone", StoneSounds.KeystoneVolume), ("thud-1", FightSounds.UnderOwnSound) } },
            new object[] { "Isolde", new[] { ("isolde-lightning", MagnetSounds.LightningVolume), ("isolde-land", MagnetSounds.SlammedVolume), ("fall-stone-1", MagnetSounds.FallVolumeUnderLightning) } },
            new object[] { "Oriel", new[] { ("oriel-packet-burst", PaperSounds.GreatBurstVolume), ("thud-1", FightSounds.UnderOwnSound) } },
        };

        private static string FamilyOf(string name) => name.Substring(0, name.Length - 2);

        [TestCaseSource(nameof(Versions))]
        public void Versions_AreEquallyLoud(string[] names)
        {
            var loudness = names.Select(name => PhoneLoudness.Of((name, 1f)).Loudness).ToArray();
            Assert.That(loudness.Max() - loudness.Min(), Is.LessThan(2.0), string.Join(", ", loudness.Select(one => $"{one:0.0}")));
        }

        [Test]
        public void AHeavyKick_IsAsLoudAsAHeavyPunch()
        {
            var kick = PhoneLoudness.Of(("kick-heavy-1", 1f)).Loudness;
            Assert.That(kick, Is.EqualTo(PhoneLoudness.Of(("punch-heavy-1", 1f)).Loudness).Within(1.5));
            Assert.That(kick, Is.GreaterThan(PhoneLoudness.Of(("kick-light-1", 1f)).Loudness + 5));
        }

        [Test]
        public void TheAnnouncer_SaysBothWordsEquallyLoud() => Assert.That(
            PhoneLoudness.Of(("announcer-ko", 1f)).Loudness, Is.EqualTo(PhoneLoudness.Of(("announcer-fight", 1f)).Loudness).Within(1.5));

        [TestCaseSource(nameof(FinisherEnds))]
        public void TheEndOfAFinisher_IsLoud_ButNotOverTheLimit(string who, (string name, float volume)[] sounds)
        {
            var end = PhoneLoudness.Of(sounds.Select(sound => (sound.name, sound.volume * Volume)).ToArray());
            Assert.That(end.Loudness, Is.InRange(-11.0, -7.0), who);
            Assert.That(end.Peak, Is.LessThan(MostOver), who);
        }
    }
}
