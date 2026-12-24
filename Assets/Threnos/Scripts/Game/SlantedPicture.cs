using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>A small picture with slanted sides and an edge that shows whether it is the chosen one.</summary>
    internal sealed class SlantedPicture : VisualElement
    {
        private const float SlantPerHeight = 0.18f;

        private static readonly CustomStyleProperty<Color> EdgeColor = new CustomStyleProperty<Color>("--plate-edge");
        private static readonly CustomStyleProperty<float> EdgeWidth = new CustomStyleProperty<float>("--plate-line");
        private static readonly CustomStyleProperty<Color> TintColor = new CustomStyleProperty<Color>("--picture-tint");
        private static readonly ushort[] Corners = { 0, 1, 2, 2, 1, 3 };

        private readonly Texture2D _picture;
        private readonly Vertex[] _vertices = new Vertex[4];
        private Color _edge;
        private Color _tint = Color.white;
        private float _width;

        public SlantedPicture(Texture2D picture)
        {
            _picture = picture;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ =>
            {
                customStyle.TryGetValue(EdgeColor, out _edge);
                customStyle.TryGetValue(EdgeWidth, out _width);
                customStyle.TryGetValue(TintColor, out _tint);
                MarkDirtyRepaint();
            });
        }

        private void Draw(MeshGenerationContext context)
        {
            var size = layout.size;
            var slant = size.y * SlantPerHeight;

            // The part of the picture that has the shape of the box, from its middle.
            var shape = size.x / size.y / ((float)_picture.width / _picture.height);
            var part = new Vector2(Mathf.Min(1f, shape), Mathf.Min(1f, 1f / shape));
            _vertices[0] = Corner(slant, 0f, size, part);
            _vertices[1] = Corner(size.x, 0f, size, part);
            _vertices[2] = Corner(0f, size.y, size, part);
            _vertices[3] = Corner(size.x - slant, size.y, size, part);
            var mesh = context.Allocate(_vertices.Length, Corners.Length, _picture);
            mesh.SetAllVertices(_vertices);
            mesh.SetAllIndices(Corners);

            var painter = context.painter2D;
            painter.strokeColor = _edge;
            painter.lineWidth = _width;
            painter.BeginPath();
            painter.MoveTo(_vertices[0].position);
            painter.LineTo(_vertices[1].position);
            painter.LineTo(_vertices[3].position);
            painter.LineTo(_vertices[2].position);
            painter.ClosePath();
            painter.Stroke();
        }

        private Vertex Corner(float x, float y, Vector2 size, Vector2 part) => new Vertex
        {
            position = new Vector3(x, y, Vertex.nearZ),
            tint = _tint,
            uv = new Vector2(0.5f + (x / size.x - 0.5f) * part.x, 0.5f - (y / size.y - 0.5f) * part.y),
        };
    }
}
