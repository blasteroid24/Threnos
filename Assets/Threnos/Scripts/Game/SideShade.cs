using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Darkness that comes in from the left and is gone at the right, so words can be read over the arena.</summary>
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

        private void Draw(MeshGenerationContext context)
        {
            var size = layout.size;
            var clear = _shade;
            clear.a = 0f;
            _vertices[0] = Corner(0f, 0f, _shade);
            _vertices[1] = Corner(size.x, 0f, clear);
            _vertices[2] = Corner(0f, size.y, _shade);
            _vertices[3] = Corner(size.x, size.y, clear);
            var mesh = context.Allocate(_vertices.Length, Corners.Length);
            mesh.SetAllVertices(_vertices);
            mesh.SetAllIndices(Corners);
        }

        private static Vertex Corner(float x, float y, Color color) =>
            new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = color };
    }
}
