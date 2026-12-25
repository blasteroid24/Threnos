using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Threnos.Game
{
    /// <summary>
    /// One mesh for many things that move by themselves, filled again on every combat tick: one draw, and nothing is allocated.
    /// Its corners are places in the world, whatever it hangs on, so its shader must take them as they are.
    /// </summary>
    internal sealed class WorldMesh
    {
        private const MeshUpdateFlags Unchecked =
            MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontResetBoneBounds;

        private readonly Vertex[] _vertices;
        private readonly ushort[] _indices;
        private readonly Mesh _mesh;
        private readonly MeshRenderer _renderer;

        public WorldMesh(
            Transform parent, string name, Material material, int mostVertices, int mostIndices, bool castsShadow = false)
        {
            _vertices = new Vertex[mostVertices];
            _indices = new ushort[mostIndices];
            _mesh = new Mesh { name = name };
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(
                mostVertices,
                new VertexAttributeDescriptor(VertexAttribute.Position),
                new VertexAttributeDescriptor(VertexAttribute.Normal),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            _mesh.SetIndexBufferParams(mostIndices, IndexFormat.UInt16);
            _mesh.subMeshCount = 1;
            // They can be anywhere in the arena, and measuring them would cost more than drawing them.
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100f);

            var body = new GameObject(name) { layer = parent.gameObject.layer };
            body.transform.SetParent(parent, false);
            body.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = body.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = material;
            _renderer.shadowCastingMode = castsShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            _renderer.receiveShadows = castsShadow;
            _renderer.enabled = false;
        }

        public int VertexCount { get; private set; }
        public int IndexCount { get; private set; }

        /// <summary>Starts over. What was uploaded stays in the picture until the next <see cref="Upload"/>.</summary>
        public void Clear()
        {
            VertexCount = 0;
            IndexCount = 0;
        }

        public void Hide()
        {
            Clear();
            _renderer.enabled = false;
        }

        public bool HasRoomFor(int vertices, int indices) =>
            VertexCount + vertices <= _vertices.Length && IndexCount + indices <= _indices.Length;

        public void AddVertex(Vector3 place, Vector3 normal, Color32 color, Vector2 uv)
        {
            ref var vertex = ref _vertices[VertexCount++];
            vertex.Place = place;
            vertex.Normal = normal;
            vertex.Color = color;
            vertex.Uv = uv;
        }

        /// <param name="first">What <see cref="VertexCount"/> was before the corners of this thing were added.</param>
        public void AddTriangles(ushort[] triangles, int first)
        {
            for (var i = 0; i < triangles.Length; i++) _indices[IndexCount++] = (ushort)(first + triangles[i]);
        }

        public void Upload()
        {
            var any = IndexCount > 0;
            if (_renderer.enabled != any) _renderer.enabled = any;
            if (!any) return;

            _mesh.SetVertexBufferData(_vertices, 0, 0, VertexCount, 0, Unchecked);
            _mesh.SetIndexBufferData(_indices, 0, 0, IndexCount, Unchecked);
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, IndexCount), Unchecked);
        }

        public void Dispose()
        {
            if (Application.isPlaying) Object.Destroy(_mesh);
            else Object.DestroyImmediate(_mesh);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            public Vector3 Place;
            public Vector3 Normal;
            public Color32 Color;
            public Vector2 Uv;
        }
    }
}
