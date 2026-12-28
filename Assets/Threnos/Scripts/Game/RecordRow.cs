using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The columns of the account page, one for each fighter. What does not fit beside each other can be pushed into view.</summary>
    internal sealed class RecordRow : ISwipeable
    {
        private const string StripClass = "strip";

        /// <summary>From one column to the next, in panel units. The last one in view is cut off, which shows that there are more. When all
        /// fit they share the room.</summary>
        private const float ColumnWidth = 176f;

        private readonly StripMotion _motion;
        private readonly SwipeFinger _finger = new SwipeFinger();
        private readonly VisualElement _columns = new VisualElement();
        private readonly int _count;
        private float _width = ColumnWidth;
        private float _drawnAt;

        public RecordRow(FilmFrame frame, IReadOnlyCollection<VisualElement> columns)
        {
            _count = columns.Count;
            _motion = new StripMotion(_count, isRing: false);
            frame.Strip = this;
            frame.AddToClassList(ScreenButtons.ButtonClass);
            frame.AddToClassList(StripClass);
            _columns.AddToClassList("account__columns");
            foreach (var column in columns) _columns.Add(column);

            frame.Add(_columns);
            frame.RegisterCallback<GeometryChangedEvent>(change => ShareRoom(change.newRect.width));
        }

        public void Grab(Vector2 at)
        {
            _finger.Grab(at);
            _motion.Grab();
        }

        public void Drag(Vector2 at) => _motion.Drag(-_finger.Drag(at) / _width);

        public VisualElement LetGo()
        {
            _motion.LetGo();
            return null;
        }

        /// <summary>Call once per rendered frame.</summary>
        public void Advance(float seconds)
        {
            _motion.Advance(seconds);
            if (_motion.Position == _drawnAt) return;

            _drawnAt = _motion.Position;
            _columns.style.translate = new Translate(-_drawnAt * _width, 0f);
        }

        private void ShareRoom(float room)
        {
            _width = Mathf.Max(ColumnWidth, room / _count);
            foreach (var column in _columns.Children()) column.style.width = _width;
            _motion.End = _count - room / _width;
        }
    }
}
