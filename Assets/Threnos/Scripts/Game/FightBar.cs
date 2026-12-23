using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// A slanted bar for health or power. It is drawn here because a style sheet cannot slant a box. It is drawn for the
    /// left side of the screen, and <see cref="Mirrored"/> flips it for the right side.
    /// </summary>
    [UxmlElement]
    internal sealed partial class FightBar : VisualElement
    {
        private const float SlantPerHeight = 0.6f;
        private const float EdgeWidth = 3f;
        private const float ShineShare = 0.4f;

        private static readonly CustomStyleProperty<Color> TrackColor = new CustomStyleProperty<Color>("--bar-track");
        private static readonly CustomStyleProperty<Color> FillColor = new CustomStyleProperty<Color>("--bar-fill");
        private static readonly CustomStyleProperty<Color> TrailColor = new CustomStyleProperty<Color>("--bar-trail");
        private static readonly CustomStyleProperty<Color> EdgeColor = new CustomStyleProperty<Color>("--bar-edge");
        private static readonly CustomStyleProperty<Color> ShineColor = new CustomStyleProperty<Color>("--bar-shine");

        private Color _track;
        private Color _fill;
        private Color _trail;
        private Color _edge;
        private Color _shine;
        private float _value = 1f;
        private float _trailValue;

        public FightBar()
        {
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ => ReadColors());
        }

        [UxmlAttribute]
        public bool Mirrored { get; set; }

        /// <summary>Health empties toward the middle of the screen; power fills toward it.</summary>
        [UxmlAttribute]
        public bool FillsTowardMiddle { get; set; }

        /// <summary>How full the bar is, from 0 to 1.</summary>
        public float Value
        {
            get => _value;
            set => Set(ref _value, value);
        }

        /// <summary>The paler part behind the fill, from 0 to 1.</summary>
        public float TrailValue
        {
            get => _trailValue;
            set => Set(ref _trailValue, value);
        }

        private void Set(ref float field, float value)
        {
            if (Mathf.Approximately(field, value)) return;

            field = value;
            MarkDirtyRepaint();
        }

        private void ReadColors()
        {
            customStyle.TryGetValue(TrackColor, out _track);
            customStyle.TryGetValue(FillColor, out _fill);
            customStyle.TryGetValue(TrailColor, out _trail);
            customStyle.TryGetValue(EdgeColor, out _edge);
            customStyle.TryGetValue(ShineColor, out _shine);
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            FillPart(painter, _track, 1f, 1f);
            if (_trailValue > _value) FillPart(painter, _trail, _trailValue, 1f);
            if (_value > 0f)
            {
                FillPart(painter, _fill, _value, 1f);
                FillPart(painter, _shine, _value, ShineShare);
            }

            Trace(painter, 1f, 1f);
            painter.strokeColor = _edge;
            painter.lineWidth = EdgeWidth;
            painter.Stroke();
        }

        private void FillPart(Painter2D painter, Color color, float share, float depth)
        {
            Trace(painter, share, depth);
            painter.fillColor = color;
            painter.Fill();
        }

        /// <param name="share">How much of the length, from the end the fill holds on to.</param>
        /// <param name="depth">How much of the height, from the top.</param>
        private void Trace(Painter2D painter, float share, float depth)
        {
            var size = layout.size;
            var slant = size.y * SlantPerHeight;
            var length = size.x - slant;
            var start = FillsTowardMiddle ? 0f : length * (1f - share);
            var end = FillsTowardMiddle ? length * share : length;
            var bottom = size.y * depth;
            var shift = slant * depth;

            painter.BeginPath();
            painter.MoveTo(Point(start, 0f, size.x));
            painter.LineTo(Point(end, 0f, size.x));
            painter.LineTo(Point(end + shift, bottom, size.x));
            painter.LineTo(Point(start + shift, bottom, size.x));
            painter.ClosePath();
        }

        private Vector2 Point(float x, float y, float width) => new Vector2(Mirrored ? width - x : x, y);
    }
}
