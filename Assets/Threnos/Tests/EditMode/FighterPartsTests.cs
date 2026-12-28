using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UIElements;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Threnos.Tests
{
    /// <summary>What only one fighter has is on that fighter. A new one brings their own along, and nothing that is shared is touched.</summary>
    public sealed class FighterPartsTests
    {
        private const string Folder = "Assets/Threnos/";

        private static readonly (string Prefab, string File, Type Sounds, Type Sign)[] Fighters =
        {
            ("Marrow", "marrow-quill", typeof(MarkSounds), null),
            ("Opponent", "marrow-quill", typeof(MarkSounds), null),
            ("Vesper", "vesper-lune", typeof(MoonSounds), typeof(StoreMoon)),
            ("Tamsin", "tamsin-rook", typeof(LanternSounds), typeof(PowerLantern)),
            ("Isolde", "isolde-kray", typeof(MagnetSounds), null),
            ("Bako", "bako-thorne", typeof(StoneSounds), null),
            ("Oriel", "oriel-dace", typeof(PaperSounds), typeof(FoldedSheet)),
        };

        [Test]
        public void EveryFighter_BringsTheirOwnSounds_WithSourcesOfTheirOwn(
            [ValueSource(nameof(Fighters))] (string Prefab, string File, Type Sounds, Type Sign) fighter)
        {
            var body = Body(fighter.Prefab);
            Assert.That(body.Sounds, Is.TypeOf(fighter.Sounds));
            Assert.That(body.GetComponentsInChildren<FighterSounds>(true), Is.EqualTo(new[] { body.Sounds }));

            var wired = new SerializedObject(body.Sounds);
            var field = wired.GetIterator();
            while (field.Next(true))
            {
                if (field.propertyType == SerializedPropertyType.ObjectReference && field.propertyPath.StartsWith("_"))
                    Assert.That(field.objectReferenceValue, Is.Not.Null, field.propertyPath);
            }

            var source = (AudioSource)wired.FindProperty("_source").objectReferenceValue;
            Assert.That(source.transform.IsChildOf(body.transform), Is.True, "Hush stops only what is on the fighter.");
            Assert.That(
                (source.playOnAwake, source.loop, source.mute, source.spatialBlend, source.volume, source.pitch),
                Is.EqualTo((false, false, false, 0f, 1f, 1f)));
        }

        [Test]
        public void EveryFighter_BringsTheirOwnSign_OrNone(
            [ValueSource(nameof(Fighters))] (string Prefab, string File, Type Sounds, Type Sign) fighter)
        {
            var sign = Body(fighter.Prefab).Sign;
            if (fighter.Sign == null)
            {
                Assert.That(sign, Is.Null);
                return;
            }

            var element = sign.Instantiate()[0];
            Assert.That(element, Is.TypeOf(fighter.Sign));
            Assert.That(element.pickingMode, Is.EqualTo(PickingMode.Ignore), "It would take touches away.");
            Assert.That(element.styleSheets.count, Is.EqualTo(1), "Taken out of its layout, it keeps its look.");

            var side = Fight.Practice(SixFighters.Load(fighter.File)).Fighter;
            Assert.That(() => ((IFighterSign)element).Reset(side), Throws.Nothing);
            Assert.That(() => ((IFighterSign)element).Tick(side), Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void OnlyIsolde_BringsElectricity() =>
            Assert.That(
                Fighters.Where(fighter => Body(fighter.Prefab).StrikeStyle.Electricity != null).Select(fighter => fighter.Prefab),
                Is.EqualTo(new[] { "Isolde" }));

        [Test]
        public void TheFight_KeepsNoSoundOfASingleFighterInTheMemory(
            [Values("Loading", "Fight", "BellFoundry", "Amphitheater", "NightMarket")] string scene) =>
            Assert.That(SoundsIn($"Scenes/{scene}.unity").Where(IsOfOneFighter), Is.Empty);

        [Test]
        public void AFighter_BringsNoSoundOfAnotherOne(
            [ValueSource(nameof(Fighters))] (string Prefab, string File, Type Sounds, Type Sign) fighter)
        {
            var others = SoundsIn($"Prefabs/{fighter.Prefab}.prefab")
                .Where(sound => IsOfOneFighter(sound) && !sound.StartsWith(StartOf(fighter.Prefab)));
            Assert.That(others, Is.Empty);
        }

        private static bool IsOfOneFighter(string sound) => Fighters.Any(fighter => sound.StartsWith(StartOf(fighter.Prefab)));

        /// <summary>How the names of their sounds begin. Marrow was there first, when nobody else had any.</summary>
        private static string StartOf(string prefab) =>
            prefab is "Marrow" or "Opponent" ? "special-" : prefab.ToLowerInvariant() + "-";

        private static IEnumerable<string> SoundsIn(string file) =>
            AssetDatabase.GetDependencies(Folder + file, recursive: true)
                .Where(path => AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(AudioClip))
                .Select(System.IO.Path.GetFileNameWithoutExtension);

        private static FighterView Body(string prefab) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}Prefabs/{prefab}.prefab").GetComponent<FighterView>();
    }
}
