using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The two rows of holes along the edges of a film, slanted like everything here. They run with it.</summary>
    [UxmlElement]
    internal sealed partial class FilmHoles : VisualElement
    {
        private const float SlantPerHeight = 0.18f;

        private static readonly CustomStyleProperty<Color> HoleColor = new CustomStyleProperty<Color>("--hole");
        private static readonly CustomStyleProperty<float> HoleHeight = new CustomStyleProperty<float>("--hole-height");
        private static readonly CustomStyleProperty<float> HoleInset = new CustomStyleProperty<float>("--hole-inset");

        private Color _color;
        private float _height;
        private float _inset;
        private float _position;

        public FilmHoles()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("film__holes");
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ =>
            {
                customStyle.TryGetValue(HoleColor, out _color);
                customStyle.TryGetValue(HoleHeight, out _height);
                customStyle.TryGetValue(HoleInset, out _inset);
                MarkDirtyRepaint();
            });
        }

        /// <summary>How far to the right the film has run.</summary>
        public float Position
        {
            set
            {
                if (_position == value) return;

                _position = value;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            if (_height <= 0f) return;

            var size = layout.size;
            var painter = context.painter2D;
            var step = _height * 2.6f;
            painter.fillColor = _color;
            painter.BeginPath();
            for (var x = Mathf.Repeat(_position, step) - step - size.y * SlantPerHeight; x < size.x; x += step)
            {
                Hole(painter, x, _inset, size.y);
                Hole(painter, x, size.y - _inset - _height, size.y);
            }

            painter.Fill();
        }

        private void Hole(Painter2D painter, float x, float y, float whole)
        {
            // Both rows lie on the slant of the pictures between them.
            var left = x + (whole - y - _height) * SlantPerHeight;
            var slant = _height * SlantPerHeight;
            var width = _height * 1.5f;
            painter.MoveTo(new Vector2(left + slant, y));
            painter.LineTo(new Vector2(left + slant + width, y));
            painter.LineTo(new Vector2(left + width, y + _height));
            painter.LineTo(new Vector2(left, y + _height));
            painter.ClosePath();
        }
    }
}
