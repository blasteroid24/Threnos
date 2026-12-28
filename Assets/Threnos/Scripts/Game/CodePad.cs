using System;
using System.Collections.Generic;
using Threnos.Services;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// Places for the letters of a code, and a key for every letter there is. The phone's own keyboard would cover half the
    /// screen and offer letters that no code has.
    /// </summary>
    internal sealed class CodePad
    {
        public const string KeyPrefix = "key-";
        private const string DeleteKey = KeyPrefix + "delete";
        private const string FilledClass = "code-slot--filled";

        private readonly List<Label> _slots = new List<Label>();

        public CodePad(VisualElement slots, VisualElement keys, Texts texts)
        {
            for (var i = 0; i < RoomCode.Length; i++)
            {
                var slot = new Label();
                slot.AddToClassList("code-slot");
                slots.Add(slot);
                _slots.Add(slot);
            }

            foreach (var letter in RoomCode.Letters) keys.Add(Key(KeyPrefix + letter, letter.ToString()));
            var delete = Key(DeleteKey, texts["friend.delete-letter"]);
            delete.AddToClassList("code-key--delete");
            keys.Add(delete);
        }

        /// <summary>What was typed so far.</summary>
        public string Typed { get; private set; } = string.Empty;

        public bool IsFull => Typed.Length == RoomCode.Length;

        /// <summary>A letter after a full code begins a new one, because the full one did not work.</summary>
        /// <returns>Whether the button was one of the keys.</returns>
        public bool Press(string button)
        {
            if (!button.StartsWith(KeyPrefix, StringComparison.Ordinal)) return false;

            if (button == DeleteKey) Show(Typed.Length == 0 ? Typed : Typed[..^1]);
            else Show((IsFull ? string.Empty : Typed) + button[KeyPrefix.Length..]);
            return true;
        }

        public void Clear() => Show(string.Empty);

        private void Show(string typed)
        {
            Typed = typed;
            for (var i = 0; i < _slots.Count; i++)
            {
                _slots[i].text = i < typed.Length ? typed[i].ToString() : string.Empty;
                _slots[i].EnableInClassList(FilledClass, i < typed.Length);
            }
        }

        private static VisualElement Key(string name, string word)
        {
            var key = new VisualElement { name = name };
            key.AddToClassList(ScreenButtons.ButtonClass);
            key.AddToClassList("code-key");
            var plate = new SlantedPlate();
            plate.AddToClassList("button__plate");
            key.Add(plate);
            var letter = new Label(word);
            letter.AddToClassList("button__word");
            key.Add(letter);
            return key;
        }
    }
}
