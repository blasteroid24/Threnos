using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Threnos.Game
{
    /// <summary>Leaves fading copies of a body behind it when it moves too fast to follow.</summary>
    internal sealed class Afterimages : MonoBehaviour
    {
        private const int PoolSize = 6;
        private const int LifeTicks = 13;
        private const float Strongest = 0.75f;
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private SkinnedMeshRenderer _body;
        [SerializeField, Tooltip("Optional. Parts with a mesh of their own. Those that can be seen are copied with the body.")]
        private SkinnedMeshRenderer[] _parts = Array.Empty<SkinnedMeshRenderer>();
        [SerializeField] private Material _material;

        private readonly Ghost[] _ghosts = new Ghost[PoolSize];
        private MaterialPropertyBlock _properties;
        private Color _color;
        private int _next;
        private Mesh[] _baked;
        private Mesh _nothing;
        private CombineInstance[] _pieces;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _color = _material.GetColor(ColorId);
            if (_parts.Length > 0) PrepareParts();
            // All parts together become one mesh with one material, so a copy is drawn in one go.
            var materials = new Material[_parts.Length > 0 ? 1 : _body.sharedMaterials.Length];
            for (var i = 0; i < materials.Length; i++) materials[i] = _material;
            for (var i = 0; i < PoolSize; i++)
            {
                // At the top of the scene, because the fighter moves on and a ghost must not. Of the fighter's own scene:
                // a new object goes to the active one, and that is the arena, which can be taken away.
                var ghost = new GameObject("Afterimage", typeof(MeshFilter), typeof(MeshRenderer));
                SceneManager.MoveGameObjectToScene(ghost, gameObject.scene);
                _ghosts[i].Shape = new Mesh();
                _ghosts[i].Shape.MarkDynamic();
                _ghosts[i].Filter = ghost.GetComponent<MeshFilter>();
                _ghosts[i].Renderer = ghost.GetComponent<MeshRenderer>();
                _ghosts[i].Renderer.sharedMaterials = materials;
                _ghosts[i].Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _ghosts[i].Renderer.receiveShadows = false;
                _ghosts[i].Renderer.enabled = false;
            }
        }

        private void OnDestroy()
        {
            foreach (var ghost in _ghosts)
            {
                if (ghost.Filter != null) Destroy(ghost.Filter.gameObject);
                if (ghost.Shape != null) Destroy(ghost.Shape);
            }

            if (_baked == null) return;

            foreach (var shape in _baked) Destroy(shape);
            Destroy(_nothing);
        }

        /// <summary>One piece for each material of each part, the body last.</summary>
        private void PrepareParts()
        {
            _nothing = new Mesh();
            _baked = new Mesh[_parts.Length + 1];
            var pieces = 0;
            for (var i = 0; i < _baked.Length; i++)
            {
                _baked[i] = new Mesh();
                _baked[i].MarkDynamic();
                pieces += PartAt(i).sharedMesh.subMeshCount;
            }

            _pieces = new CombineInstance[pieces];
        }

        private SkinnedMeshRenderer PartAt(int index) => index < _parts.Length ? _parts[index] : _body;

        public void Clear()
        {
            for (var i = 0; i < PoolSize; i++)
            {
                _ghosts[i].TicksLeft = 0;
                _ghosts[i].Renderer.enabled = false;
            }
        }

        /// <summary>Fades what is there. Call once per combat tick, before leaving new ones.</summary>
        public void Tick()
        {
            for (var i = 0; i < PoolSize; i++)
            {
                ref var ghost = ref _ghosts[i];
                if (ghost.TicksLeft == 0) continue;

                ghost.TicksLeft--;
                if (ghost.TicksLeft == 0) ghost.Renderer.enabled = false;
                else Paint(ghost);
            }
        }

        /// <summary>Leaves one copy where the body is.</summary>
        public void Leave()
        {
            var shape = Bake();
            Place(shape, transform.position, transform.rotation, LifeTicks);
        }

        /// <summary>Leaves copies along a line the body crossed in one tick, the oldest one faintest.</summary>
        public void LeaveAlong(Vector3 from, Vector3 to, int count)
        {
            var shape = Bake();
            var facing = Quaternion.LookRotation(to - from, Vector3.up);
            for (var i = 0; i < count; i++)
            {
                var share = i / (float)count;
                Place(shape, Vector3.Lerp(from, to, share), facing, Mathf.CeilToInt(LifeTicks * (0.6f + 0.4f * share)));
            }
        }

        private Mesh Bake()
        {
            var shape = _ghosts[_next].Shape;
            if (_parts.Length == 0) _body.BakeMesh(shape, true);
            else BakeParts(shape);
            return shape;
        }

        private void BakeParts(Mesh shape)
        {
            var toBody = _body.transform.worldToLocalMatrix;
            var next = 0;
            for (var i = 0; i < _baked.Length; i++)
            {
                var part = PartAt(i);
                var isSeen = part.enabled && part.gameObject.activeInHierarchy;
                if (isSeen) part.BakeMesh(_baked[i], true);
                var place = toBody * part.transform.localToWorldMatrix;
                for (var piece = 0; piece < part.sharedMesh.subMeshCount; piece++)
                {
                    ref var combined = ref _pieces[next++];
                    combined.mesh = isSeen ? _baked[i] : _nothing;
                    combined.subMeshIndex = isSeen ? piece : 0;
                    combined.transform = place;
                }
            }

            shape.CombineMeshes(_pieces, mergeSubMeshes: true, useMatrices: true);
        }

        private void Place(Mesh shape, Vector3 position, Quaternion rotation, int life)
        {
            ref var ghost = ref _ghosts[_next];
            _next = (_next + 1) % PoolSize;

            var body = _body.transform;
            var place = ghost.Filter.transform;
            place.SetPositionAndRotation(
                position + rotation * transform.InverseTransformPoint(body.position),
                rotation * (Quaternion.Inverse(transform.rotation) * body.rotation));
            place.localScale = body.lossyScale;
            ghost.Filter.sharedMesh = shape;
            ghost.TicksLeft = life;
            ghost.Renderer.enabled = true;
            Paint(ghost);
        }

        private void Paint(in Ghost ghost)
        {
            var color = _color;
            color.a = Strongest * ghost.TicksLeft / LifeTicks;
            _properties.SetColor(ColorId, color);
            ghost.Renderer.SetPropertyBlock(_properties);
        }

        private struct Ghost
        {
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Mesh Shape;
            public int TicksLeft;
        }
    }
}
