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
            var room = OpenRoom();
            Assert.That(room.Fighters.Select(fighter => fighter.File.name), Is.EqualTo(Files));
            Assert.That(room.Fighters.Select(fighter => FighterFile.Parse(fighter.File.text).Id), Is.EqualTo(Files), "The texts are found by both.");
            Assert.That(room.Fighters.Select(fighter => MindFile.ParseHabits(fighter.Habits.text).Fighter), Is.EqualTo(Files), "The computer plays them.");
            Assert.That(room.Fighters.Select(fighter => fighter.Scene), Is.EqualTo(Scenes));
            // Everybody can meet themselves, and nobody in the same colors.
            Assert.That(
                room.Fighters.Select(fighter => fighter.OtherScene), Is.EqualTo(Scenes.Select(name => name == "Marrow" ? "Echo" : name + "Second")));
            Assert.That(room.Fighters.Select(fighter => EnglishTexts.Load()[fighter.StyleKey]), Is.Unique.And.All.Not.Empty);
            Assert.That(room.Fighters.Select(fighter => fighter.Portrait), Is.Unique.And.All.Not.Null);
            Assert.That(
                room.Fighters.Select(fighter => (fighter.Portrait.width, fighter.Portrait.height)), Is.All.EqualTo((290, 256)));
            var large = room.Fighters.SelectMany(fighter => new[] { fighter.VersusPicture, fighter.OtherVersusPicture }).ToArray();
            Assert.That(large, Is.Unique.And.All.Not.Null);
            Assert.That(large.Select(picture => (picture.width, picture.height)), Is.All.EqualTo((896, 896)));
            var backdrops = room.Fighters.Select(fighter => fighter.VersusBackdrop).ToArray();
            Assert.That(backdrops, Is.Unique.And.All.Not.Null, "Each has a power of their own.");
        }

        [Test]
        public void TheControlsPage_DrawsEveryLineOfTheMoveList([ValueSource(nameof(Files))] string file)
        {
            var list = new MoveList(Read(file), EnglishTexts.Load());
            var page = PageOf(file);
            Assert.That(page.Q("strikes").Query(className: "move").ToList(), Has.Count.EqualTo(list.Strikes.Count));
            Assert.That(page.Q("specials").Query(className: "move").ToList(), Has.Count.EqualTo(list.Specials.Count));
            for (var row = 1; row <= list.Specials.Count; row++)
                Assert.That(page.Q<Label>($"special-{row}-name").text, Is.EqualTo(list.Specials[row - 1].Name));
            Assert.That(page.Q("specials").Query<Label>(className: "marks__text").ToList().Select(note => note.text), Is.EqualTo(list.Notes));
        }

        [Test]
        public void AnotherFighter_TakesThePlaceOfTheLast()
        {
            var page = PageOf("marrow-quill");
            new MoveListView(page).Show(new MoveList(Read("oriel-dace"), EnglishTexts.Load()), null);
            Assert.That(page.Query<Label>(className: "move__cost").ToList(), Has.Count.EqualTo(2));
            Assert.That(page.Query(className: "mark").ToList(), Is.Empty);
        }

        [Test]
        public void MarrowsPage_ShowsAsManyMarks_AsFitOnSomebody()
        {
            Assert.That(PageOf("marrow-quill").Query(className: "mark").ToList(), Has.Count.EqualTo(FighterState.MostMarks));
        }

        [Test]
        public void BakosPage_ShowsAsManyStones_AsHeHasParts()
        {
            Assert.That(PageOf("bako-thorne").Query(className: "stone").ToList(), Has.Count.EqualTo(Read("bako-thorne").Armor.Parts));
        }

        [Test]
        public void OrielsPage_ShowsTheThreeShapesOfHerSheet()
        {
            var sheets = PageOf("oriel-dace").Query<FoldedSheet>().ToList();
            Assert.That(sheets.Select(sheet => (sheet.IsOut, sheet.IsOut ? 0f : sheet.Share)), Is.EqualTo(new[] { (false, 1f), (true, 0f), (false, 0.5f) }));
        }

        private static FighterData Read(string file) =>
            FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(Numbers + file + ".json").text);

        /// <summary>The page as the game draws it, with the picture that the fight's scene gives this fighter.</summary>
        private VisualElement PageOf(string file)
        {
            var fighter = OpenRoom().Fighters.Single(one => one.File.name == file);
            Assert.That(fighter.NotePicture, Is.Not.Null, file);
            var page = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Screens).CloneTree().Q("moves");
            new MoveListView(page).Show(new MoveList(Read(file), EnglishTexts.Load()), fighter.NotePicture);
            return page;
        }

        private TrainingRoom OpenRoom()
        {
            _scene = EditorSceneManager.OpenScene(Fight, OpenSceneMode.Additive);
            return _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TrainingRoom>(true)).Single();
        }
    }
}
