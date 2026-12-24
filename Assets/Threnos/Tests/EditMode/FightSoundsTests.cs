using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Which sound belongs to which move. How it sounds is for ears.</summary>
    public sealed class FightSoundsTests
    {
        private static readonly string[] Fighters = { "marrow-quill", "vesper-lune", "tamsin-rook", "isolde-kray" };

        private static IEnumerable<MoveData> Moves(string fighter) => FighterFile.Parse(
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{fighter}.json").text).Moves;

        private static MoveData Move(string fighter, string id) => Moves(fighter).Single(move => move.Id == id);

        [Test]
        public void OnlyGroundToll_StrikesTheFloor()
        {
            var floor = Fighters.SelectMany(Moves).Where(FightSounds.StrikesTheFloor).Select(move => move.Id);
            Assert.That(floor, Is.EqualTo(new[] { "ground-toll" }));
        }

        [TestCaseSource(nameof(Fighters))]
        public void EveryWhoosh_StartsInsideItsMove(string fighter)
        {
            var never = Moves(fighter)
                .Where(move => !HasItsOwnSound(move) && FightSounds.SwingTickOf(move) < 1)
                .Select(move => move.Id);
            Assert.That(never, Is.Empty);
        }

        [Test]
        public void AHeavierHit_IsLouder()
        {
            var volumes = new[] { "elbow", "knee", "spinning-back-kick", "falling-bell" }
                .Select(id => FightSounds.HitVolumeOf(Move("marrow-quill", id))).ToArray();
            Assert.That(volumes, Is.Ordered.Ascending);
            Assert.That(volumes, Is.Unique);
            Assert.That(volumes, Is.All.InRange(0.5f, 1f));
        }

        [Test]
        public void ASound_DoesNotRepeat_WhenOthersPlayInBetween()
        {
            var versions = new SoundVersions();
            var (whoosh, kick, thud) = (Clips(), Clips(), Clips());
            var kicks = new List<AudioClip>();
            for (var i = 0; i < 4; i++)
            {
                versions.Next(whoosh);
                kicks.Add(versions.Next(kick));
                versions.Next(thud);
            }

            Assert.That(kicks.Take(3), Is.Unique);
            Assert.That(kicks[3], Is.SameAs(kicks[0]));
        }

        [Test]
        public void AForgottenSound_StartsWithItsFirstVersionAgain()
        {
            var versions = new SoundVersions();
            var steps = Clips();
            versions.Next(steps);
            versions.Forget(steps);
            Assert.That(versions.Next(steps), Is.SameAs(steps[0]));
        }

        private static bool HasItsOwnSound(MoveData move) => FightSounds.StrikesTheFloor(move) ||
            move.Effect is MoveEffect.Catch or MoveEffect.Detonate or MoveEffect.Return;

        private static AudioClip[] Clips() =>
            Enumerable.Range(0, 3).Select(i => AudioClip.Create($"version {i}", 1, 1, 44100, false)).ToArray();
    }
}
