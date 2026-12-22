using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Impact shards, sound waves, marks, the streak behind a strike and Needle Step's line. Everything is
    /// made once and reused, and moves on combat ticks.</summary>
    internal sealed class HitEffects : MonoBehaviour
    {
        private const int PoolSize = 32;
        private const int LineTicks = 24;
        private const int HeavyHitStop = 8;
        private const int StreakTicks = 6;
        private const int MarkPopTicks = 9;
        private const float MarkSize = 0.24f;
        private const float MarkPop = 1.4f;
        private const float WaveSize = 1.6f;
        private const float GroundHeight = 0.02f;
        private const float TowardView = 0.25f;

        [SerializeField] private MeshRenderer _quadPrefab;
        [SerializeField] private Material _burst;
        [SerializeField] private Material _wave;
        [SerializeField] private Material _mark;
        [SerializeField] private LineRenderer _trail;
        [SerializeField] private LineRenderer _needleLine;
        [SerializeField] private Color _amber = new Color(1f, 0.6f, 0.12f);
        [SerializeField] private Color _teal = new Color(0.05f, 0.72f, 0.68f);
        [SerializeField, Tooltip("Waves over a white floor need a darker line than ones in the air.")]
        private Color _ground = new Color(0.17f, 0.07f, 0.16f);

        private readonly Effect[] _effects = new Effect[PoolSize];
        private readonly MeshRenderer[] _marks = new MeshRenderer[DummyState.MostMarks];
        private readonly int[] _markTicks = new int[DummyState.MostMarks];
        private MaterialPropertyBlock _properties;
        private StrikeRibbon _ribbon;
        private int _colorId;
        private int _ageId;
        private int _seedId;
        private int _next;
        private int _seed;
        private int _lineTicksLeft;
        private float _lineWidth;
        private Vector3 _fighterBefore;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _colorId = Shader.PropertyToID("_BaseColor");
            _ageId = Shader.PropertyToID("_Age");
            _seedId = Shader.PropertyToID("_Seed");
            for (var i = 0; i < PoolSize; i++) _effects[i].Renderer = MakeQuad(_burst);
            for (var i = 0; i < _marks.Length; i++) _marks[i] = MakeQuad(_mark);

            _ribbon = new StrikeRibbon(_trail);
            _lineWidth = _needleLine.widthMultiplier;
        }

        public void ResetTo(TrainingFight fight)
        {
            for (var i = 0; i < PoolSize; i++)
            {
                _effects[i].TicksLeft = 0;
                _effects[i].Renderer.enabled = false;
            }

            _ribbon.Clear();
            _lineTicksLeft = 0;
            _needleLine.enabled = false;
            _fighterBefore = GroundSpace.ToWorld(fight.Fighter.Position);
        }

        public void ShowTick(TrainingFight fight, Vector3 strikePoint, Vector3 towardCamera)
        {
            for (var i = 0; i < PoolSize; i++)
            {
                ref var effect = ref _effects[i];
                if (effect.TicksLeft == 0) continue;

                effect.TicksLeft--;
                if (effect.TicksLeft == 0) effect.Renderer.enabled = false;
            }

            for (var i = 0; i < _markTicks.Length; i++)
                _markTicks[i] = i < fight.Dummy.Marks ? Mathf.Min(_markTicks[i] + 1, MarkPopTicks) : 0;

            ExtendRibbon(fight, strikePoint);
            for (var i = 0; i < fight.Events.Count; i++) React(fight, fight.Events[i], strikePoint, towardCamera);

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
                ref var effect = ref _effects[i];
                if (effect.TicksLeft == 0) continue;

                var age = 1f - effect.TicksLeft / (float)effect.Life;
                var grown = 1f - (1f - age) * (1f - age);
                var turn = effect.IsFlat
                    ? Quaternion.Euler(90f, 0f, 0f)
                    : facing * Quaternion.Euler(0f, 0f, AngleOnScreen(effect.Direction, camera.transform));
                effect.Renderer.transform.SetPositionAndRotation(effect.Position, turn);
                effect.Renderer.transform.localScale =
                    Vector3.one * Mathf.Lerp(effect.StartSize, effect.EndSize, grown);
                Paint(effect.Renderer, effect.Color, 1f - age * age, age, effect.Seed);
            }

            for (var i = 0; i < _marks.Length; i++)
            {
                var shown = i < fight.Dummy.Marks;
                if (_marks[i].enabled != shown) _marks[i].enabled = shown;
                if (!shown) continue;

                // A new mark starts large and settles, as if pressed into the body.
                var settled = Mathf.SmoothStep(0f, 1f, _markTicks[i] / (float)MarkPopTicks);
                _marks[i].transform.SetPositionAndRotation(MarkPoints.World(fight, i, towardCamera), facing);
                _marks[i].transform.localScale = Vector3.one * (MarkSize * Mathf.Lerp(1f + MarkPop, 1f, settled));
                Paint(_marks[i], _teal, Mathf.Lerp(0.3f, 1f, settled), 0f, i);
            }
        }

        public static Vector3 TowardCamera(TrainingFight fight, Camera camera)
        {
            var direction = camera.transform.position - GroundSpace.ToWorld(fight.Dummy.Position);
            direction.y = 0f;
            return direction.normalized;
        }

        private static float AngleOnScreen(Vector3 direction, Transform view) =>
            Mathf.Atan2(Vector3.Dot(direction, view.up), Vector3.Dot(direction, view.right)) * Mathf.Rad2Deg;

        private void React(TrainingFight fight, in CombatEvent combatEvent, Vector3 strikePoint, Vector3 towardCamera)
        {
            var target = GroundSpace.ToWorld(fight.Dummy.Position);
            var through = target - strikePoint;
            through.y = 0f;
            var point = strikePoint + towardCamera * TowardView;

            switch (combatEvent.Kind)
            {
                case CombatEventKind.HitLanded when combatEvent.Move.Effect == MoveEffect.Detonate:
                    // The snap travels: its waves are just wide enough to reach the dummy.
                    var reach = through.magnitude * 2f;
                    AddWave(strikePoint, _teal, 0.1f, reach * 0.6f, 14);
                    AddWave(strikePoint, _teal, 0.1f, reach * 0.85f, 19);
                    AddWave(strikePoint, _teal, 0.1f, reach * 1.1f, 24);
                    break;
                case CombatEventKind.HitLanded:
                    var strength = combatEvent.Move.Hit.HitStop / (float)HeavyHitStop;
                    if (combatEvent.Move.Effect == MoveEffect.PassThrough)
                    {
                        // The streak would stretch right through the dummy.
                        _ribbon.Clear();
                        DrawNeedle(fight);
                    }

                    Impact(point, through, combatEvent.Move.IsSpecial ? _teal : _amber, 0.45f + 0.75f * strength);
                    if (combatEvent.Move.Hit.HitStop >= HeavyHitStop) AddGroundWave(target, 1.8f, 20);
                    break;
                case CombatEventKind.MarkBurst:
                    // The mark is already gone from the count, so the count is its place in the row.
                    BurstMark(MarkPoints.World(fight, fight.Dummy.Marks, towardCamera), 0.9f);
                    break;
                case CombatEventKind.FinisherStarted:
                    Impact(point, through, _teal, 1.5f);
                    AddGroundWave(target, 3f, 26);
                    break;
                case CombatEventKind.FinisherStrike:
                    Impact(point, through, _teal, 1.15f);
                    AddWave(
                        MarkPoints.World(fight, combatEvent.Index % DummyState.MostMarks, towardCamera),
                        _teal, 0.1f, 0.8f, 26);
                    break;
                case CombatEventKind.FinisherBurst:
                    for (var i = 0; i < DummyState.MostMarks; i++)
                        BurstMark(MarkPoints.World(fight, i, towardCamera), 1.1f);
                    var chest = MarkPoints.World(fight, 0, towardCamera);
                    Add(_burst, chest, Vector3.up, _teal, 2.4f, 2.4f, 20, false);
                    AddWave(chest, _teal, 0.4f, 3.4f, 30);
                    AddWave(chest, _teal, 0.4f, 5.4f, 46);
                    AddGroundWave(target, 5.5f, 44);
                    break;
            }
        }

        private void Impact(Vector3 point, Vector3 direction, Color color, float size)
        {
            Add(_burst, point, direction, color, size, size, 12, false);
            if (size >= 1f) AddWave(point, color, size * 0.4f, size * WaveSize, 15);
        }

        private void BurstMark(Vector3 point, float size)
        {
            Add(_burst, point, Vector3.up, _teal, size * 0.6f, size * 0.6f, 14, false);
            AddWave(point, _teal, 0.2f, size, 24);
        }

        private void AddWave(Vector3 point, Color color, float startSize, float endSize, int life) =>
            Add(_wave, point, Vector3.right, color, startSize, endSize, life, false);

        private void AddGroundWave(Vector3 point, float size, int life) =>
            Add(_wave, point + Vector3.up * GroundHeight, Vector3.right, _ground, 0.4f, size, life, true);

        private void Add(
            Material material, Vector3 position, Vector3 direction, Color color, float startSize, float endSize,
            int life, bool isFlat)
        {
            ref var effect = ref _effects[_next];
            _next = (_next + 1) % PoolSize;

            // A new seed each time keeps repeated hits from looking stamped.
            _seed = (_seed + 7) % 97;
            effect.Position = position;
            effect.Direction = direction;
            effect.Color = color;
            effect.StartSize = startSize;
            effect.EndSize = endSize;
            effect.Life = life;
            effect.TicksLeft = life;
            effect.Seed = _seed;
            effect.IsFlat = isFlat;
            effect.Renderer.sharedMaterial = material;
            effect.Renderer.enabled = true;
        }

        private void ExtendRibbon(TrainingFight fight, Vector3 strikePoint)
        {
            var fighter = fight.Fighter;
            var swinging = fighter.Action switch
            {
                FighterAction.Attack => fighter.Move.Effect != MoveEffect.Detonate &&
                    fighter.Frame > fighter.Move.Frames.Startup - StreakTicks &&
                    fighter.Frame <= fighter.Move.Frames.FirstActiveFrame,
                FighterAction.Finisher => StrikesSoon(fighter.Data.Finisher, fighter.Frame),
                _ => false,
            };

            if (!swinging)
            {
                _ribbon.Shorten();
                return;
            }

            if (fight.HitStop > 0) return;

            if (_ribbon.IsEmpty)
            {
                _properties.Clear();
                _properties.SetColor(_colorId, fighter.Move.IsSpecial ? _teal : _amber);
                _trail.SetPropertyBlock(_properties);
            }

            _ribbon.Add(strikePoint);
        }

        private static bool StrikesSoon(FinisherData finisher, int frame)
        {
            // Not during the dash itself: the afterimages show that.
            for (var ahead = 0; ahead < FinisherPath.DashLeadTicks - FinisherPath.DashTicks; ahead++)
                if (finisher.StrikeAt(frame + ahead) >= 0) return true;
            return false;
        }

        private void DrawNeedle(TrainingFight fight)
        {
            var height = Vector3.up * 1.2f;
            _needleLine.SetPosition(0, GroundSpace.ToWorld(fight.Fighter.Position) + height);
            _needleLine.SetPosition(1, _fighterBefore + height);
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

        private void Paint(MeshRenderer quad, Color color, float opacity, float age, float seed)
        {
            color.a = opacity;
            _properties.Clear();
            _properties.SetColor(_colorId, color);
            _properties.SetFloat(_ageId, age);
            _properties.SetFloat(_seedId, seed);
            quad.SetPropertyBlock(_properties);
        }

        private struct Effect
        {
            public MeshRenderer Renderer;
            public Vector3 Position;
            public Vector3 Direction;
            public Color Color;
            public float StartSize;
            public float EndSize;
            public float Seed;
            public int Life;
            public int TicksLeft;
            public bool IsFlat;
        }
    }
}
