using UnityEngine;
using UnityEngine.Rendering;

namespace Threnos.Game
{
    /// <summary>
    /// Tongues of fire and the glow around them. They fly, slow down, rise and burn out, one step for each combat tick. All of
    /// them share one mesh, so they are one draw and allocate nothing. The shader turns them to the camera.
    /// </summary>
    internal sealed class Flames
    {
        public const int PoolSize = 192;
        private const int Corners = 4;

        /// <summary>Meters a tick. Hot air goes up.</summary>
        private const float RisePerTick = 0.0011f;
        private const float KeptPerTick = 0.92f;
        private const float FloorHeight = 0.04f;

        /// <summary>A glow on the floor lies just above it, or the two would flicker.</summary>
        private const float GlowHeight = 0.02f;
        private const float FarthestEdge = 100f;

        private static readonly Vector2[] CornerPlaces =
        {
            new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f),
        };

        private readonly Flame[] _flames = new Flame[PoolSize];
        private readonly Vector3[] _places = new Vector3[PoolSize * Corners];
        private readonly Vector3[] _ways = new Vector3[PoolSize * Corners];
        private readonly Vector4[] _shapes = new Vector4[PoolSize * Corners];
        private readonly Vector4[] _states = new Vector4[PoolSize * Corners];
        private readonly Mesh _mesh;
        private readonly Material _material;
        private uint _dice = 88172645;
        private int _next;

        public Flames(Material material)
        {
            _material = material;
            _mesh = new Mesh { name = "Flames" };
            _mesh.MarkDynamic();
            var triangles = new int[PoolSize * 6];
            for (var i = 0; i < PoolSize; i++)
            {
                var corner = i * Corners;
                var first = i * 6;
                triangles[first] = corner;
                triangles[first + 1] = corner + 1;
                triangles[first + 2] = corner + 2;
                triangles[first + 3] = corner;
                triangles[first + 4] = corner + 2;
                triangles[first + 5] = corner + 3;
            }

            Upload();
            _mesh.triangles = triangles;
            // They can be anywhere in the arena, and measuring them each tick would cost more than drawing them.
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * FarthestEdge);
        }

        private enum Kind
        {
            Tongue,
            Glow,
            FloorGlow,
        }

        /// <summary>How many of them burn now.</summary>
        public int Count { get; private set; }

        public void Clear()
        {
            for (var i = 0; i < PoolSize; i++) _flames[i].TicksLeft = 0;
            Count = 0;
        }

        /// <param name="way">Meters a tick at the start.</param>
        /// <param name="scatter">Meters a tick that each one goes its own way.</param>
        /// <param name="size">Half its width when it starts, in meters, and when it is gone.</param>
        public void Blow(Vector3 from, Vector3 way, float scatter, Vector2 size, int life)
        {
            var aside = new Vector3(Roll() * 2f - 1f, Roll() * 2f - 1f, Roll() * 2f - 1f) * scatter;
            // No two are the same, or a stream looks like a row of beads.
            var share = 0.75f + 0.5f * Roll();
            Add(Kind.Tongue, from, way + aside, size * share, Mathf.Max(2, Mathf.RoundToInt(life * share)), 1f);
        }

        /// <param name="strength">1 is a bright one.</param>
        public void Glow(Vector3 place, float size, float strength, int life) =>
            Add(Kind.Glow, place, Vector3.zero, new Vector2(size, size), life, strength);

        /// <summary>The light it throws on the floor below.</summary>
        public void LightFloor(Vector3 place, float size, float strength, int life)
        {
            place.y = GlowHeight;
            Add(Kind.FloorGlow, place, Vector3.zero, new Vector2(size, size), life, strength);
        }

        public void Tick()
        {
            for (var i = 0; i < PoolSize; i++)
            {
                ref var flame = ref _flames[i];
                if (flame.TicksLeft == 0) continue;

                flame.TicksLeft--;
                if (flame.Kind != Kind.Tongue) continue;

                flame.Way *= KeptPerTick;
                flame.Way.y += RisePerTick;
                flame.Place += flame.Way;
                if (flame.Place.y < FloorHeight) flame.Place.y = FloorHeight;
            }
        }

        /// <summary>Call once per tick, after everything new was added.</summary>
        public void Upload()
        {
            Count = 0;
            for (var i = 0; i < PoolSize; i++)
            {
                ref var flame = ref _flames[i];
                var burns = flame.TicksLeft > 0;
                if (burns) Count++;
                var age = burns ? 1f - flame.TicksLeft / (float)flame.Life : 1f;
                var size = burns ? Mathf.Lerp(flame.Size.x, flame.Size.y, age) : 0f;
                // A glow fades out, a tongue is eaten away.
                var strength = flame.Kind == Kind.Tongue ? flame.Strength : flame.Strength * (1f - age) * (1f - age);
                var state = new Vector4(age, flame.Seed, strength, (float)flame.Kind);
                for (var j = 0; j < Corners; j++)
                {
                    var corner = i * Corners + j;
                    _places[corner] = flame.Place;
                    _ways[corner] = flame.Way;
                    _shapes[corner] = new Vector4(CornerPlaces[j].x, CornerPlaces[j].y, size, flame.Turn);
                    _states[corner] = state;
                }
            }

            const MeshUpdateFlags Quietly = MeshUpdateFlags.DontRecalculateBounds;
            _mesh.SetVertices(_places, 0, _places.Length, Quietly);
            _mesh.SetNormals(_ways, 0, _ways.Length, Quietly);
            _mesh.SetUVs(0, _shapes, 0, _shapes.Length, Quietly);
            _mesh.SetUVs(1, _states, 0, _states.Length, Quietly);
        }

        /// <summary>Call once per rendered frame.</summary>
        public void Draw(int layer)
        {
            if (Count == 0) return;

            var look = new RenderParams(_material)
            {
                layer = layer, worldBounds = _mesh.bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
            };
            Graphics.RenderMesh(look, _mesh, 0, Matrix4x4.identity);
        }

        public void Dispose() => Object.Destroy(_mesh);

        /// <summary>A small generator of its own, so fire looks the same in every run and disturbs no other dice.</summary>
        /// <returns>From 0 to 1.</returns>
        public float Roll()
        {
            _dice ^= _dice << 13;
            _dice ^= _dice >> 17;
            _dice ^= _dice << 5;
            return (_dice & 0xFFFF) / 65535f;
        }

        private void Add(Kind kind, Vector3 place, Vector3 way, Vector2 size, int life, float strength)
        {
            ref var flame = ref _flames[_next];
            _next = (_next + 1) % PoolSize;
            flame.Kind = kind;
            flame.Place = place;
            flame.Way = way;
            flame.Size = size;
            flame.Turn = Mathf.PI * (0.5f + 0.5f * (Roll() - 0.5f));
            flame.Seed = Roll();
            flame.Strength = strength;
            flame.Life = life;
            flame.TicksLeft = life;
        }

        private struct Flame
        {
            public Kind Kind;
            public Vector3 Place;
            public Vector3 Way;
            public Vector2 Size;
            public float Turn;
            public float Seed;
            public float Strength;
            public int Life;
            public int TicksLeft;
        }
    }
}
