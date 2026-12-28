using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>A moon beside the power bar. It waxes with the stored strike: a crescent for a light one, full for the
    /// most that can be kept.</summary>
    [UxmlElement]
    internal sealed partial class StoreMoon : VisualElement, IFighterSign
    {
        private const int Corners = 16;
        private const float EdgeWidth = 3f;
        private const float GlidePerTick = 0.12f;

        private static readonly CustomStyleProperty<Color> DarkColor = new CustomStyleProperty<Color>("--moon-dark");
        private static readonly CustomStyleProperty<Color> LitColor = new CustomStyleProperty<Color>("--moon-lit");
        private static readonly CustomStyleProperty<Color> EdgeColor = new CustomStyleProperty<Color>("--moon-edge");

        private Color _dark;
        private Color _lit;
        private Color _edge;
        private float _share;

        public StoreMoon()
        {
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ => ReadColors());
        }

        /// <summary>How full it is, from 0 to 1.</summary>
        public float Share => _share;

        /// <summary>It waxes again from nothing.</summary>
        public void Reset(FighterState side) => Set(0f);

        public void Tick(FighterState side) =>
            Set(Mathf.MoveTowards(_share, side.Stored / (float)side.Data.Store.Most, GlidePerTick));

        private void Set(float share)
        {
            if (share == _share) return;

            _share = share;
            MarkDirtyRepaint();
        }

        private void ReadColors()
        {
            customStyle.TryGetValue(DarkColor, out _dark);
            customStyle.TryGetValue(LitColor, out _lit);
            customStyle.TryGetValue(EdgeColor, out _edge);
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            var middle = layout.size * 0.5f;
            var radius = Mathf.Min(middle.x, middle.y) - EdgeWidth * 0.5f;
            painter.BeginPath();
            painter.Arc(middle, radius, 0f, 360f);
            painter.fillColor = _dark;
            painter.Fill();
            if (_share > 0f) FillLitPart(painter, middle, radius);

            painter.BeginPath();
            painter.Arc(middle, radius, 0f, 360f);
            painter.strokeColor = _share > 0f ? _lit : _edge;
            painter.lineWidth = EdgeWidth;
            painter.Stroke();
        }

        /// <summary>Down along the right edge of the moon, then back up along the line between light and shadow.</summary>
        private void FillLitPart(Painter2D painter, Vector2 middle, float radius)
        {
            painter.BeginPath();
            painter.MoveTo(middle + Vector2.down * radius);
            for (var i = 1; i <= Corners; i++) painter.LineTo(middle + EdgeAt(i, 1f) * radius);
            for (var i = Corners - 1; i > 0; i--) painter.LineTo(middle + EdgeAt(i, 1f - 2f * _share) * radius);
            painter.ClosePath();
            painter.fillColor = _lit;
            painter.Fill();
        }

        private static Vector2 EdgeAt(int corner, float width)
        {
            var angle = Mathf.PI * corner / Corners;
            return new Vector2(Mathf.Sin(angle) * width, -Mathf.Cos(angle));
        }
    }
}
