using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Threnos.Game
{
    /// <summary>A chain of single iron links between two points, all drawn in one call. The links are counted from the far end,
    /// so they run into the hand when the chain gets shorter.</summary>
    [Serializable]
    internal sealed class ChainLinks
    {
        /// <summary>Enough for a chain across half the arena, or for one that goes twice around somebody.</summary>
        public const int Most = 88;

        /// <summary>The mesh stands upright.</summary>
        private static readonly Quaternion AlongTheChain = Quaternion.Euler(90f, 0f, 0f);

        [SerializeField] private Mesh _link;
        [SerializeField, Tooltip("Needs GPU instancing.")] private Material _iron;
        [SerializeField, Tooltip("Meters of chain for each link. Less than a link's length, because they hook into each other.")]
        private float _pitch;

        private readonly Matrix4x4[] _links = new Matrix4x4[Most];
        private readonly Matrix4x4[] _before = new Matrix4x4[Most];
        private readonly Matrix4x4[] _between = new Matrix4x4[Most];
        private int _countBefore;

        /// <summary>How many links are out now.</summary>
        public int Count { get; private set; }

        public Vector3 PlaceOf(int link) => _links[link].GetPosition();

        /// <summary>Where between the last two ticks it is drawn, like the hand that holds it. 1 is the last one.</summary>
        public float Share { private get; set; } = 1f;

        public void Clear() => Count = 0;

        public void Lay(in ChainPath way)
        {
            _countBefore = Count;
            Array.Copy(_links, _before, Count);
            Count = Mathf.Min(Most, Mathf.FloorToInt(way.Length / _pitch));
            for (var i = 0; i < Count; i++)
            {
                var place = way.At((i + 0.5f) * _pitch);
                var next = way.At((i + 1.5f) * _pitch);
                var last = way.At(Mathf.Max(0f, (i - 0.5f) * _pitch));
                var turn = Quaternion.LookRotation(next - last, Vector3.up);
                // Every second link stands on edge.
                if ((i & 1) != 0) turn *= Quaternion.Euler(0f, 0f, 90f);
                turn *= AlongTheChain;
                _links[i] = Matrix4x4.TRS(place, turn, Vector3.one);
            }
        }

        /// <summary>Call once per rendered frame.</summary>
        public void Draw(int layer)
        {
            if (Count == 0) return;

            var bounds = new Bounds(PlaceOf(0), Vector3.zero);
            bounds.Encapsulate(PlaceOf(Count - 1));
            // Room for whoever it goes around.
            bounds.Expand(1.5f);
            var look = new RenderParams(_iron)
            {
                layer = layer, worldBounds = bounds, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true,
            };
            Graphics.RenderMeshInstanced(look, _link, 0, Share < 1f ? Between() : _links, Count);
        }

        private Matrix4x4[] Between()
        {
            for (var i = 0; i < Count; i++)
            {
                _between[i] = _links[i];
                if (i >= _countBefore) continue;

                // So little turns in one tick that the links keep their shape.
                for (var column = 0; column < 4; column++)
                    _between[i].SetColumn(column, Vector4.Lerp(_before[i].GetColumn(column), _links[i].GetColumn(column), Share));
            }

            return _between;
        }
    }
}
