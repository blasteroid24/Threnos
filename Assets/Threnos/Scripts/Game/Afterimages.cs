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
        [SerializeField] private Material _material;

        private readonly Ghost[] _ghosts = new Ghost[PoolSize];
        private MaterialPropertyBlock _properties;
        private Color _color;
        private int _next;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _color = _material.GetColor(ColorId);
            var materials = new Material[_body.sharedMaterials.Length];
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
        }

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
            _body.BakeMesh(shape, true);
            return shape;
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
