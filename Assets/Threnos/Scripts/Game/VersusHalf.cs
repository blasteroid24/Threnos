using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// One of the two film frames of the versus screen: a slanted half of the screen with a fighter on it. Both halves have the
    /// size of the whole screen and share the slanted line in its middle.
    /// </summary>
    [UxmlElement]
    internal sealed partial class VersusHalf : VisualElement
    {
        private const float SlantPerHeight = 0.18f;

        /// <summary>The picture is as high as this share of the screen, and its middle is this far from the middle line.</summary>
        private const float PictureHeight = 0.9f;
        private const float PictureFromMiddle = 0.36f;

        /// <summary>From here down it gets darker, so that the names can be read.</summary>
        private const float ShadeFrom = 0.46f;

        private static readonly CustomStyleProperty<Color> DarkColor = new CustomStyleProperty<Color>("--half-dark");
        private static readonly CustomStyleProperty<Color> EdgeColor = new CustomStyleProperty<Color>("--half-edge");
        private static readonly CustomStyleProperty<float> EdgeWidth = new CustomStyleProperty<float>("--half-line");
        private static readonly CustomStyleProperty<Color> ShadeColor = new CustomStyleProperty<Color>("--half-shade");
        private static readonly CustomStyleProperty<float> LightShare = new CustomStyleProperty<float>("--half-light");

        private readonly List<Vector2> _corners = new List<Vector2>();
        private readonly List<Vector2> _cut = new List<Vector2>();
        private Texture2D _picture;
        private Color _light;
        private Color _dark;
        private Color _edge;
        private Color _shade;
        private float _width;
        private float _lightShare;

        public VersusHalf()
        {
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ =>
            {
                customStyle.TryGetValue(DarkColor, out _dark);
                customStyle.TryGetValue(EdgeColor, out _edge);
                customStyle.TryGetValue(EdgeWidth, out _width);
                customStyle.TryGetValue(ShadeColor, out _shade);
                customStyle.TryGetValue(LightShare, out _lightShare);
                MarkDirtyRepaint();
            });
        }

        /// <summary>The other side. Its picture is mirrored, so that the two look at each other.</summary>
        [UxmlAttribute]
        public bool OnTheRight { get; set; }

        /// <param name="light">Of the fighter's powers. It glows behind them.</param>
        public void Show(Texture2D picture, Color light)
        {
            _picture = picture;
            _light = light;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            var size = layout.size;
            var outer = OnTheRight ? size.x : 0f;
            Take(outer, 0f, size.y);
            Fill(context, _corners, null, corner => new Vertex
            {
                position = new Vector3(corner.x, corner.y, Vertex.nearZ),
                tint = Color.Lerp(_dark, _light, corner.y > 0f && corner.x != outer ? _lightShare : 0f),
            });
            if (_picture != null) DrawPicture(context);

            var clear = _shade;
            clear.a = 0f;
            Take(outer, size.y * ShadeFrom, size.y);
            Fill(context, _corners, null, corner => new Vertex
            {
                position = new Vector3(corner.x, corner.y, Vertex.nearZ),
                tint = corner.y < size.y ? clear : _shade,
            });

            var painter = context.painter2D;
            painter.strokeColor = _edge;
            painter.lineWidth = _width;
            painter.BeginPath();
            painter.MoveTo(new Vector2(EdgeAt(0f), 0f));
            painter.LineTo(new Vector2(EdgeAt(size.y), size.y));
            painter.Stroke();
        }

        /// <summary>This half of the screen, between two heights.</summary>
        private void Take(float outer, float top, float bottom)
        {
            _corners.Clear();
            _corners.Add(new Vector2(outer, top));
            _corners.Add(new Vector2(EdgeAt(top), top));
            _corners.Add(new Vector2(EdgeAt(bottom), bottom));
            _corners.Add(new Vector2(outer, bottom));
        }

        private void DrawPicture(MeshGenerationContext context)
        {
            var size = layout.size;
            var height = size.y * PictureHeight;
            var width = height * _picture.width / _picture.height;
            var middle = size.x * 0.5f + (OnTheRight ? 1f : -1f) * PictureFromMiddle * size.y;
            var place = new Rect(middle - width * 0.5f, size.y - height, width, height);

            // What would lie on the other half is cut off along the line.
            _corners.Clear();
            _corners.Add(new Vector2(place.xMin, place.yMin));
            _corners.Add(new Vector2(place.xMax, place.yMin));
            _corners.Add(new Vector2(place.xMax, place.yMax));
            _corners.Add(new Vector2(place.xMin, place.yMax));
            Cut();
            Fill(context, _cut, _picture, corner =>
            {
                var across = (corner.x - place.xMin) / place.width;
                return new Vertex
                {
                    position = new Vector3(corner.x, corner.y, Vertex.nearZ),
                    tint = Color.white,
                    uv = new Vector2(OnTheRight ? 1f - across : across, 1f - (corner.y - place.yMin) / place.height),
                };
            });
        }

        private void Cut()
        {
            _cut.Clear();
            for (var i = 0; i < _corners.Count; i++)
            {
                var from = _corners[i];
                var to = _corners[(i + 1) % _corners.Count];
                var before = Inside(from);
                var after = Inside(to);
                if (before >= 0f) _cut.Add(from);
                if (before >= 0f != after >= 0f) _cut.Add(Vector2.Lerp(from, to, before / (before - after)));
            }
        }

        private float Inside(Vector2 point) => (EdgeAt(point.y) - point.x) * (OnTheRight ? -1f : 1f);

        private float EdgeAt(float y) => layout.width * 0.5f + (0.5f * layout.height - y) * SlantPerHeight;

        private static void Fill(
            MeshGenerationContext context, List<Vector2> corners, Texture2D picture, System.Func<Vector2, Vertex> vertexAt)
        {
            if (corners.Count < 3) return;

            // Turned the same way round for both halves, or one would not be drawn.
            var turn = 0f;
            for (var i = 0; i < corners.Count; i++)
            {
                var next = corners[(i + 1) % corners.Count];
                turn += corners[i].x * next.y - next.x * corners[i].y;
            }

            var mesh = context.Allocate(corners.Count, (corners.Count - 2) * 3, picture);
            foreach (var corner in corners) mesh.SetNextVertex(vertexAt(corner));
            for (var i = 1; i < corners.Count - 1; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(turn > 0f ? i : i + 1));
                mesh.SetNextIndex((ushort)(turn > 0f ? i + 1 : i));
            }
        }
    }
}
