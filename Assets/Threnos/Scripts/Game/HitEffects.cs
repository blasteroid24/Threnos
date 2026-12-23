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
        private const int MarkFadeStartTicks = 30;
        private const int MarkShowTicks = 48;
        private const float MarkSize = 0.24f;
        private const float MarkPop = 1.4f;
        private const float WaveSize = 1.6f;
        private const float GroundHeight = 0.02f;
        private const float TowardView = 0.25f;

        /// <summary>A hit must still be seen by someone who turned the flashes off.</summary>
        private const float FaintestBurst = 0.2f;

        /// <summary>From this freeze on a hit is one of the great ones, and shakes the floor as well.</summary>
        private const int GreatHitStop = 12;
        private const float LargestBurst = 1.9f;
        private const float KnockoutBurst = 2.4f;
        private const float RehearsalDistance = 3f;

        [SerializeField] private MeshRenderer _quadPrefab;
        [SerializeField] private Material _burst;
        [SerializeField] private Material _wave;
        [SerializeField] private Material _mark;
        [SerializeField] private LineRenderer _trail;
        [SerializeField] private LineRenderer _needleLine;
        [SerializeField] private Color _amber = new Color(1f, 0.6f, 0.12f);
        [SerializeField] private Color _teal = new Color(0.05f, 0.72f, 0.68f);
        [SerializeField, Tooltip("The opponent's specials.")]
        private Color _ember = new Color(0.95f, 0.24f, 0.08f);
        [SerializeField, Tooltip("A strike that meets the guard.")]
        private Color _guarded = new Color(0.78f, 0.76f, 0.9f);
        [SerializeField, Tooltip("Waves over a white floor need a darker line than ones in the air.")]
        private Color _ground = new Color(0.17f, 0.07f, 0.16f);

        private readonly Effect[] _effects = new Effect[PoolSize];
        private Traces _fighterTraces;
        private Traces _opponentTraces;
        private MaterialPropertyBlock _properties;
        private int _colorId;
        private int _ageId;
        private int _seedId;
        private int _next;
        private int _seed;

        /// <summary>The player's own choice: 0 leaves only a faint burst, 1 is all of it.</summary>
        public float FlashShare { get; set; } = 1f;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _colorId = Shader.PropertyToID("_BaseColor");
            _ageId = Shader.PropertyToID("_Age");
            _seedId = Shader.PropertyToID("_Seed");
            for (var i = 0; i < PoolSize; i++) _effects[i].Renderer = MakeQuad(_burst);

            // The opponent draws with copies of the player's lines.
            _opponentTraces = MakeTraces(Instantiate(_trail, transform), Instantiate(_needleLine, transform), _ember);
            _fighterTraces = MakeTraces(_trail, _needleLine, _teal);
        }

        public void ResetTo(Fight fight)
        {
            for (var i = 0; i < PoolSize; i++)
            {
                _effects[i].TicksLeft = 0;
                _effects[i].Renderer.enabled = false;
            }

            _fighterTraces.Clear(fight.Fighter);
            _opponentTraces.Clear(fight.Opponent);
        }

        /// <param name="fighterStrike">The fist or foot of the player's current strike.</param>
        /// <param name="opponentStrike">The same for the opponent.</param>
        public void ShowTick(Fight fight, Vector3 fighterStrike, Vector3 opponentStrike, Camera camera)
        {
            for (var i = 0; i < PoolSize; i++)
            {
                ref var effect = ref _effects[i];
                if (effect.TicksLeft == 0) continue;

                effect.TicksLeft--;
                if (effect.TicksLeft == 0) effect.Renderer.enabled = false;
            }

            BeginTick(fight, fight.Fighter, _fighterTraces, fighterStrike);
            BeginTick(fight, fight.Opponent, _opponentTraces, opponentStrike);
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var combatEvent = fight.Events[i];
                var isPlayers = combatEvent.By == fight.Fighter;
                React(
                    fight, combatEvent, isPlayers ? _fighterTraces : _opponentTraces,
                    isPlayers ? fighterStrike : opponentStrike, TowardCamera(combatEvent.By.Opponent, camera));
            }

            EndTick(fight.Fighter, _fighterTraces);
            EndTick(fight.Opponent, _opponentTraces);
        }

        /// <summary>Turns everything to the camera. Call once per rendered frame.</summary>
        /// <param name="fighter">The body the opponent's marks are on.</param>
        /// <param name="opponent">The body the player's marks are on. Null for the dummy, which never bends.</param>
        public void ShowFrame(Fight fight, FighterView fighter, FighterView opponent, Camera camera)
        {
            DrawEffects(camera);
            ShowMarks(fight.Opponent, opponent, _fighterTraces, camera);
            ShowMarks(fight.Fighter, fighter, _opponentTraces, camera);
        }

        /// <summary>
        /// Draws every look once in front of the camera, for the loading screen. The graphics driver prepares each one the
        /// first time it is drawn, which would otherwise hold up the first hit of a fight. <see cref="ResetTo"/> takes them away.
        /// </summary>
        public void Rehearse(Camera camera)
        {
            var view = camera.transform;
            var at = view.position + view.forward * RehearsalDistance;
            Add(_burst, at, Vector3.right, _amber, 1f, 1f, HeavyHitStop, false);
            AddWave(at, _teal, 1f, 1f, HeavyHitStop);
            Add(_mark, at, Vector3.right, _teal, MarkSize, MarkSize, HeavyHitStop, false);
            _fighterTraces.Rehearse(at, view.up);
            _opponentTraces.Rehearse(at, view.up);
            DrawEffects(camera);
        }

        private void DrawEffects(Camera camera)
        {
            var facing = camera.transform.rotation;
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
                var strength = effect.IsBurst ? Mathf.Lerp(FaintestBurst, 1f, FlashShare) : 1f;
                Paint(effect.Renderer, effect.Color, (1f - age * age) * strength, age, effect.Seed);
            }
        }

        public static Vector3 TowardCamera(FighterState target, Camera camera)
        {
            var direction = camera.transform.position - GroundSpace.ToWorld(target.Position);
            direction.y = 0f;
            return direction.normalized;
        }

        private void ShowMarks(FighterState target, FighterView body, Traces by, Camera camera)
        {
            var facing = camera.transform.rotation;
            var towardCamera = TowardCamera(target, camera);
            for (var i = 0; i < by.Marks.Length; i++)
            {
                var mark = by.Marks[i];
                // A mark is on the chest, and there is none to see once the body is on the floor.
                // The mark still counts after it fades; the pips at the feet keep showing it.
                var shown = i < target.Marks && target.Action != FighterAction.Down &&
                    by.MarkTicks[i] < MarkShowTicks;
                if (mark.enabled != shown) mark.enabled = shown;
                if (!shown) continue;

                // A new mark starts large and settles, as if pressed into the body.
                var settled = Mathf.SmoothStep(0f, 1f, by.MarkTicks[i] / (float)MarkPopTicks);
                var place = body == null
                    ? MarkPoints.World(target, i, towardCamera)
                    : MarkPoints.On(body, i, towardCamera);
                mark.transform.SetPositionAndRotation(place, facing);
                mark.transform.localScale = Vector3.one * (MarkSize * Mathf.Lerp(1f + MarkPop, 1f, settled));
                var left = Mathf.InverseLerp(MarkShowTicks, MarkFadeStartTicks, by.MarkTicks[i]);
                Paint(mark, by.Color, Mathf.Lerp(0.3f, 1f, settled) * left, 0f, i);
            }
        }

        private static float AngleOnScreen(Vector3 direction, Transform view) =>
            Mathf.Atan2(Vector3.Dot(direction, view.up), Vector3.Dot(direction, view.right)) * Mathf.Rad2Deg;

        private void React(Fight fight, in CombatEvent combatEvent, Traces by, Vector3 strikePoint, Vector3 towardCamera)
        {
            var side = combatEvent.By;
            var target = side.Opponent;
            var ground = GroundSpace.ToWorld(target.Position);
            var through = ground - strikePoint;
            through.y = 0f;
            var point = strikePoint + towardCamera * TowardView;
            var special = by.Color;

            switch (combatEvent.Kind)
            {
                case CombatEventKind.HitLanded when combatEvent.Move.Effect == MoveEffect.Detonate:
                    // The snap travels: its waves are just wide enough to reach the target.
                    var reach = through.magnitude * 2f;
                    AddWave(strikePoint, special, 0.1f, reach * 0.6f, 14);
                    AddWave(strikePoint, special, 0.1f, reach * 0.85f, 19);
                    AddWave(strikePoint, special, 0.1f, reach * 1.1f, 24);
                    break;
                case CombatEventKind.HitLanded:
                    // The freeze grows through a combo, and the burst with it.
                    var strength = fight.HitStop / (float)HeavyHitStop;
                    if (combatEvent.Move.Effect == MoveEffect.PassThrough)
                    {
                        // The streak would stretch right through the target.
                        by.Ribbon.Clear();
                        DrawNeedle(side, by);
                    }

                    Impact(point, through, combatEvent.Move.IsSpecial ? special : _amber,
                        Mathf.Min(LargestBurst, 0.45f + 0.75f * strength));
                    if (target.Health == 0) ShowKnockout(point, through, ground);
                    else if (fight.HitStop >= GreatHitStop)
                    {
                        AddWave(point, _amber, 0.3f, 2.6f, 24);
                        AddGroundWave(ground, 3f, 26);
                    }
                    else if (fight.HitStop >= HeavyHitStop) AddGroundWave(ground, 1.8f, 20);

                    break;
                case CombatEventKind.HitBlocked:
                    // Pale, flat and without shards behind it: it stopped here.
                    var force = combatEvent.Move.Hit.HitStop / (float)HeavyHitStop;
                    AddWave(point, _guarded, 0.15f, 0.55f + 0.4f * force, 12);
                    Impact(point, -through, _guarded, 0.3f + 0.25f * force);
                    break;
                case CombatEventKind.MarkBurst:
                    // The mark is already gone from the count, so the count is its place in the row.
                    BurstMark(
                        MarkPoints.World(target, target.Marks, towardCamera), 0.9f + 0.15f * combatEvent.Index, special);
                    break;
                case CombatEventKind.FinisherStarted:
                    Impact(point, through, special, 1.5f);
                    AddGroundWave(ground, 3f, 26);
                    break;
                case CombatEventKind.FinisherStrike:
                    Impact(point, through, special, 1.15f);
                    AddWave(
                        MarkPoints.World(target, combatEvent.Index % FighterState.MostMarks, towardCamera),
                        special, 0.1f, 0.8f, 26);
                    break;
                case CombatEventKind.FinisherBurst:
                    for (var i = 0; i < FighterState.MostMarks; i++)
                        BurstMark(MarkPoints.World(target, i, towardCamera), 1.1f, special);
                    var chest = MarkPoints.World(target, 0, towardCamera);
                    Add(_burst, chest, Vector3.up, special, 2.4f, 2.4f, 20, false);
                    AddWave(chest, special, 0.4f, 3.4f, 30);
                    AddWave(chest, special, 0.4f, 5.4f, 46);
                    AddGroundWave(ground, 5.5f, 44);
                    break;
            }
        }

        private void ShowKnockout(Vector3 point, Vector3 direction, Vector3 ground)
        {
            Add(_burst, point, direction, _amber, KnockoutBurst, KnockoutBurst, 22, false);
            AddWave(point, _amber, 0.4f, 2.6f, 26);
            AddWave(point, _amber, 0.4f, 3.5f, 38);
            AddGroundWave(ground, 4f, 40);
        }

        private void Impact(Vector3 point, Vector3 direction, Color color, float size)
        {
            Add(_burst, point, direction, color, size, size, 12, false);
            if (size >= 1f) AddWave(point, color, size * 0.4f, size * WaveSize, 15);
        }

        private void BurstMark(Vector3 point, float size, Color color)
        {
            Add(_burst, point, Vector3.up, color, size * 0.6f, size * 0.6f, 14, false);
            AddWave(point, color, 0.2f, size, 24);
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
            effect.IsBurst = material == _burst;
            effect.Renderer.sharedMaterial = material;
            effect.Renderer.enabled = true;
        }

        private void BeginTick(Fight fight, FighterState side, Traces traces, Vector3 strikePoint)
        {
            for (var i = 0; i < traces.MarkTicks.Length; i++)
            {
                if (i >= side.Opponent.Marks) traces.MarkTicks[i] = 0;
                else traces.MarkTicks[i] = Mathf.Min(
                    traces.MarkTicks[i] + 1,
                    // The finisher lights every mark again, so they are seen before they all burst.
                    fight.IsInFinisher ? MarkFadeStartTicks : MarkShowTicks);
            }

            if (fight.HasAdvanced && side.Action == FighterAction.Down && side.Frame == FallPath.LandTickOf(side))
                AddGroundWave(GroundSpace.ToWorld(side.Position), 1.8f, 20);
            ExtendRibbon(fight, side, traces, strikePoint);
        }

        private static void EndTick(FighterState side, Traces traces)
        {
            traces.FadeLine();
            traces.Before = GroundSpace.ToWorld(side.Position);
        }

        private void ExtendRibbon(Fight fight, FighterState side, Traces traces, Vector3 strikePoint)
        {
            var swinging = side.Action switch
            {
                FighterAction.Attack => side.Move.Effect != MoveEffect.Detonate &&
                    side.Frame > side.Move.Frames.Startup - StreakTicks &&
                    side.Frame <= side.Move.Frames.FirstActiveFrame,
                FighterAction.Finisher => StrikesSoon(side.Data.Finisher, side.Frame),
                _ => false,
            };

            if (!swinging)
            {
                traces.Ribbon.Shorten();
                return;
            }

            if (fight.HitStop > 0) return;

            if (traces.Ribbon.IsEmpty)
            {
                _properties.Clear();
                _properties.SetColor(_colorId, side.Move.IsSpecial ? traces.Color : _amber);
                traces.Trail.SetPropertyBlock(_properties);
            }

            traces.Ribbon.Add(strikePoint);
        }

        private static bool StrikesSoon(FinisherData finisher, int frame)
        {
            // Not during the dash itself: the afterimages show that.
            for (var ahead = 0; ahead < FinisherPath.DashLeadTicks - FinisherPath.DashTicks; ahead++)
                if (finisher.StrikeAt(frame + ahead) >= 0) return true;
            return false;
        }

        private void DrawNeedle(FighterState side, Traces traces)
        {
            var height = Vector3.up * 1.2f;
            _properties.Clear();
            _properties.SetColor(_colorId, traces.Color);
            traces.Line.SetPropertyBlock(_properties);
            traces.Line.SetPosition(0, GroundSpace.ToWorld(side.Position) + height);
            traces.Line.SetPosition(1, traces.Before + height);
            traces.Line.enabled = true;
            traces.LineTicksLeft = LineTicks;
        }

        private Traces MakeTraces(LineRenderer trail, LineRenderer line, Color color)
        {
            var traces = new Traces(trail, line, color);
            for (var i = 0; i < traces.Marks.Length; i++) traces.Marks[i] = MakeQuad(_mark);
            return traces;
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

        /// <summary>What one side leaves behind: the streak of its strikes, Needle Step's line and its marks on the
        /// other side.</summary>
        private sealed class Traces
        {
            public readonly LineRenderer Trail;
            public readonly LineRenderer Line;
            public readonly StrikeRibbon Ribbon;
            public readonly Color Color;
            public readonly MeshRenderer[] Marks = new MeshRenderer[FighterState.MostMarks];
            public readonly int[] MarkTicks = new int[FighterState.MostMarks];
            public Vector3 Before;
            public int LineTicksLeft;
            private readonly float _lineWidth;

            public Traces(LineRenderer trail, LineRenderer line, Color color)
            {
                Trail = trail;
                Line = line;
                Ribbon = new StrikeRibbon(trail);
                Color = color;
                _lineWidth = line.widthMultiplier;
            }

            public void Clear(FighterState side)
            {
                Ribbon.Clear();
                LineTicksLeft = 0;
                Line.enabled = false;
                Before = GroundSpace.ToWorld(side.Position);
            }

            public void Rehearse(Vector3 at, Vector3 up)
            {
                for (var i = 0; i < 3; i++) Ribbon.Add(at + up * (0.2f * i));
                Line.SetPosition(0, at);
                Line.SetPosition(1, at + up);
                Line.enabled = true;
            }

            public void FadeLine()
            {
                if (LineTicksLeft == 0) return;

                Line.widthMultiplier = _lineWidth * LineTicksLeft / LineTicks;
                LineTicksLeft--;
                if (LineTicksLeft == 0) Line.enabled = false;
            }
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
            public bool IsBurst;
        }
    }
}
