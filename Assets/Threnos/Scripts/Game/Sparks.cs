using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Splinters of glowing metal that fly off a hit, slow down in the air, fall and bounce once or twice. All of them share
    /// one mesh that is filled again each frame, so they are one draw and allocate nothing.
    /// </summary>
    internal sealed class Sparks
    {
        private const int PoolSize = 192;
        private const int Corners = 4;
        private const float TickSeconds = 1f / Combat.CombatClock.TicksPerSecond;
        private const float Gravity = 13f;
        private const float KeptPerTick = 0.95f;
        private const float KeptPerBounce = 0.45f;
        private const float FloorHeight = 0.015f;
        private const float ShutterSeconds = 0.028f;
        private const float ShortestStreak = 0.03f;
        private const float Thinnest = 0.012f;
        private const float Thickest = 0.026f;
        private const int ShortestLife = 12;
        private const int LongestLife = 38;
        private const float SlowestShare = 0.25f;

        /// <summary>Of its life: until then a splinter is white-hot, and from the second one on it goes dark.</summary>
        private const float WhiteUntil = 0.22f;
        private const float DarkFrom = 0.6f;
        private const float DarkShare = 0.35f;

        private static readonly Color White = new Color(1f, 0.97f, 0.88f);

        private readonly Spark[] _sparks = new Spark[PoolSize];
        private readonly Vector3[] _places = new Vector3[PoolSize * Corners];
        private readonly Color32[] _colors = new Color32[PoolSize * Corners];
        private readonly Mesh _mesh;
        private readonly MeshRenderer _renderer;
        private uint _dice = 2463534242;
        private int _next;

        public Sparks(Transform parent, Material material)
        {
            var body = new GameObject("Sparks");
            body.transform.SetParent(parent, false);
            body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            _mesh = new Mesh { name = "Sparks" };
            _mesh.MarkDynamic();

            var uvs = new Vector2[PoolSize * Corners];
            var triangles = new int[PoolSize * 6];
            for (var i = 0; i < PoolSize; i++)
            {
                var corner = i * Corners;
                uvs[corner] = new Vector2(0f, 0f);
                uvs[corner + 1] = new Vector2(0f, 1f);
                uvs[corner + 2] = new Vector2(1f, 1f);
                uvs[corner + 3] = new Vector2(1f, 0f);
                var first = i * 6;
                triangles[first] = corner;
                triangles[first + 1] = corner + 1;
                triangles[first + 2] = corner + 2;
                triangles[first + 3] = corner;
                triangles[first + 4] = corner + 2;
                triangles[first + 5] = corner + 3;
            }

            _mesh.vertices = _places;
            _mesh.uv = uvs;
            _mesh.triangles = triangles;
            // They can be anywhere in the arena, and measuring them each frame would cost more than drawing them.
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100f);

            body.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = body.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = material;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
        }

        public void Clear()
        {
            for (var i = 0; i < PoolSize; i++) _sparks[i].TicksLeft = 0;
            _renderer.enabled = false;
        }

        /// <param name="way">Where most of them go. Its length does not matter.</param>
        /// <param name="spread">0 sends all of them the same way, 1 nearly everywhere.</param>
        /// <param name="speed">Of the fastest one, in meters a second.</param>
        public void Throw(Vector3 from, Vector3 way, float spread, int count, float speed, Color color)
        {
            way = way.normalized;
            for (var i = 0; i < count; i++)
            {
                ref var spark = ref _sparks[_next];
                _next = (_next + 1) % PoolSize;
                var aside = new Vector3(Roll() * 2f - 1f, Roll() * 2f - 1f, Roll() * 2f - 1f);
                var share = Roll();
                spark.Place = from;
                spark.Velocity = (way + aside * spread).normalized * (speed * Mathf.Lerp(SlowestShare, 1f, share * share));
                spark.Color = color;
                spark.Width = Mathf.Lerp(Thinnest, Thickest, Roll());
                spark.Life = Mathf.RoundToInt(Mathf.Lerp(ShortestLife, LongestLife, Roll()));
                spark.TicksLeft = spark.Life;
            }
        }

        public void Tick()
        {
            for (var i = 0; i < PoolSize; i++)
            {
                ref var spark = ref _sparks[i];
                if (spark.TicksLeft == 0) continue;

                spark.TicksLeft--;
                spark.Velocity *= KeptPerTick;
                spark.Velocity.y -= Gravity * TickSeconds;
                spark.Place += spark.Velocity * TickSeconds;
                if (spark.Place.y >= FloorHeight || spark.Velocity.y >= 0f) continue;

                spark.Place.y = FloorHeight;
                spark.Velocity *= KeptPerBounce;
                spark.Velocity.y = -spark.Velocity.y;
            }
        }

        /// <summary>Turns every streak to the camera. Call once per rendered frame.</summary>
        public void Draw(Camera camera)
        {
            var eye = camera.transform.position;
            var flies = false;
            for (var i = 0; i < PoolSize; i++)
            {
                ref var spark = ref _sparks[i];
                var corner = i * Corners;
                if (spark.TicksLeft == 0)
                {
                    for (var j = 0; j < Corners; j++) _places[corner + j] = Vector3.zero;
                    continue;
                }

                flies = true;
                var streak = spark.Velocity * ShutterSeconds;
                if (streak.sqrMagnitude < ShortestStreak * ShortestStreak) streak = streak.normalized * ShortestStreak;
                var tail = spark.Place - streak;
                var across = Vector3.Cross(streak, eye - spark.Place).normalized * (spark.Width * 0.5f);
                _places[corner] = tail - across;
                _places[corner + 1] = tail + across;
                _places[corner + 2] = spark.Place + across;
                _places[corner + 3] = spark.Place - across;
                Color32 color = ColorOf(spark);
                for (var j = 0; j < Corners; j++) _colors[corner + j] = color;
            }

            if (_renderer.enabled != flies) _renderer.enabled = flies;
            if (!flies) return;

            _mesh.SetVertices(
                _places, 0, _places.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            _mesh.SetColors(_colors);
        }

        public void Dispose() => Object.Destroy(_mesh);

        /// <summary>White-hot, then the color of the hit, then a dying ember.</summary>
        private static Color ColorOf(in Spark spark)
        {
            var age = 1f - spark.TicksLeft / (float)spark.Life;
            var color = Color.Lerp(White, spark.Color, age / WhiteUntil);
            var cooled = Mathf.InverseLerp(DarkFrom, 1f, age);
            color = Color.Lerp(color, spark.Color * DarkShare, cooled);
            color.a = 1f - cooled * cooled;
            return color;
        }

        /// <summary>A small generator of its own, so sparks look the same in every run and disturb no other dice.</summary>
        private float Roll()
        {
            _dice ^= _dice << 13;
            _dice ^= _dice >> 17;
            _dice ^= _dice << 5;
            return (_dice & 0xFFFF) / 65535f;
        }

        private struct Spark
        {
            public Vector3 Place;
            public Vector3 Velocity;
            public Color Color;
            public float Width;
            public int Life;
            public int TicksLeft;
        }
    }
}
