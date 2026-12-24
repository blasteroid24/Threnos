using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>A color that is full at one side and gone at the other. Dark, it lets words be read over the arena.</summary>
    [UxmlElement]
    internal sealed partial class SideShade : VisualElement
    {
        private static readonly CustomStyleProperty<Color> ShadeColor = new CustomStyleProperty<Color>("--shade");
        private static readonly ushort[] Corners = { 0, 1, 2, 2, 1, 3 };

        private readonly Vertex[] _vertices = new Vertex[4];
        private Color _shade;

        public SideShade()
        {
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ =>
            {
                customStyle.TryGetValue(ShadeColor, out _shade);
                MarkDirtyRepaint();
            });
        }

        /// <summary>Full at the bottom and gone at the top, instead of from left to right.</summary>
        [UxmlAttribute]
        public bool FromBelow { get; set; }

        private void Draw(MeshGenerationContext context)
        {
            var size = layout.size;
            var clear = _shade;
            clear.a = 0f;
            _vertices[0] = Corner(0f, 0f, FromBelow ? clear : _shade);
            _vertices[1] = Corner(size.x, 0f, clear);
            _vertices[2] = Corner(0f, size.y, _shade);
            _vertices[3] = Corner(size.x, size.y, FromBelow ? _shade : clear);
            var mesh = context.Allocate(_vertices.Length, Corners.Length);
            mesh.SetAllVertices(_vertices);
            mesh.SetAllIndices(Corners);
        }

        private static Vertex Corner(float x, float y, Color color) =>
            new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = color };
    }
}
