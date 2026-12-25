using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Threnos.Game
{
    /// <summary>
    /// Rings of current that run outward along the floor. Like <see cref="Arcs"/> they are jagged, share one mesh and one draw, and
    /// only ever fade.
    /// </summary>
    internal sealed class ArcRings
    {
        private const int PoolSize = 5;
        private const int Pieces = 40;
        private const int Joints = Pieces + 1;
        private const int Corners = Joints * 2;
        private const int TicksPerShape = 4;

        /// <summary>How far a joint leaves the circle, as a share of its radius.</summary>
        private const float Jag = 0.045f;

        /// <summary>The shader fades a line toward its end, and a ring has none.</summary>
        private const float Middle = 0.5f;
        private const float Height = 0.035f;

        private readonly Ring[] _rings = new Ring[PoolSize];
        private readonly float[] _jags = new float[PoolSize * Pieces];
        private readonly Vector3[] _places = new Vector3[PoolSize * Corners];
        private readonly Vector3[] _ways = new Vector3[PoolSize * Corners];
        private readonly Vector3[] _shapes = new Vector3[PoolSize * Corners];
        private readonly Color[] _colors = new Color[PoolSize * Corners];
        private readonly Dice _dice = new Dice(77041);
        private readonly Color _color;
        private readonly Mesh _mesh;
        private readonly MeshRenderer _renderer;
        private int _next;

        public ArcRings(Transform parent, Material material, Color color)
        {
            _color = color;
            var body = new GameObject("Arc rings") { layer = parent.gameObject.layer };
            body.transform.SetParent(parent, false);
            _mesh = new Mesh { name = "Arc rings" };
            _mesh.MarkDynamic();

            var triangles = new int[PoolSize * Pieces * 6];
            for (var i = 0; i < PoolSize * Pieces; i++)
            {
                var corner = (i / Pieces * Joints + i % Pieces) * 2;
                var first = i * 6;
                triangles[first] = corner;
                triangles[first + 1] = corner + 1;
                triangles[first + 2] = corner + 3;
                triangles[first + 3] = corner;
                triangles[first + 4] = corner + 3;
                triangles[first + 5] = corner + 2;
            }

            _mesh.vertices = _places;
            _mesh.triangles = triangles;
            // Its places are already in the world, wherever the fighter is.
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100f);
            body.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = body.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
        }

        /// <summary>How many can be seen now.</summary>
        internal int Count
        {
            get
            {
                var count = 0;
                foreach (var ring in _rings)
                    if (ring.TicksLeft > 0) count++;
                return count;
            }
        }

        public void Clear()
        {
            for (var i = 0; i < PoolSize; i++) _rings[i].TicksLeft = 0;
            _renderer.enabled = false;
        }

        /// <param name="from">Its radius at first, in meters.</param>
        /// <param name="to">Its radius at the end.</param>
        /// <param name="width">In meters, with its glow.</param>
        public void Spread(Vector3 middle, float from, float to, float width, int life)
        {
            _rings[_next] = new Ring
            {
                Middle = new Vector3(middle.x, Height, middle.z), From = from, To = to, Width = width, Life = life, TicksLeft = life,
            };
            Shape(_next);
            _next = (_next + 1) % PoolSize;
        }

        public void Tick()
        {
            for (var i = 0; i < PoolSize; i++)
            {
                ref var ring = ref _rings[i];
                if (ring.TicksLeft == 0) continue;

                ring.TicksLeft--;
                if (ring.TicksLeft > 0 && (ring.Life - ring.TicksLeft) % TicksPerShape == 0) Shape(i);
            }
        }

        /// <param name="strength">0 to 1.</param>
        public void Upload(float strength)
        {
            var any = false;
            for (var i = 0; i < PoolSize; i++)
            {
                ref var ring = ref _rings[i];
                if (ring.TicksLeft == 0)
                {
                    Array.Clear(_places, i * Corners, Corners);
                    continue;
                }

                any = true;
                var left = ring.TicksLeft / (float)ring.Life;
                // Off with a jerk, and slower the farther it is.
                var radius = Mathf.Lerp(ring.To, ring.From, left * left);
                var color = _color;
                color.a = left * strength;
                for (var j = 0; j < Joints; j++)
                {
                    var angle = 2f * Mathf.PI * (j % Pieces) / Pieces;
                    var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    var place = ring.Middle + outward * (radius * (1f + _jags[i * Pieces + j % Pieces]));
                    var way = new Vector3(-outward.z, 0f, outward.x);
                    for (var side = 0; side < 2; side++)
                    {
                        var corner = (i * Joints + j) * 2 + side;
                        _places[corner] = place;
                        _ways[corner] = way;
                        _shapes[corner] = new Vector3(side * 2f - 1f, Middle, ring.Width * left / 2f);
                        _colors[corner] = color;
                    }
                }
            }

            if (_renderer.enabled != any) _renderer.enabled = any;
            if (!any) return;

            _mesh.SetVertices(_places, 0, _places.Length, MeshUpdateFlags.DontRecalculateBounds);
            _mesh.SetNormals(_ways);
            _mesh.SetUVs(0, _shapes);
            _mesh.SetColors(_colors);
        }

        public void Dispose()
        {
            if (Application.isPlaying) Object.Destroy(_mesh);
            else Object.DestroyImmediate(_mesh);
        }

        private void Shape(int ring)
        {
            for (var i = 0; i < Pieces; i++) _jags[ring * Pieces + i] = (_dice.Roll() * 2f - 1f) * Jag;
        }

        private struct Ring
        {
            public Vector3 Middle;
            public float From;
            public float To;
            public float Width;
            public int Life;
            public int TicksLeft;
        }
    }
}
