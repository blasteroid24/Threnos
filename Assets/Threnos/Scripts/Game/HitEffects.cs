using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Impact bursts, mark rings, the swing trail and Needle Step's line. Everything is made once and
    /// reused, and moves on combat ticks.</summary>
    internal sealed class HitEffects : MonoBehaviour
    {
        private const int PoolSize = 24;
        private const int TrailPoints = 7;
        private const int LineTicks = 22;
        private const int HeavyHitStop = 8;
        private const float HeavyImpactSize = 0.85f;

        [SerializeField] private MeshRenderer _quadPrefab;
        [SerializeField] private Material _star;
        [SerializeField] private Material _ring;
        [SerializeField] private LineRenderer _trail;
        [SerializeField] private LineRenderer _needleLine;
        [SerializeField] private Color _ink = new Color(0.17f, 0.07f, 0.16f);
        [SerializeField] private Color _amber = new Color(1f, 0.6f, 0.12f);
        [SerializeField] private Color _teal = new Color(0.05f, 0.72f, 0.68f);

        private readonly Burst[] _bursts = new Burst[PoolSize];
        private readonly MeshRenderer[] _marks = new MeshRenderer[DummyState.MostMarks];
        private readonly Vector3[] _trailPoints = new Vector3[TrailPoints];
        private MaterialPropertyBlock _properties;
        private int _colorId;
        private int _next;
        private int _trailCount;
        private int _lineTicksLeft;
        private float _lineWidth;
        private Vector3 _fighterBefore;
        private int _spin;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _colorId = Shader.PropertyToID("_BaseColor");
            for (var i = 0; i < PoolSize; i++) _bursts[i].Renderer = MakeQuad(_star);
            for (var i = 0; i < _marks.Length; i++)
            {
                _marks[i] = MakeQuad(_ring);
                Paint(_marks[i], _teal, 1f);
            }

            _lineWidth = _needleLine.widthMultiplier;
        }

        public void ResetTo(TrainingFight fight)
        {
            for (var i = 0; i < PoolSize; i++)
            {
                _bursts[i].TicksLeft = 0;
                _bursts[i].Renderer.enabled = false;
            }

            _trailCount = 0;
            _trail.positionCount = 0;
            _lineTicksLeft = 0;
            _needleLine.enabled = false;
            _fighterBefore = GroundSpace.ToWorld(fight.Fighter.Position);
        }

        public void ShowTick(TrainingFight fight, Vector3 strikePoint, Vector3 towardCamera)
        {
            for (var i = 0; i < PoolSize; i++)
            {
                ref var burst = ref _bursts[i];
                if (burst.TicksLeft == 0) continue;

                burst.TicksLeft--;
                if (burst.TicksLeft == 0) burst.Renderer.enabled = false;
            }

            for (var i = 0; i < fight.Events.Count; i++) React(fight, fight.Events[i], strikePoint, towardCamera);

            ExtendTrail(fight, strikePoint);
            FadeLine();
            _fighterBefore = GroundSpace.ToWorld(fight.Fighter.Position);
        }

        /// <summary>Turns everything to the camera. Call once per rendered frame.</summary>
        public void ShowFrame(TrainingFight fight, Camera camera)
        {
            var facing = camera.transform.rotation;
            var towardCamera = TowardCamera(fight, camera);

            for (var i = 0; i < PoolSize; i++)
            {
                ref var burst = ref _bursts[i];
                if (burst.TicksLeft == 0) continue;

                var age = 1f - burst.TicksLeft / (float)burst.Life;
                var grown = 1f - (1f - age) * (1f - age);
                burst.Renderer.transform.SetPositionAndRotation(
                    burst.Position, facing * Quaternion.Euler(0f, 0f, burst.Angle));
                burst.Renderer.transform.localScale = Vector3.one * Mathf.Lerp(burst.StartSize, burst.EndSize, grown);
                Paint(burst.Renderer, burst.Color, 1f - age * age);
            }

            for (var i = 0; i < _marks.Length; i++)
            {
                var shown = i < fight.Dummy.Marks;
                if (_marks[i].enabled != shown) _marks[i].enabled = shown;
                if (!shown) continue;

                _marks[i].transform.SetPositionAndRotation(MarkPoints.World(fight, i, towardCamera), facing);
                _marks[i].transform.localScale = Vector3.one * 0.2f;
            }
        }

        public static Vector3 TowardCamera(TrainingFight fight, Camera camera)
        {
            var direction = camera.transform.position - GroundSpace.ToWorld(fight.Dummy.Position);
            direction.y = 0f;
            return direction.normalized;
        }

        private void React(TrainingFight fight, in CombatEvent combatEvent, Vector3 strikePoint, Vector3 towardCamera)
        {
            switch (combatEvent.Kind)
            {
                case CombatEventKind.HitLanded when combatEvent.Move.Effect == MoveEffect.Detonate:
                    Add(_ring, strikePoint, _teal, 0.1f, 0.7f, 16);
                    break;
                case CombatEventKind.HitLanded:
                    var strength = combatEvent.Move.Hit.HitStop / (float)HeavyHitStop;
                    var point = strikePoint + towardCamera * 0.25f;
                    if (combatEvent.Move.Effect == MoveEffect.PassThrough)
                    {
                        point = MarkPoints.World(fight, 0, towardCamera);
                        DrawNeedle(fight);
                    }

                    Impact(point, combatEvent.Move.IsSpecial ? _teal : _amber, 0.4f + 0.5f * strength);
                    break;
                case CombatEventKind.MarkBurst:
                    // The mark is already gone from the count, so the count is its place in the row.
                    MarkBurst(MarkPoints.World(fight, fight.Dummy.Marks, towardCamera), 0.75f);
                    break;
                case CombatEventKind.FinisherStarted:
                case CombatEventKind.FinisherStrike:
                    Impact(
                        MarkPoints.World(fight, combatEvent.Index % DummyState.MostMarks, towardCamera), _teal, 0.8f);
                    break;
                case CombatEventKind.FinisherBurst:
                    for (var i = 0; i < DummyState.MostMarks; i++)
                        MarkBurst(MarkPoints.World(fight, i, towardCamera), 1.7f);
                    break;
            }
        }

        private void Impact(Vector3 point, Color color, float size)
        {
            Add(_star, point, _ink, size * 0.7f, size * 1.3f, 10);
            Add(_star, point, color, size * 0.6f, size * 0.95f, 8);

            // The ring runs well ahead of the spikes. At the same size, the two look like a wheel.
            if (size >= HeavyImpactSize) Add(_ring, point, color, size * 1.1f, size * 2.4f, 13);
        }

        /// <summary>Ripples, like sound leaving a bell.</summary>
        private void MarkBurst(Vector3 point, float size)
        {
            Add(_ring, point, _teal, 0.2f, size, 24);
            Add(_ring, point, _teal, 0.1f, size * 0.6f, 24);
            Add(_ring, point, _teal, 0.05f, size * 0.3f, 24);
        }

        private void Add(Material material, Vector3 position, Color color, float startSize, float endSize, int life)
        {
            ref var burst = ref _bursts[_next];
            _next = (_next + 1) % PoolSize;

            // A new angle each time keeps repeated hits from looking stamped.
            _spin = (_spin + 67) % 360;
            burst.Position = position;
            burst.Color = color;
            burst.StartSize = startSize;
            burst.EndSize = endSize;
            burst.Life = life;
            burst.TicksLeft = life;
            burst.Angle = _spin;
            burst.Renderer.sharedMaterial = material;
            burst.Renderer.enabled = true;
        }

        private void ExtendTrail(TrainingFight fight, Vector3 strikePoint)
        {
            var move = fight.Fighter.Move;
            var frame = fight.Fighter.Frame;
            var swinging = fight.Fighter.Action == FighterAction.Attack && move.Effect != MoveEffect.Detonate &&
                frame > move.Frames.Startup - TrailPoints && frame <= move.Frames.Startup + move.Frames.Active;

            if (swinging && fight.HitStop == 0 || swinging && _trailCount == 0)
            {
                var kept = Mathf.Min(_trailCount, TrailPoints - 1);
                for (var i = kept; i > 0; i--) _trailPoints[i] = _trailPoints[i - 1];
                _trailPoints[0] = strikePoint;
                _trailCount = kept + 1;
            }
            else if (!swinging && _trailCount > 0)
            {
                _trailCount--;
            }

            _trail.positionCount = _trailCount;
            for (var i = 0; i < _trailCount; i++) _trail.SetPosition(i, _trailPoints[i]);
        }

        private void DrawNeedle(TrainingFight fight)
        {
            var height = Vector3.up * 1.2f;
            _needleLine.SetPosition(0, _fighterBefore + height);
            _needleLine.SetPosition(1, GroundSpace.ToWorld(fight.Fighter.Position) + height);
            _needleLine.enabled = true;
            _lineTicksLeft = LineTicks;
        }

        private void FadeLine()
        {
            if (_lineTicksLeft == 0) return;

            _needleLine.widthMultiplier = _lineWidth * _lineTicksLeft / LineTicks;
            _lineTicksLeft--;
            if (_lineTicksLeft == 0) _needleLine.enabled = false;
        }

        private MeshRenderer MakeQuad(Material material)
        {
            var quad = Instantiate(_quadPrefab, transform);
            quad.sharedMaterial = material;
            quad.enabled = false;
            return quad;
        }

        private void Paint(MeshRenderer quad, Color color, float opacity)
        {
            color.a = opacity;
            _properties.SetColor(_colorId, color);
            quad.SetPropertyBlock(_properties);
        }

        private struct Burst
        {
            public MeshRenderer Renderer;
            public Vector3 Position;
            public Color Color;
            public float StartSize;
            public float EndSize;
            public float Angle;
            public int Life;
            public int TicksLeft;
        }
    }
}
