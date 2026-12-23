using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Marks the choice most players want: a slanted bar with light that falls from it to the right and fades out.</summary>
    [UxmlElement]
    internal sealed partial class SlantedLight : VisualElement
    {
        private const float SlantPerHeight = 0.24f;
        private const float BarWidth = 10f;

        private static readonly CustomStyleProperty<Color> LightColor = new CustomStyleProperty<Color>("--light");
        private static readonly CustomStyleProperty<Color> BarColor = new CustomStyleProperty<Color>("--bar");
        private static readonly ushort[] Corners = { 0, 1, 2, 2, 1, 3, 4, 5, 6, 6, 5, 7 };

        private readonly Vertex[] _vertices = new Vertex[8];
        private Color _light;
        private Color _bar;

        public SlantedLight()
        {
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ =>
            {
                customStyle.TryGetValue(LightColor, out _light);
                customStyle.TryGetValue(BarColor, out _bar);
                MarkDirtyRepaint();
            });
        }

        private void Draw(MeshGenerationContext context)
        {
            var size = layout.size;
            var slant = size.y * SlantPerHeight;
            var clear = _light;
            clear.a = 0f;
            Fill(0, 0f, size.x - slant, slant, size.y, _light, clear);
            Fill(4, 0f, BarWidth, slant, size.y, _bar, _bar);
            var mesh = context.Allocate(_vertices.Length, Corners.Length);
            mesh.SetAllVertices(_vertices);
            mesh.SetAllIndices(Corners);
        }

        /// <param name="left">Where it begins at the bottom.</param>
        /// <param name="right">Where it ends at the bottom.</param>
        private void Fill(int first, float left, float right, float slant, float height, Color from, Color to)
        {
            _vertices[first] = Corner(left + slant, 0f, from);
            _vertices[first + 1] = Corner(right + slant, 0f, to);
            _vertices[first + 2] = Corner(left, height, from);
            _vertices[first + 3] = Corner(right, height, to);
        }

        private static Vertex Corner(float x, float y, Color color) =>
            new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = color };
    }
}
