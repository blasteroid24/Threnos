using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Vesper's finisher: the light of his collar becomes a moon, the target is driven into it, and he brings it down on them.
    /// This draws the moon, its light and its pieces and says where the camera stands. All of it follows from the combat frame.
    /// </summary>
    internal sealed class Moonfall : MonoBehaviour
    {
        private const float Radius = 3.2f;
        private const int Rises = 16;
        internal const int LightLeaves = 18;
        private const int LightIsGone = 42;
        private const int LightReturns = 196;
        internal const int LightIsBack = 236;
        private const int KickLands = 148;
        internal const int BodyMeetsMoon = 158;
        private const int PalmsLand = 176;

        /// <summary>The moon goes dark while he takes the light out of it.</summary>
        private const float LeftInTheMoon = 0.3f;
        private const float FallingLight = 0.5f;

        /// <summary>Meters behind the bodies. There the moon is in front of every wall and still behind the two.</summary>
        private const float BehindBodies = 1.2f;
        private const float HaloBehindMoon = 0.3f;

        /// <summary>The pieces fly a little faster than real ones, or they would hang in the air for too long.</summary>
        private const float PieceSpeed = 1.45f / CombatClock.TicksPerSecond;
        private const float PieceLight = 0.6f;
        private const float PieceLightTicks = 22f;
        private const int StarPoints = 4;
        private const int PiecesShrink = 352;
        private const int PiecesAreGone = 392;
        private const int LastPieceFalls = 322;
        internal const int LastPieceIsCaught = 356;
        private const int LastPieceFades = 371;

        private const int PoolSize = 72;
        private const int RisingParts = 24;
        private const int Threads = 8;
        private const int ThreadParts = 9;
        private const int Streaks = 16;
        private const int FallStreaks = 30;
        private const float QuietestFlash = 0.75f;
        private const uint Seed = 51413;

        private static readonly Vector3 PiecesFrom = new Vector3(-2.9f, 3.3f, 0.5f);
        private static readonly Vector3 Impact = new Vector3(-0.35f, 0f, 0.95f);

        [SerializeField, Tooltip("A ball around its middle, in meters.")] private MeshRenderer _moon;
        [SerializeField, Tooltip("Turns to the camera by itself.")] private MeshRenderer _halo;
        [SerializeField, Tooltip("The same ball in pieces.")] private MeshRenderer _pieces;
        [SerializeField, Tooltip("Lines of light.")] private Material _line;
        [SerializeField] private Material _dustMaterial;
        [SerializeField] private Color _color = new Color(0.62f, 0.72f, 1f);

        private readonly Vector4[] _seeds = new Vector4[FallStreaks];
        private MaterialPropertyBlock _properties;
        private Arcs _lines;
        private StoneDust _dust;
        private MoonfallStage _stage;
        private bool _isOn;
        private bool _hasBurst;
        private int _lightId;
        private int _crackId;
        private int _glowId;
        private int _hitId;
        private int _depthId;
        private int _sinceId;
        private int _shrinkId;

        /// <summary>The player's own choice: 0 leaves only a calm light, 1 is all of it.</summary>
        public float FlashShare { private get; set; } = 1f;

        /// <summary>Where the camera of the fight stands. Only what it is at the start of the finisher counts.</summary>
        public Vector3 ViewPoint { private get; set; }

        public FinisherShot Shot { get; private set; }

        internal bool ShowsMoon => _moon.enabled;

        internal bool ShowsPieces => _pieces.enabled;

        public bool IsVisible
        {
            set
            {
                foreach (var part in GetComponentsInChildren<Renderer>(true)) part.forceRenderingOff = !value;
            }
        }

        /// <summary>How bright the collar is, from 0 to 1.</summary>
        public static float CollarAt(float frame)
        {
            if (frame < LightReturns) return 1f - Ramp.Up(frame, LightLeaves, LightIsGone);
            if (frame < MoonfallShots.Burst) return Ramp.Up(frame, LightReturns, LightIsBack);
            return 1f - 0.75f * Ramp.Up(frame, 284f, 330f) - 0.25f * Ramp.Up(frame, 350f, 380f);
        }

        public void Forget()
        {
            _isOn = false;
            _hasBurst = false;
            Shot = default;
            _moon.enabled = false;
            _halo.enabled = false;
            _pieces.enabled = false;
            _lines.Clear();
            _dust.Clear();
        }

        /// <summary>Draws all of it once, so nothing has to be prepared in a fight.</summary>
        public void Rehearse()
        {
            _moon.enabled = true;
            _halo.enabled = true;
            _pieces.enabled = true;
            _lines.Reach(transform.position, transform.position + Vector3.up, 0.02f, 2, _color, 0f);
            _lines.Upload(1f);
        }

        /// <summary>Call once per combat tick, when both bodies are in place.</summary>
        /// <param name="frame">The frame to show, which in slow motion can lie between two.</param>
        /// <param name="standOff">Meters between the two while he strikes.</param>
        public void Tick(Fight fight, FighterState side, float frame, float pace, float standOff, FighterBody body)
        {
            if (side.Action != FighterAction.Finisher)
            {
                if (_isOn) Forget();
                return;
            }

            if (!_isOn) Begin(side, standOff);
            Shot = MoonfallShots.At(frame, _stage);
            ShowMoon(frame);
            ShowPieces(frame);
            DrawLines(frame, body);

            if (!_hasBurst && frame >= MoonfallShots.Burst)
            {
                _hasBurst = true;
                var ground = _stage.Seen(Impact);
                _dust.Ring(ground, 22, 5.2f, 1.5f, 54, 0.4f);
                _dust.Cloud(ground + Vector3.up * 0.3f, Vector3.up, 8, 0.8f, 1.2f, 46, 0.3f);
            }

            if (!_hasBurst) return;

            _dust.Tick(fight.HitStop > 0 ? 0f : pace);
            _dust.Upload();
        }

        private void Begin(FighterState side, float standOff)
        {
            _isOn = true;
            _hasBurst = false;
            var target = GroundSpace.ToWorld(side.Opponent.Position);
            var ahead = (target - GroundSpace.ToWorld(side.Position)).normalized;
            _stage = new MoonfallStage(target - ahead * standOff, ahead, ViewPoint);
        }

        private void ShowMoon(float frame)
        {
            var isUp = frame >= Rises && frame < MoonfallShots.Burst;
            _moon.enabled = isUp;
            _halo.enabled = isUp;
            if (!isUp) return;

            var isStruck = frame >= MoonfallShots.Kick && frame < MoonfallShots.Fall;
            var place = PlaceOfMoon(frame);
            _moon.transform.SetPositionAndRotation(place, _stage.Rotation);
            // Everything that changes sides with the camera is a mirror image. The way of the kick never is.
            _moon.transform.localScale = new Vector3(isStruck ? 1f : _stage.Side, 1f, 1f);
            _halo.transform.position = place;

            var depth = isStruck ? 0f : Vector3.Distance(Shot.Position, Shot.Target) + BehindBodies;
            var light = frame < MoonfallShots.Fall
                ? Ramp.Up(frame, Rises, 34f) * (1f - (1f - LeftInTheMoon) * Ramp.Up(frame, LightReturns, 240f))
                : FallingLight;
            light *= Mathf.Lerp(QuietestFlash, 1f, FlashShare);
            _properties.Clear();
            _properties.SetFloat(_lightId, light);
            _properties.SetFloat(_depthId, depth);
            _properties.SetFloat(_crackId, CracksAt(frame));
            _properties.SetFloat(_glowId, Ramp.Up(frame, 194f, LightIsBack));
            _properties.SetVector(_hitId, frame < MoonfallShots.Fall
                ? -MoonfallStage.Throw * Radius + Vector3.up * 0.18f
                : new Vector3(2f, -2.4f, 0.6f));
            _moon.SetPropertyBlock(_properties);
            if (depth > 0f) _properties.SetFloat(_depthId, depth + HaloBehindMoon);
            _halo.SetPropertyBlock(_properties);
        }

        /// <summary>Meters from the place of the blow to where the longest cracks end.</summary>
        private static float CracksAt(float frame)
        {
            if (frame >= MoonfallShots.Fall) return 7f;
            if (frame < BodyMeetsMoon) return 0f;

            var first = 1f - Mathf.Clamp01((frame - BodyMeetsMoon) / 7f);
            var second = 1f - Mathf.Clamp01((frame - PalmsLand) / 22f);
            return 1.7f * (1f - first * first) + (frame < PalmsLand ? 0f : 4.6f * (1f - second * second * second));
        }

        private Vector3 PlaceOfMoon(float frame)
        {
            if (frame < MoonfallShots.Moon) return _stage.Seen(new Vector3(-3.6f, 9f + 1.1f * Ramp.Up(frame, 20f, 52f), 4.6f));
            if (frame < MoonfallShots.FromBelow) return _stage.Seen(new Vector3(-5.6f, 5.6f, 0.55f));
            if (frame < MoonfallShots.Kick) return _stage.Seen(new Vector3(-4.6f, 8.4f, 0.1f));
            if (frame < MoonfallShots.Fall)
                return _stage.World(MoonfallShots.Thrown(MoonfallShots.ToSurface + Radius, 0f, 0.35f));

            var passed = (frame - MoonfallShots.Fall) / (MoonfallShots.Burst - MoonfallShots.Fall);
            var above = Mathf.Lerp(7.6f, 3.6f, Mathf.Pow(passed, 0.8f));
            return _stage.Seen(new Vector3(-3.6f + 0.4f * passed, above + MoonfallShots.FallAt(frame), 0.5f));
        }

        private void ShowPieces(float frame)
        {
            var since = frame - MoonfallShots.Burst;
            _pieces.enabled = since >= 0f && frame < PiecesAreGone;
            if (!_pieces.enabled) return;

            _pieces.transform.SetPositionAndRotation(_stage.Seen(PiecesFrom), _stage.Rotation);
            _pieces.transform.localScale = new Vector3(_stage.Side, 1f, 1f);
            _properties.Clear();
            _properties.SetFloat(_sinceId, since * PieceSpeed);
            _properties.SetFloat(_shrinkId, 1f - Ramp.Up(frame, PiecesShrink, PiecesAreGone));
            _properties.SetFloat(_glowId, PieceLight * Mathf.Exp(-since / PieceLightTicks) * HitEffects.LightLeft(FlashShare) + 0.05f);
            _pieces.SetPropertyBlock(_properties);
        }

        /// <summary>Each line lives for this tick only and is drawn again on the next, so none of them can trail behind.</summary>
        private void DrawLines(float frame, FighterBody body)
        {
            _lines.Tick();
            var collar = body.JointOf(BodyJoint.Neck).position + Vector3.up * 0.12f;
            if (frame >= LightLeaves - 1 && frame < LightIsGone)
            {
                var width = 0.09f * Mathf.Sin(Mathf.PI * (frame - LightLeaves + 1f) / (LightIsGone - LightLeaves + 1f));
                var moon = PlaceOfMoon(frame) + Vector3.down * Radius;
                Thread(collar, collar + Vector3.up * 1.2f, Vector3.Lerp(collar, moon, 0.4f) + Vector3.up, moon, width, RisingParts);
            }
            else if (frame >= KickLands + 12 && frame < PalmsLand)
            {
                var hips = body.Middle;
                var way = _stage.World(MoonfallStage.Throw) - _stage.World(Vector3.zero);
                var across = _stage.World(MoonfallStage.Across) - _stage.World(Vector3.zero);
                for (var i = 0; i < Streaks; i++)
                {
                    var seed = _seeds[i];
                    var back = 0.4f - 2.4f * Mathf.Repeat(seed.z + frame * 0.11f, 1f);
                    var from = hips + across * (seed.x * 0.95f) + Vector3.up * seed.y + way * back;
                    _lines.Reach(from, from - way * (0.6f + 0.8f * seed.w), 0.02f, 1, _color, 0f);
                }
            }
            else if (frame >= LightReturns - 4 && frame < LightIsBack)
            {
                var width = 0.06f * Mathf.Sin(Mathf.PI * (frame - LightReturns + 5f) / (LightIsBack - LightReturns + 6f));
                for (var i = 0; i < Threads; i++)
                {
                    var seed = _seeds[i];
                    var from = _stage.World(MoonfallShots.Thrown(ToMoon(seed), seed.x * 2f, 0.35f + seed.y * 1.8f));
                    var way = (collar - from) * 0.33f;
                    Thread(from, from + way + Vector3.up * (seed.w - 0.5f), collar - way * 0.6f + Vector3.up * (seed.z * 0.8f - 0.2f), collar, width,
                        ThreadParts);
                }
            }
            else if (frame >= MoonfallShots.Fall && frame < MoonfallShots.Burst)
            {
                var height = MoonfallShots.FallAt(frame);
                for (var i = 0; i < FallStreaks; i++)
                {
                    var seed = _seeds[i];
                    var up = height - 0.6f + 4.8f * Mathf.Repeat(seed.z + frame * 0.09f, 1f);
                    var from = _stage.Seen(new Vector3(seed.x * 1.6f, up, 0.9f + seed.y * 2.9f));
                    _lines.Reach(from, from + Vector3.up * (0.7f + 1.1f * seed.w), 0.02f, 1, _color, 0f);
                }
            }
            else if (frame >= LastPieceFalls && frame < LastPieceFades)
            {
                // The last piece comes down into his open hand and goes out there.
                var left = 1f - Ramp.Up(frame, LastPieceFalls, LastPieceIsCaught);
                var size = 0.11f * (1f - Ramp.Up(frame, LastPieceIsCaught + 4, LastPieceFades));
                var place = body.JointOf(BodyJoint.RightHand).position +
                    new Vector3(0.25f * Mathf.Sin(frame * 0.09f) * left, 0.1f + 1.5f * left, 0f);
                var aside = _stage.World(Vector3.forward) - _stage.World(Vector3.zero);
                for (var i = 0; i < StarPoints; i++)
                {
                    var way = (i % 2 == 0 ? Vector3.up : aside * 0.7f) * (i < 2 ? size : -size);
                    _lines.Reach(place, place + way, size * 0.55f, 1, _color, 0f);
                }
            }

            _lines.Upload(1f);
        }

        /// <summary>From the middle of the kick to the round surface, at this height and side.</summary>
        private static float ToMoon(Vector4 seed)
        {
            var aside = new Vector2(seed.x * 2f, seed.y * 1.8f);
            return MoonfallShots.ToSurface + Radius - Mathf.Sqrt(Radius * Radius - aside.sqrMagnitude);
        }

        /// <summary>A bent line of light, thin at both ends.</summary>
        private void Thread(Vector3 from, Vector3 leaves, Vector3 arrives, Vector3 to, float width, int parts)
        {
            var last = from;
            for (var i = 1; i <= parts; i++)
            {
                var share = i / (float)parts;
                var left = 1f - share;
                var next = from * (left * left * left) + leaves * (3f * left * left * share) +
                    arrives * (3f * left * share * share) + to * (share * share * share);
                _lines.Reach(
                    last, next, width * (0.4f + 0.6f * Mathf.Sin(Mathf.PI * (share - 0.5f / parts))), 1, _color, 0f, isPart: true);
                last = next;
            }
        }

        private void Awake()
        {
            if (_moon == null || _halo == null || _pieces == null || _line == null || _dustMaterial == null)
                throw new MissingReferenceException($"'{name}' misses a part of the moon.");

            _properties = new MaterialPropertyBlock();
            _lightId = Shader.PropertyToID("_Light");
            _crackId = Shader.PropertyToID("_Crack");
            _glowId = Shader.PropertyToID("_Glow");
            _hitId = Shader.PropertyToID("_Hit");
            _depthId = Shader.PropertyToID("_Depth");
            _sinceId = Shader.PropertyToID("_Since");
            _shrinkId = Shader.PropertyToID("_Shrink");
            _lines = new Arcs(transform, _line, PoolSize);
            _dust = new StoneDust(transform, _dustMaterial);
            var dice = new Dice(Seed);
            for (var i = 0; i < _seeds.Length; i++)
                _seeds[i] = new Vector4(dice.Between(-1f, 1f), dice.Between(-1f, 1f), dice.Roll(), dice.Roll());
            Forget();
        }

        private void OnDestroy()
        {
            _lines?.Dispose();
            _dust?.Dispose();
        }
    }
}
