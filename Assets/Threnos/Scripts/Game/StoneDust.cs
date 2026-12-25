using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Puffs of dust off breaking stone. All of them are one draw, and they move on combat ticks.</summary>
    internal sealed class StoneDust
    {
        private const int PoolSize = 56;
        private const int Corners = 4;
        private const float TickSeconds = 1f / Combat.CombatClock.TicksPerSecond;

        /// <summary>The air stops a puff soon.</summary>
        private const float KeptPerTick = 0.93f;
        private const float RingHeight = 0.14f;
        private static readonly ushort[] Quad = { 0, 1, 2, 0, 2, 3 };

        private readonly Puff[] _puffs = new Puff[PoolSize];
        private readonly WorldMesh _mesh;
        private readonly Dice _dice = new Dice(733391);
        private int _next;

        public StoneDust(Transform parent, Material material) =>
            _mesh = new WorldMesh(parent, "Stone dust", material, PoolSize * Corners, PoolSize * Quad.Length);

        internal int Count
        {
            get
            {
                var count = 0;
                foreach (var puff in _puffs)
                    if (puff.Left > 0f) count++;
                return count;
            }
        }

        public void Clear()
        {
            for (var i = 0; i < PoolSize; i++) _puffs[i].Left = 0f;
            _mesh.Hide();
        }

        /// <param name="drift">Meters a second at the start.</param>
        /// <param name="size">Meters across when it is gone. It starts smaller.</param>
        /// <param name="thickness">0 to 1.</param>
        public void Blow(Vector3 at, Vector3 drift, float size, int life, float thickness)
        {
            ref var puff = ref _puffs[_next];
            _next = (_next + 1) % PoolSize;
            puff.Place = at;
            puff.Drift = drift;
            puff.Size = size;
            puff.Life = life;
            puff.Left = life;
            puff.Thickness = thickness;
            puff.Seed = _dice.Roll();
        }

        /// <summary>A wave along the floor, away from a blow.</summary>
        public void Ring(Vector3 ground, int count, float speed, float size, int life, float thickness)
        {
            ground.y = RingHeight * size;
            for (var i = 0; i < count; i++)
            {
                var way = Quaternion.Euler(0f, 360f * (i + _dice.Between(-0.3f, 0.3f)) / count, 0f) * Vector3.forward;
                Blow(
                    ground + way * (0.2f * size), way * (speed * _dice.Between(0.7f, 1f)) + Vector3.up * 0.25f,
                    size * _dice.Between(0.8f, 1.15f), Mathf.RoundToInt(life * _dice.Between(0.75f, 1f)), thickness);
            }
        }

        /// <summary>A cloud where something broke.</summary>
        public void Cloud(Vector3 at, Vector3 way, int count, float spread, float size, int life, float thickness)
        {
            for (var i = 0; i < count; i++)
            {
                var aside = _dice.Aside();
                Blow(
                    at + aside * (spread * 0.5f), way * _dice.Between(0.4f, 1f) + aside * (spread * 2.4f),
                    size * _dice.Between(0.7f, 1.2f), Mathf.RoundToInt(life * _dice.Between(0.7f, 1f)), thickness);
            }
        }

        /// <param name="pace">How much of a tick passes: less in slow motion and while a hit freezes the fight.</param>
        public void Tick(float pace)
        {
            var kept = Mathf.Lerp(1f, KeptPerTick, pace);
            for (var i = 0; i < PoolSize; i++)
            {
                ref var puff = ref _puffs[i];
                if (puff.Left <= 0f) continue;

                puff.Left -= pace;
                puff.Place += puff.Drift * (TickSeconds * pace);
                puff.Drift *= kept;
            }
        }

        public void Upload()
        {
            _mesh.Clear();
            for (var i = 0; i < PoolSize; i++)
            {
                ref var puff = ref _puffs[i];
                if (puff.Left <= 0f) continue;

                var age = 1f - puff.Left / puff.Life;
                var grown = 1f - (1f - age) * (1f - age);
                var half = puff.Size * Mathf.Lerp(0.35f, 1f, grown) / 2f;
                var color = new Color32(255, 255, 255, (byte)(255f * puff.Thickness * (1f - age) * (1f - age * age)));
                var seed = new Vector2(puff.Seed, 0f);
                var first = _mesh.VertexCount;
                _mesh.AddVertex(puff.Place, new Vector3(-1f, -1f, half), color, seed);
                _mesh.AddVertex(puff.Place, new Vector3(-1f, 1f, half), color, seed);
                _mesh.AddVertex(puff.Place, new Vector3(1f, 1f, half), color, seed);
                _mesh.AddVertex(puff.Place, new Vector3(1f, -1f, half), color, seed);
                _mesh.AddTriangles(Quad, first);
            }

            _mesh.Upload();
        }

        public void Dispose() => _mesh.Dispose();

        private struct Puff
        {
            public Vector3 Place;
            public Vector3 Drift;
            public float Size;
            public float Life;
            public float Left;
            public float Thickness;
            public float Seed;
        }
    }
}
