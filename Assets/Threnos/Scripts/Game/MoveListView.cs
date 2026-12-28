using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Draws the move list of the chosen fighter on the controls page.</summary>
    internal sealed class MoveListView
    {
        private const string IconClass = "move__icon";
        private const string NextNoteClass = "marks__text--next";

        private readonly VisualElement _strikes;
        private readonly VisualElement _specials;

        public MoveListView(VisualElement root)
        {
            _strikes = root.Q("strikes");
            _specials = root.Q("specials");
        }

        /// <param name="notePicture">What the notes are about, above them. Null for none.</param>
        public void Show(MoveList list, VisualTreeAsset notePicture)
        {
            _strikes.Clear();
            foreach (var line in list.Strikes)
            {
                var row = Row(_strikes, line);
                row.Add(Word(line.Name, "move__name"));
                row.Add(Word(line.Text, "move__text"));
            }

            _specials.Clear();
            for (var i = 0; i < list.Specials.Count; i++) _specials.Add(Special(list.Specials[i], $"special-{i + 1}-"));
            if (list.Notes.Count > 0) _specials.Add(Notes(list.Notes, notePicture));
        }

        private static VisualElement Special(MoveLine line, string name)
        {
            var row = Row(null, line);
            row.AddToClassList("move--special");
            var words = Box("move__words");
            var head = Box("move__line");
            head.Add(Word(line.Name, "move__name", name + "name"));
            head.Add(Word(line.Cost, "move__cost", name + "cost"));
            words.Add(head);
            words.Add(Word(line.Presses, "move__presses", name + "presses"));
            words.Add(Word(line.Text, "move__text"));
            row.Add(words);
            return row;
        }

        private static VisualElement Notes(IReadOnlyList<string> notes, VisualTreeAsset picture)
        {
            var box = Box("marks");
            if (picture != null) picture.CloneTree(box);
            for (var i = 0; i < notes.Count; i++)
            {
                var note = Word(notes[i], "marks__text");
                note.EnableInClassList(NextNoteClass, i > 0);
                box.Add(note);
            }

            return box;
        }

        private static VisualElement Row(VisualElement parent, MoveLine line)
        {
            var row = Box("move");
            var icon = Box(IconClass);
            icon.AddToClassList($"{IconClass}--{line.Icon}");
            row.Add(icon);
            row.Add(Word(line.Keys, "move__key"));
            parent?.Add(row);
            return row;
        }

        private static VisualElement Box(string className)
        {
            var box = new VisualElement();
            box.AddToClassList(className);
            return box;
        }

        private static Label Word(string text, string className, string name = null)
        {
            var word = new Label(text) { name = name };
            word.AddToClassList(className);
            return word;
        }
    }
}
