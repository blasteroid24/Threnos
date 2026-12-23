using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// A dark plate with slanted ends and a thin edge, behind every button of the screens. It is drawn here because a
    /// style sheet cannot slant a box.
    /// </summary>
    [UxmlElement]
    internal sealed partial class SlantedPlate : VisualElement
    {
        private const float SlantPerHeight = 0.28f;
        private const float AccentInset = 12f;
        private const float AccentWidth = 10f;

        private static readonly CustomStyleProperty<Color> FillColor = new CustomStyleProperty<Color>("--plate-fill");
        private static readonly CustomStyleProperty<Color> EdgeColor = new CustomStyleProperty<Color>("--plate-edge");
        private static readonly CustomStyleProperty<float> EdgeWidth = new CustomStyleProperty<float>("--plate-line");

        private Color _fill;
        private Color _edge;
        private float _width;

        public SlantedPlate()
        {
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ => ReadStyle());
        }

        /// <summary>A short bar inside the left end, on the plates that stand in a column.</summary>
        [UxmlAttribute]
        public bool Accent { get; set; }

        private void ReadStyle()
        {
            customStyle.TryGetValue(FillColor, out _fill);
            customStyle.TryGetValue(EdgeColor, out _edge);
            customStyle.TryGetValue(EdgeWidth, out _width);
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            var size = layout.size;
            var painter = context.painter2D;
            var inset = _width * 0.5f;
            Trace(painter, inset, size.x - inset - size.y * SlantPerHeight, inset, size.y);
            painter.fillColor = _fill;
            painter.Fill();
            if (_width > 0f)
            {
                painter.strokeColor = _edge;
                painter.lineWidth = _width;
                painter.Stroke();
            }

            if (!Accent) return;

            Trace(painter, AccentInset, AccentInset + AccentWidth, AccentInset, size.y);
            painter.fillColor = _edge;
            painter.Fill();
        }

        /// <param name="left">Where it begins at the bottom of the plate.</param>
        /// <param name="right">Where it ends at the bottom of the plate.</param>
        /// <param name="inset">Kept free above and below.</param>
        private static void Trace(Painter2D painter, float left, float right, float inset, float height)
        {
            var slant = height * SlantPerHeight;
            var top = slant * (height - inset) / height;
            var bottom = slant * inset / height;
            painter.BeginPath();
            painter.MoveTo(new Vector2(left + top, inset));
            painter.LineTo(new Vector2(right + top, inset));
            painter.LineTo(new Vector2(right + bottom, height - inset));
            painter.LineTo(new Vector2(left + bottom, height - inset));
            painter.ClosePath();
        }
    }
}
