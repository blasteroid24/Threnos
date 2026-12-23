using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>A line of metal with a crack in it, like the bell and the O in the game's name. It cools toward its far end.</summary>
    [UxmlElement]
    internal sealed partial class CrackedLine : VisualElement
    {
        private const float Thickness = 5f;
        private const float FadeFrom = 0.55f;

        private static readonly CustomStyleProperty<Color> MetalColor = new CustomStyleProperty<Color>("--line");
        private static readonly CustomStyleProperty<Color> CrackColor = new CustomStyleProperty<Color>("--crack");

        /// <summary>Along the line, and up or down from its middle, as shares of the size.</summary>
        private static readonly Vector2[] Crack =
        {
            new Vector2(0.3f, 0f), new Vector2(0.35f, -0.42f), new Vector2(0.38f, 0.42f), new Vector2(0.43f, 0f),
        };

        private Color _metal;
        private Color _crack;

        public CrackedLine()
        {
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ =>
            {
                customStyle.TryGetValue(MetalColor, out _metal);
                customStyle.TryGetValue(CrackColor, out _crack);
                MarkDirtyRepaint();
            });
        }

        [UxmlAttribute] public bool Mirrored { get; set; }

        private void Draw(MeshGenerationContext context)
        {
            var clear = _metal;
            clear.a = 0f;
            var painter = context.painter2D;
            painter.lineWidth = Thickness;
            painter.lineJoin = LineJoin.Miter;

            Stroke(painter, _metal, Vector2.zero, Crack[0]);
            Stroke(painter, _crack, Crack);
            Stroke(painter, _metal, Crack[Crack.Length - 1], new Vector2(FadeFrom, 0f));
            const int steps = 12;
            for (var i = 0; i < steps; i++)
            {
                var from = Mathf.Lerp(FadeFrom, 1f, i / (float)steps);
                var to = Mathf.Lerp(FadeFrom, 1f, (i + 1) / (float)steps);
                Stroke(
                    painter, Color.Lerp(_metal, clear, (i + 0.5f) / steps), new Vector2(from, 0f), new Vector2(to, 0f));
            }
        }

        private void Stroke(Painter2D painter, Color color, params Vector2[] places)
        {
            painter.strokeColor = color;
            painter.BeginPath();
            painter.MoveTo(Place(places[0]));
            for (var i = 1; i < places.Length; i++) painter.LineTo(Place(places[i]));
            painter.Stroke();
        }

        private Vector2 Place(Vector2 share) => new Vector2(
            (Mirrored ? 1f - share.x : share.x) * layout.width, (0.5f + share.y) * layout.height);
    }
}
