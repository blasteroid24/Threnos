using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Cracks in the floor around a blow, flat on it. They run outward in a few ticks. The light in them swells once and is gone
    /// after half a second; the cracks themselves fade later. All of them are one draw.
    /// </summary>
    internal sealed class FloorCracks
    {
        private const int PoolSize = 12;
        private const int Corners = 4;

        /// <summary>Four pictures, in a square.</summary>
        private const int PicturesPerRow = 2;

        /// <summary>In meters, under the soft shadow of a fighter.</summary>
        private const float Height = 0.006f;
        private const float RunTicks = 7f;
        private const float LightRises = 5f;
        internal const float LightTicks = 30f;
        private const float FadeShare = 0.45f;
        private static readonly ushort[] Quad = { 0, 1, 2, 0, 2, 3 };

        private readonly Crack[] _cracks = new Crack[PoolSize];
        private readonly WorldMesh _mesh;
        private readonly Dice _dice = new Dice(52021);
        private int _next;

        public FloorCracks(Transform parent, Material material) =>
            _mesh = new WorldMesh(parent, "Floor cracks", material, PoolSize * Corners, PoolSize * Quad.Length);

        internal int Count
        {
            get
            {
                var count = 0;
                foreach (var crack in _cracks)
                    if (crack.Age < crack.Life) count++;
                return count;
            }
        }

        public void Clear()
        {
            for (var i = 0; i < PoolSize; i++) _cracks[i].Life = 0f;
            _mesh.Hide();
        }

        /// <param name="size">Meters across.</param>
        /// <param name="light">0 to 1.</param>
        public void Open(Vector3 at, float size, int life, float light = 1f)
        {
            ref var crack = ref _cracks[_next];
            crack.Place = new Vector3(at.x, Height, at.z);
            crack.Side = Quaternion.Euler(0f, _dice.Roll() * 360f, 0f) * Vector3.right * (size / 2f);
            crack.Picture = _next % (PicturesPerRow * PicturesPerRow);
            crack.Life = life;
            crack.Light = light;
            crack.Age = 0f;
            _next = (_next + 1) % PoolSize;
        }

        /// <param name="pace">How much of a tick passes.</param>
        public void Tick(float pace)
        {
            for (var i = 0; i < PoolSize; i++)
                if (_cracks[i].Age < _cracks[i].Life) _cracks[i].Age += pace;
        }

        /// <param name="lightShare">How strong the light may be, 0 to 1.</param>
        public void Upload(float lightShare)
        {
            _mesh.Clear();
            for (var i = 0; i < PoolSize; i++)
            {
                ref var crack = ref _cracks[i];
                if (crack.Age >= crack.Life) continue;

                var color = new Color(
                    Mathf.Clamp01((crack.Life - crack.Age) / (crack.Life * FadeShare)), LightAt(crack.Age) * crack.Light * lightShare,
                    0.25f + 0.75f * Mathf.Clamp01(crack.Age / RunTicks));
                var ahead = new Vector3(-crack.Side.z, 0f, crack.Side.x);
                var corner = new Vector2(crack.Picture % PicturesPerRow, crack.Picture / PicturesPerRow) / PicturesPerRow;
                var first = _mesh.VertexCount;
                Add(crack.Place - crack.Side - ahead, color, corner);
                Add(crack.Place - crack.Side + ahead, color, corner + new Vector2(0f, 1f / PicturesPerRow));
                Add(crack.Place + crack.Side + ahead, color, corner + new Vector2(1f, 1f) / PicturesPerRow);
                Add(crack.Place + crack.Side - ahead, color, corner + new Vector2(1f / PicturesPerRow, 0f));
                _mesh.AddTriangles(Quad, first);
            }

            _mesh.Upload();
        }

        /// <summary>Up once, then only down.</summary>
        internal static float LightAt(float age) => age < LightRises
            ? Mathf.SmoothStep(0.3f, 1f, age / LightRises)
            : Mathf.SmoothStep(1f, 0f, (age - LightRises) / (LightTicks - LightRises));

        public void Dispose() => _mesh.Dispose();

        private void Add(Vector3 place, Color color, Vector2 uv) => _mesh.AddVertex(place, Vector3.up, color, uv);

        private struct Crack
        {
            public Vector3 Place;
            public Vector3 Side;
            public float Life;
            public float Age;
            public float Light;
            public int Picture;
        }
    }
}
