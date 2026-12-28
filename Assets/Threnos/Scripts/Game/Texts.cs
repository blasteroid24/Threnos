using System;
using System.Collections.Generic;
using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// Every word a player can read, from one table. Another language is another file with the same keys. The names here are
    /// the file format.
    /// </summary>
    internal sealed class Texts
    {
        /// <summary>A label of a layout that begins with it holds a key instead of words.</summary>
        public const char KeyMark = '#';

        private readonly Dictionary<string, string> _texts = new Dictionary<string, string>();

        private Texts()
        {
        }

        public IReadOnlyCollection<string> Keys => _texts.Keys;

        public string this[string key] =>
            Find(key) ?? throw new KeyNotFoundException($"The table of texts has no \"{key}\".");

        public static Texts Parse(string json)
        {
            var file = JsonUtility.FromJson<TextsEntry>(json);
            if (file?.texts == null) throw new FormatException("The table of texts needs 'texts'.");

            var texts = new Texts();
            foreach (var entry in file.texts)
            {
                if (string.IsNullOrEmpty(entry.key) || string.IsNullOrEmpty(entry.text))
                    throw new FormatException($"A text needs a key and words: \"{entry.key}\", \"{entry.text}\".");
                if (!texts._texts.TryAdd(entry.key, entry.text))
                    throw new FormatException($"The table of texts has \"{entry.key}\" twice.");
            }

            return texts;
        }

        /// <summary>The words, or null if there are none. For what only some fighters have.</summary>
        public string Find(string key) => _texts.TryGetValue(key, out var text) ? text : null;

        /// <summary>Puts a value where the words have its name in braces, so a language can place it where it belongs.</summary>
        public string With(string key, string name, object value) => Fill(this[key], name, value);

        public string With(string key, string name, object value, string otherName, object otherValue) =>
            Fill(With(key, name, value), otherName, otherValue);

        public static string Fill(string text, string name, object value) => text.Replace("{" + name + "}", value.ToString());

        public string NameOf(FighterData fighter) => this[fighter.Id + ".name"];

        public string NameOf(FighterData fighter, MoveData move) => this[$"{fighter.Id}.move.{move.Id}"];

        /// <summary>Gives every label with a key its words.</summary>
        public void WriteInto(VisualElement root) => root.Query<Label>().ForEach(label =>
        {
            if (label.text.Length > 1 && label.text[0] == KeyMark) label.text = this[label.text.Substring(1)];
        });

        [Serializable]
        private sealed class TextsEntry
        {
            public TextEntry[] texts;
        }

        [Serializable]
        private sealed class TextEntry
        {
            public string key;
            public string text;
        }
    }
}
