using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>One of the two in a room: the face and name of the fighter they chose, and whether they are ready.</summary>
    internal sealed class RoomSeat
    {
        private const string ReadyClass = "seat--ready";
        private const string EmptyClass = "seat--empty";
        private const int Nobody = -1;

        private readonly VisualElement _root;
        private readonly Label _name;
        private readonly Label _state;
        private readonly List<VisualElement> _faces = new List<VisualElement>();
        private readonly List<string> _names = new List<string>();
        private int _shown = int.MinValue;

        public RoomSeat(VisualElement root, IEnumerable<(Texture2D Face, string Name)> fighters)
        {
            _root = root;
            _name = root.Q<Label>(className: "seat__name");
            _state = root.Q<Label>(className: "seat__state");
            var place = root.Q(className: "seat__face");
            foreach (var (face, name) in fighters)
            {
                var picture = new SlantedPicture(face);
                picture.AddToClassList("seat__picture");
                place.Add(picture);
                _faces.Add(picture);
                _names.Add(name);
            }

            ShowNobody(string.Empty);
        }

        public void Show(int fighter, string state, bool isReady)
        {
            _state.text = state;
            _root.EnableInClassList(ReadyClass, isReady);
            if (fighter == _shown) return;

            _shown = fighter;
            _root.EnableInClassList(EmptyClass, fighter == Nobody);
            _name.text = fighter == Nobody ? string.Empty : _names[fighter];
            for (var i = 0; i < _faces.Count; i++)
                _faces[i].style.display = i == fighter ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void ShowNobody(string state) => Show(Nobody, state, isReady: false);
    }
}
