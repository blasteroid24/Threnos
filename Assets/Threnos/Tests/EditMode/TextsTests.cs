using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine.UIElements;

namespace Threnos.Tests
{
    /// <summary>Everything a player can read stands in one table, and everything in the table is read somewhere.</summary>
    public sealed class TextsTests
    {
        private const string Folder = "Assets/Threnos/";
        private const string Dev = "dev-only";

        /// <summary>The names in it look like keys, but the phone saves the settings under them.</summary>
        private const string SavedNames = "SavedSettings.cs";

        private static readonly string[] Layouts = { "Screens", "TrainingHud", "Intro" };

        /// <summary>Their keys are put together from the name of a fighter, an effect, a button or a scene.</summary>
        private static readonly string[] PutTogether = { "effect", "arena", "echo", "dummy" };

        private static readonly string[] Buttons = { "button.light", "button.heavy", "button.palm", "button.special" };

        [Test]
        public void Parse_ReadsATable_AndFillsInValues()
        {
            var texts = Texts.Parse(TableOf(("one", "ROUND {number}"), ("two", "{won} WON, {lost} LOST")));
            Assert.That(texts.With("one", "number", 2), Is.EqualTo("ROUND 2"));
            Assert.That(texts.With("two", "won", 3, "lost", 0), Is.EqualTo("3 WON, 0 LOST"));
            Assert.That(texts.Find("three"), Is.Null);
        }

        [Test]
        public void AMissingText_IsAFault_ThatNamesTheKey() =>
            Assert.That(() => Texts.Parse(TableOf(("one", "One")))["three"], Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("three"));

        [Test]
        public void Parse_RejectsADoubleKey_AnEmptyText_AndAFileWithoutTexts()
        {
            Assert.Throws<FormatException>(() => Texts.Parse(TableOf(("one", "One"), ("one", "Two"))));
            Assert.Throws<FormatException>(() => Texts.Parse(TableOf(("one", ""))));
            Assert.Throws<FormatException>(() => Texts.Parse("{}"));
        }

        [Test]
        public void WriteInto_GivesWordsToLabelsWithAKey_AndLeavesTheOthers()
        {
            var root = new VisualElement();
            foreach (var text in new[] { "#one", "#", "+", "Plain" }) root.Add(new Label(text));
            Texts.Parse(TableOf(("one", "One"))).WriteInto(root);
            Assert.That(root.Children().Select(label => ((Label)label).text), Is.EqualTo(new[] { "One", "#", "+", "Plain" }));
        }

        [TestCaseSource(nameof(Layouts))]
        public void ALayout_HoldsKeys_InsteadOfWords(string layout)
        {
            var root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>($"{Folder}UI/{layout}.uxml").CloneTree();
            root.Query(className: Dev).ForEach(element => element.RemoveFromHierarchy());
            var labels = root.Query<Label>().ToList();
            Assert.That(labels.Where(label => label.text.Any(char.IsLetter) && label.text[0] != Texts.KeyMark).Select(label => label.text), Is.Empty);
            Assert.That(() => EnglishTexts.Load().WriteInto(root), Throws.Nothing);
            Assert.That(labels.Where(label => label.text.StartsWith("#")), Is.Empty);
        }

        [Test]
        public void TheCode_AsksOnlyForTextsThatAreThere_AndNoTextIsLeftOver()
        {
            var texts = EnglishTexts.Load();
            var fighters = SixFighters.Load().Select(fighter => fighter.Id).ToArray();
            var groups = texts.Keys.Select(GroupOf).Distinct().Except(PutTogether).Except(fighters).ToArray();
            var code = string.Concat(Directory.GetFiles(Folder + "Scripts/Game", "*.cs")
                .Where(file => Path.GetFileName(file) != SavedNames).Select(File.ReadAllText));
            var asked = Regex.Matches(code, "\"([a-z]+\\.[a-z-]+)\"").Select(match => match.Groups[1].Value)
                .Where(key => groups.Contains(GroupOf(key))).ToHashSet();
            Assert.That(asked.Except(texts.Keys), Is.Empty, "Missing in the table");

            var layouts = string.Concat(Layouts.Select(layout => File.ReadAllText($"{Folder}UI/{layout}.uxml")));
            var used = Regex.Matches(layouts, "\"#([^\"]+)\"").Select(match => match.Groups[1].Value).Concat(asked).Concat(Buttons);
            Assert.That(texts.Keys.Where(key => groups.Contains(GroupOf(key))).Except(used), Is.Empty, "Read nowhere");
        }

        [Test]
        public void EveryEffectWithWords_IsOneThatAMoveCanHave() =>
            Assert.That(
                EnglishTexts.Load().Keys.Where(key => GroupOf(key) == "effect").Select(key => key.Substring("effect.".Length)),
                Is.SubsetOf(Enum.GetNames(typeof(MoveEffect))));

        [Test]
        public void TheOpponentAndTheDummy_HaveNames()
        {
            var texts = EnglishTexts.Load();
            Assert.That(texts[SixFighters.LoadMind().Id + ".name"], Is.EqualTo("Echo"));
            Assert.That(texts.NameOf(FighterData.Dummy), Is.EqualTo("Training dummy"));
        }

        private static string GroupOf(string key) => key.Substring(0, key.IndexOf('.'));

        private static string TableOf(params (string Key, string Text)[] entries) =>
            "{\"texts\":[" + string.Join(",", entries.Select(entry => $"{{\"key\":\"{entry.Key}\",\"text\":\"{entry.Text}\"}}")) + "]}";
    }
}
