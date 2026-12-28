using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Threnos.Tests
{
    /// <summary>Checks that everyone in the menu is complete: numbers, a body, a line, a picture and a page of moves.</summary>
    public sealed class MenuFightersTests
    {
        private const string Fight = "Assets/Threnos/Scenes/Fight.unity";
        private const string Screens = "Assets/Threnos/UI/Screens.uxml";
        private const string Numbers = "Assets/Threnos/Data/";

        private static readonly string[] Files = { "marrow-quill", "vesper-lune", "tamsin-rook", "isolde-kray", "bako-thorne", "oriel-dace" };
        private static readonly string[] Scenes = { "Marrow", "Vesper", "Tamsin", "Isolde", "Bako", "Oriel" };

        private Scene _scene;

        [TearDown]
        public void Close()
        {
            if (_scene.IsValid()) EditorSceneManager.CloseScene(_scene, removeScene: true);
        }

        [Test]
        public void TheMenu_OffersEveryFighterOnce_WithABodyALineAndAPicture()
        {
            _scene = EditorSceneManager.OpenScene(Fight, OpenSceneMode.Additive);
            var room = _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TrainingRoom>(true)).Single();
            Assert.That(room.Fighters.Select(fighter => fighter.File.name), Is.EqualTo(Files));
            Assert.That(room.Fighters.Select(fighter => fighter.Scene), Is.EqualTo(Scenes));
            // Everybody can meet themselves. Only Marrow has other colors for that, which are Echo's.
            Assert.That(room.Fighters.Select(fighter => fighter.OtherScene), Is.EqualTo(Scenes.Select(name => name == "Marrow" ? "Echo" : name)));
            Assert.That(room.Fighters.Select(fighter => fighter.Style), Is.Unique.And.All.Not.Empty);
            Assert.That(room.Fighters.Select(fighter => fighter.Portrait), Is.Unique.And.All.Not.Null);
            Assert.That(
                room.Fighters.Select(fighter => (fighter.Portrait.width, fighter.Portrait.height)), Is.All.EqualTo((290, 256)));
        }

        [TestCaseSource(nameof(Files))]
        public void EveryFighter_HasAPage_WithRoomForEverySpecial(string file)
        {
            var specials = Read(file).Moves.Count(move => move.IsSpecial);
            var page = PageOf(file);
            for (var row = 1; row <= specials; row++)
                Assert.That(page.Q<Label>($"special-{row}-name"), Is.Not.Null, $"special {row}");
            Assert.That(page.Q<Label>($"special-{specials + 1}-name"), Is.Null);
        }

        /// <summary>Every move stands in the line of the buttons that bring it.</summary>
        [Test]
        public void BakosPage_NamesEveryMove_BesideItsButtons()
        {
            var lines = new Dictionary<string, string>
            {
                ["jab"] = "Light", ["stone-cross"] = "Light", ["headbutt"] = "Light",
                ["boot"] = "Heavy", ["stomp"] = "Heavy", ["low-kick"] = "Down + Heavy",
                ["shoulder-charge"] = "Dash, then...",
                ["slam"] = "Grab", ["over-shoulder"] = "Forward + Grab", ["low-sweep"] = "Down + Grab",
            };
            var bako = Read("bako-thorne");
            Assert.That(bako.Moves.Where(move => !move.IsSpecial).Select(move => move.Id), Is.EquivalentTo(lines.Keys));

            var page = PageOf("bako-thorne");
            foreach (var move in bako.Moves.Where(move => !move.IsSpecial))
            {
                var row = page.Query(className: "move").ToList()
                    .Single(line => line.Q<Label>(className: "move__name").text == lines[move.Id]);
                Assert.That(row.Q<Label>(className: "move__text").text, Does.Contain(move.Name).IgnoreCase);
            }
        }

        [Test]
        public void BakosPage_ShowsAsManyStones_AsHeHasParts()
        {
            Assert.That(PageOf("bako-thorne").Query(className: "stone").ToList(), Has.Count.EqualTo(Read("bako-thorne").Armor.Parts));
        }

        [Test]
        public void OrielsPage_NamesEveryMove_BesideItsButtons()
        {
            var lines = new Dictionary<string, string>
            {
                ["quick-hand"] = "Light", ["back-hand"] = "Light", ["turning-elbow"] = "Light",
                ["high-kick"] = "Heavy", ["wheel-kick"] = "Heavy", ["push-kick"] = "Forward + Heavy", ["low-kick"] = "Down + Heavy",
                ["leaping-kick"] = "Dash, then...",
                ["paper-bomb"] = "Paper bomb", ["burst"] = "Paper bomb", ["rising-palm"] = "Forward + Palm", ["low-sweep"] = "Down + Palm",
            };
            var oriel = Read("oriel-dace");
            Assert.That(oriel.Moves.Where(move => !move.IsSpecial).Select(move => move.Id), Is.EquivalentTo(lines.Keys));

            var page = PageOf("oriel-dace");
            foreach (var move in oriel.Moves.Where(move => !move.IsSpecial))
            {
                var row = page.Query(className: "move").ToList()
                    .Single(line => line.Q<Label>(className: "move__name").text == lines[move.Id]);
                var words = row.Q<Label>(className: "move__name").text + " " + row.Q<Label>(className: "move__text").text;
                Assert.That(words, Does.Contain(move.Name).IgnoreCase);
            }
        }

        [Test]
        public void OrielsPage_ShowsTheThreeShapesOfHerSheet()
        {
            var sheets = PageOf("oriel-dace").Query<FoldedSheet>().ToList();
            Assert.That(sheets.Select(sheet => (sheet.IsOut, sheet.IsOut ? 0f : sheet.Share)), Is.EqualTo(new[] { (false, 1f), (true, 0f), (false, 0.5f) }));
        }

        private static FighterData Read(string file) =>
            FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(Numbers + file + ".json").text);

        private static VisualElement PageOf(string file)
        {
            var page = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Screens).CloneTree().Q("moves-" + file);
            Assert.That(page, Is.Not.Null, file);
            return page;
        }
    }
}
