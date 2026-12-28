using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Threnos.Game
{
    /// <summary>
    /// Thin jagged lines of electricity. All of them share one mesh, so they are one draw and allocate nothing. They jump to
    /// a new shape a few times and only ever fade, because light that blinks fast is bad for some eyes.
    /// </summary>
    internal sealed class Arcs
    {
        private const int UsualPoolSize = 40;

        /// <summary>A power of two, because each line is broken in the middle again and again.</summary>
        private const int Pieces = 8;
        private const int Joints = Pieces + 1;
        private const int Corners = Joints * 2;
        private const int TicksPerShape = 4;

        /// <summary>How far a joint leaves the straight line, as a share of the piece it breaks.</summary>
        private const float Jag = 0.24f;
        private const int ForksPerArc = 1;
        private const float ForkLength = 0.4f;
        private const float ForkBend = 0.7f;
        private const float ForkWidth = 0.55f;

        /// <summary>The shader lets a line vanish toward its end. A part of a longer line stops before that.</summary>
        private const float PartEnd = 0.8f;

        private readonly int _poolSize;
        private readonly Arc[] _arcs;
        private readonly Vector3[] _joints;
        private readonly Vector3[] _places;
        private readonly Vector3[] _ways;
        private readonly Vector3[] _shapes;
        private readonly Color[] _colors;
        private readonly Mesh _mesh;
        private readonly MeshRenderer _renderer;
        private uint _dice = 2463534242;
        private int _next;

        /// <param name="material">Null when it comes later, see <see cref="Material"/>.</param>
        /// <param name="poolSize">How many lines there can be at once. The oldest one gives way.</param>
        public Arcs(Transform parent, Material material, int poolSize = UsualPoolSize)
        {
            _poolSize = poolSize;
            _arcs = new Arc[poolSize];
            _joints = new Vector3[poolSize * Joints];
            _places = new Vector3[poolSize * Corners];
            _ways = new Vector3[poolSize * Corners];
            _shapes = new Vector3[poolSize * Corners];
            _colors = new Color[poolSize * Corners];

            var body = new GameObject("Arcs") { layer = parent.gameObject.layer };
            body.transform.SetParent(parent, false);
            _mesh = new Mesh { name = "Arcs" };
            _mesh.MarkDynamic();

            var triangles = new int[_poolSize * Pieces * 6];
            for (var i = 0; i < _poolSize * Pieces; i++)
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
            // The shader takes the places as they are in the world, so measuring them would be wrong as well as slow.
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100f);

            body.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = body.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
        }

        /// <summary>Everybody who has electricity brings what it is drawn with.</summary>
        public Material Material
        {
            set => _renderer.sharedMaterial = value;
        }

        /// <summary>How many lines can be seen now.</summary>
        internal int Count
        {
            get
            {
                var count = 0;
                foreach (var arc in _arcs)
                    if (arc.TicksLeft > 0) count++;
                return count;
            }
        }

        public void Clear()
        {
            for (var i = 0; i < _poolSize; i++) _arcs[i].TicksLeft = 0;
            _renderer.enabled = false;
        }

        /// <param name="width">In meters, with its glow.</param>
        public void Strike(Vector3 from, Vector3 to, float width, int life, Color color)
        {
            var trunk = Begin(from, to, width, life, color, Jag);
            for (var i = 0; i < ForksPerArc; i++)
            {
                var joint = _joints[trunk * Joints + 2 + (int)(Roll() * (Pieces - 3))];
                var length = Vector3.Distance(from, to) * ForkLength;
                var way = (to - from).normalized + Aside() * ForkBend;
                Begin(joint, joint + way.normalized * length, width * ForkWidth, life * 2 / 3, color, Jag);
            }
        }

        /// <summary>One line without forks, for long ways and for lines made of several parts.</summary>
        /// <param name="jag">How far a joint leaves the straight line, as a share of the piece it breaks.</param>
        /// <param name="isPart">On: it keeps its width and its light to the end, where the next part goes on.</param>
        /// <param name="lowest">No joint goes below this height.</param>
        /// <param name="highest">Or above this one, for lines that lie flat on the floor.</param>
        public void Reach(
            Vector3 from, Vector3 to, float width, int life, Color color, float jag, bool isPart = false,
            float lowest = float.MinValue, float highest = float.MaxValue) =>
            Begin(from, to, width, life, color, jag, isPart, lowest, highest);

        /// <summary>Lines that jump from a blow to all sides, most of them across the way it went.</summary>
        public void Discharge(Vector3 at, Vector3 way, int count, float length, float width, int life, Color color)
        {
            const float AlongTheBlow = 0.25f;
            const float Shortest = 0.5f;

            way = way.normalized;
            for (var i = 0; i < count; i++)
            {
                var outward = Aside();
                outward -= way * (Vector3.Dot(outward, way) * (1f - AlongTheBlow));
                Strike(at, at + outward.normalized * (length * Mathf.Lerp(Shortest, 1f, Roll())), width, life, color);
            }
        }

        public void Tick()
        {
            for (var i = 0; i < _poolSize; i++)
            {
                ref var arc = ref _arcs[i];
                if (arc.TicksLeft == 0) continue;

                arc.TicksLeft--;
                if (arc.TicksLeft > 0 && (arc.Life - arc.TicksLeft) % TicksPerShape == 0) Break(i);
            }
        }

        /// <summary>Call after <see cref="Tick"/> and after new lines.</summary>
        /// <param name="strength">0 to 1.</param>
        public void Upload(float strength)
        {
            var any = false;
            for (var i = 0; i < _poolSize; i++)
            {
                ref var arc = ref _arcs[i];
                if (arc.TicksLeft == 0)
                {
                    Array.Clear(_places, i * Corners, Corners);
                    continue;
                }

                any = true;
                var left = arc.TicksLeft / (float)arc.Life;
                var color = arc.Color;
                color.a = left * strength;
                for (var j = 0; j < Joints; j++)
                {
                    var joint = i * Joints + j;
                    var way = _joints[Mathf.Min(joint + 1, i * Joints + Pieces)] - _joints[Mathf.Max(joint - 1, i * Joints)];
                    // It gets thinner toward its end.
                    var along = j / (float)Pieces;
                    var width = arc.IsPart ? arc.Width : arc.Width * Mathf.Lerp(1f, 0.3f, along);
                    if (arc.IsPart) along *= PartEnd;
                    for (var side = 0; side < 2; side++)
                    {
                        var corner = joint * 2 + side;
                        _places[corner] = _joints[joint];
                        _ways[corner] = way;
                        _shapes[corner] = new Vector3(side * 2f - 1f, along, width / 2f);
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

        public void Dispose() => Object.Destroy(_mesh);

        /// <summary>A small generator of its own, so arcs look the same in every run and disturb no other dice. 0 to 1.</summary>
        public float Roll()
        {
            _dice ^= _dice << 13;
            _dice ^= _dice >> 17;
            _dice ^= _dice << 5;
            return (_dice & 0xFFFF) / 65536f;
        }

        private int Begin(
            Vector3 from, Vector3 to, float width, int life, Color color, float jag, bool isPart = false,
            float lowest = float.MinValue, float highest = float.MaxValue)
        {
            var index = _next;
            _next = (_next + 1) % _poolSize;
            _arcs[index] = new Arc
            {
                Color = color, Width = width, Life = life, TicksLeft = life, Jag = jag, IsPart = isPart, Lowest = lowest, Highest = highest,
            };
            _joints[index * Joints] = from;
            _joints[index * Joints + Pieces] = to;
            Break(index);
            return index;
        }

        /// <summary>Gives a line a new shape between the same two ends.</summary>
        private void Break(int index)
        {
            var first = index * Joints;
            ref var arc = ref _arcs[index];
            for (var step = Pieces; step > 1; step /= 2)
            {
                for (var i = 0; i < Pieces; i += step)
                {
                    var from = _joints[first + i];
                    var to = _joints[first + i + step];
                    var joint = (from + to) / 2f + Aside() * (Vector3.Distance(from, to) * arc.Jag);
                    joint.y = Mathf.Clamp(joint.y, arc.Lowest, arc.Highest);
                    _joints[first + i + step / 2] = joint;
                }
            }
        }

        private Vector3 Aside() => new Vector3(Roll() * 2f - 1f, Roll() * 2f - 1f, Roll() * 2f - 1f);

        private struct Arc
        {
            public Color Color;
            public float Width;
            public float Jag;
            public float Lowest;
            public float Highest;
            public bool IsPart;
            public int Life;
            public int TicksLeft;
        }
    }
}
