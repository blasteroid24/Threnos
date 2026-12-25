using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>What a hit throws off: a small glint that is gone at once, and dust under a heavy one. Sparks are for
    /// specials and knockouts. Also the streak behind a strike and Needle Step's line. Everything is made once and
    /// reused, and moves on combat ticks.</summary>
    internal sealed class HitEffects : MonoBehaviour
    {
        private const int PoolSize = 48;
        private const int LineTicks = 24;
        private const int HeavyHitStop = 8;
        private const int StreakTicks = 6;
        private const float TowardView = 0.25f;

        /// <summary>A hit must still be seen by someone who turned the flashes off.</summary>
        private const float FaintestFlash = 0.2f;
        private const float FlashSize = 0.6f;
        private const float LargestFlash = 0.85f;
        private const float KnockoutFlash = 1.1f;
        private const float BurstFlash = 1.6f;
        private const int FlashTicks = 6;

        /// <summary>From this freeze on a hit is one of the great ones, and raises more dust.</summary>
        private const int GreatHitStop = 12;

        /// <summary>For a special with the freeze of a heavy hit.</summary>
        private const int SpecialSparks = 14;
        private const int KnockoutSparks = 26;
        private const float SparkSpeed = 8f;
        private const float SparkSpread = 0.5f;
        private const float SpecialSpread = 1.2f;

        /// <summary>How much the sparks follow the fist or foot, and not only the line to the target.</summary>
        private const float FollowsLimb = 0.9f;

        /// <summary>Electricity of a hit with the freeze of a heavy one. A special gives off more, and it reaches farther.</summary>
        private const int HitArcs = 5;
        private const float HitArcLength = 0.26f;
        private const float HitArcWidth = 0.022f;
        private const int HitArcTicks = 12;
        private const int SpecialArcs = 9;
        private const float SpecialArcLength = 0.5f;
        private const float SpecialArcWidth = 0.034f;
        private const int SpecialArcTicks = 20;
        private const float WeakestDischarge = 0.6f;

        /// <summary>The light where a lightning meets the floor swells and fades. It is never on and off.</summary>
        private const float LightningStart = 0.7f;
        private const float LightningEnd = 1.7f;
        private const int LightningTicks = 30;

        private const int DustTicks = 40;
        private const float DustHeight = 0.12f;
        private const float DustDrift = 0.75f;
        private const float RehearsalDistance = 3f;

        /// <summary>Rings along the way of a returned strike, so it reads as sound and not as a beam.</summary>
        private const int AnswerRings = 4;
        private const int FaintAnswerRings = 2;

        /// <summary>Meters across, for the ring at the hand. Each next one is wider.</summary>
        private const float AnswerRing = 0.3f;
        private const float AnswerRingGrowth = 0.2f;

        /// <summary>How thick the line of the weakest stored hit is, against that of the strongest.</summary>
        private const float FaintAnswer = 0.35f;

        /// <summary>Meters across. The rest of a catch happens on the arm.</summary>
        private const float CatchRing = 0.7f;
        private const float SwallowRing = 0.32f;

        /// <summary>Meters above the floor. Whoever is hit there folds over it.</summary>
        private const float SoundHeight = 1.05f;
        private const int SwallowTicks = 16;
        private const int TollTicks = 26;

        [SerializeField] private MeshRenderer _quadPrefab;
        [SerializeField] private Material _flash;
        [SerializeField, Tooltip("Specials only.")] private Material _pulse;
        [SerializeField] private Material _dust;
        [SerializeField] private Material _spark;
        [SerializeField, Tooltip("Only for a fighter whose hits give off electricity.")] private Material _arc;
        [SerializeField] private LineRenderer _trail;
        [SerializeField] private LineRenderer _needleLine;
        [SerializeField] private Color _amber = new Color(1f, 0.6f, 0.12f);
        [SerializeField] private Color _teal = new Color(0.05f, 0.72f, 0.68f);
        [SerializeField, Tooltip("The opponent's specials.")]
        private Color _ember = new Color(0.95f, 0.24f, 0.08f);
        [SerializeField, Tooltip("The light where a strike lands.")]
        private Color _glint = new Color(0.86f, 0.92f, 1f);
        [SerializeField] private Color _dustColor = new Color(0.56f, 0.52f, 0.46f);

        private readonly Effect[] _effects = new Effect[PoolSize];
        private Traces _fighterTraces;
        private Traces _opponentTraces;
        private Sparks _sparks;
        private Arcs _arcs;
        private MaterialPropertyBlock _properties;
        private int _colorId;
        private int _ageId;
        private int _seedId;
        private int _next;
        private int _seed;

        /// <summary>The color of the player's specials.</summary>
        public Color FighterColor
        {
            get => _fighterTraces.Color;
            set => _fighterTraces.Color = value;
        }

        /// <summary>Whether the player's finisher ends in fire, which the fighter brings along. Then it needs no other burst.</summary>
        public bool FighterBurns { private get; set; }

        /// <summary>Whether the player's hits give off electricity, in <see cref="FighterColor"/>.</summary>
        public bool FighterIsElectric { private get; set; }

        /// <summary>Whether the player's specials are rock. The fighter brings the splinters along, so no sparks fly.</summary>
        public bool FighterIsOfStone { private get; set; }

        /// <summary>Whether the player's specials are paper. The fighter brings the scraps along, so no sparks fly.</summary>
        public bool FighterIsOfPaper { private get; set; }

        /// <summary>Where the player's paper bomb is, or was when it burst.</summary>
        public Vector3 FighterBombPoint { private get; set; }

        /// <summary>The player's own choice: 0 leaves only a faint flash, 1 is all of it.</summary>
        public float FlashShare { get; set; } = 1f;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _colorId = Shader.PropertyToID("_BaseColor");
            _ageId = Shader.PropertyToID("_Age");
            _seedId = Shader.PropertyToID("_Seed");
            for (var i = 0; i < PoolSize; i++) _effects[i].Renderer = MakeQuad(_flash);
            _sparks = new Sparks(transform, _spark);
            _arcs = new Arcs(transform, _arc);

            // The opponent draws with copies of the player's lines.
            _opponentTraces = new Traces(Instantiate(_trail, transform), Instantiate(_needleLine, transform), _ember);
            _fighterTraces = new Traces(_trail, _needleLine, _teal);
        }

        private void OnDestroy()
        {
            _sparks?.Dispose();
            _arcs?.Dispose();
        }

        /// <summary>How strong a light may be. A hit is still seen without flashes, only fainter.</summary>
        /// <param name="flashShare">The player's own choice, 0 to 1.</param>
        public static float LightLeft(float flashShare) => Mathf.Lerp(FaintestFlash, 1f, flashShare);

        public void ResetTo(Fight fight)
        {
            for (var i = 0; i < PoolSize; i++)
            {
                _effects[i].TicksLeft = 0;
                _effects[i].Renderer.enabled = false;
            }

            _sparks.Clear();
            _arcs.Clear();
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

            _sparks.Tick();
            _arcs.Tick();
            BeginTick(fight, fight.Fighter, _fighterTraces, fighterStrike);
            BeginTick(fight, fight.Opponent, _opponentTraces, opponentStrike);
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var combatEvent = fight.Events[i];
                var isPlayers = combatEvent.By == fight.Fighter;
                React(
                    fight, combatEvent, isPlayers ? _fighterTraces : _opponentTraces,
                    combatEvent.IsByBomb ? FighterBombPoint : isPlayers ? fighterStrike : opponentStrike, TowardCamera(combatEvent.By.Opponent, camera));
            }

            EndTick(fight.Fighter, _fighterTraces);
            EndTick(fight.Opponent, _opponentTraces);
            _arcs.Upload(LightLeft(FlashShare));
        }

        /// <summary>Turns everything to the camera. Call once per rendered frame.</summary>
        public void ShowFrame(Camera camera) => DrawEffects(camera);

        /// <summary>
        /// Draws every look once in front of the camera, for the loading screen. The graphics driver prepares each one the
        /// first time it is drawn, which would otherwise hold up the first hit of a fight. <see cref="ResetTo"/> takes them away.
        /// </summary>
        public void Rehearse(Camera camera)
        {
            var view = camera.transform;
            var at = view.position + view.forward * RehearsalDistance;
            Add(_flash, at, Vector3.right, _glint, 1f, 1f, HeavyHitStop);
            AddPulse(at, _teal, 1f, 1f, HeavyHitStop);
            Add(_dust, at, Vector3.right, _dustColor, 1f, 1f, HeavyHitStop);
            _sparks.Throw(at, Vector3.up, SparkSpread, SpecialSparks, SparkSpeed, _amber);
            _arcs.Strike(at, at + view.up, HitArcWidth, HitArcTicks, _teal);
            _arcs.Upload(1f);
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
                var turn = facing * Quaternion.Euler(0f, 0f, AngleOnScreen(effect.Direction, camera.transform));
                effect.Renderer.transform.SetPositionAndRotation(effect.Position + effect.Drift * grown, turn);
                effect.Renderer.transform.localScale =
                    Vector3.one * Mathf.Lerp(effect.StartSize, effect.EndSize, grown);
                var strength = effect.IsLight ? LightLeft(FlashShare) : 1f;
                Paint(effect.Renderer, effect.Color, (1f - age * age) * strength, age, effect.Seed);
            }

            _sparks.Draw(camera);
        }

        public static Vector3 TowardCamera(FighterState target, Camera camera)
        {
            var direction = camera.transform.position - GroundSpace.ToWorld(target.Position);
            direction.y = 0f;
            return direction.normalized;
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
                    // The snap travels: its swell is just wide enough to reach the target.
                    AddPulse(strikePoint, special, 0.1f, through.magnitude * 2.2f, 22);
                    Add(_flash, strikePoint, Vector3.up, special, FlashSize, FlashSize, FlashTicks);
                    break;
                case CombatEventKind.HitLanded when combatEvent.Move.Effect == MoveEffect.Return:
                    // Whoever is hit on the same tick is reeling already, so nothing has shown the sound going out.
                    if (side.Action != FighterAction.Attack) LetSoundOut(side, combatEvent.Move, by, strikePoint);
                    var met = SoundEnd(side, combatEvent.Move) + towardCamera * TowardView;
                    StrikeSpecial(met, through, special, Mathf.Lerp(FaintAnswer, 1f, StoredShare(side)));
                    if (target.Health == 0 && !target.IsDummy) ShowKnockout(met, through, ground);
                    break;
                case CombatEventKind.HitStored:
                    // The sound of the blow is drawn in. One that was caught is seen running up the arm instead.
                    if (!WasCaught(fight))
                        AddPulse(
                            MarkPoints.World(side, 0, towardCamera), special, SwallowRing, 0.1f, SwallowTicks);
                    break;
                case CombatEventKind.HitCaught:
                    AddPulse(point, special, 0.15f, CatchRing, SwallowTicks);
                    Glint(point, through, special, 0.6f);
                    RaiseDust(GroundSpace.ToWorld(side.Position), Vector3.zero, 4, 1.1f);
                    break;
                case CombatEventKind.StoredHitLost when combatEvent.Move != null:
                    _sparks.Throw(
                        MarkPoints.World(side, 0, towardCamera), Vector3.up, SpecialSpread, SpecialSparks / 2,
                        SparkSpeed * 0.5f, special);
                    break;
                case CombatEventKind.HitLanded:
                    // The freeze grows through a combo, and the light with it.
                    var strength = fight.HitStop / (float)HeavyHitStop;
                    if (combatEvent.Move.Effect == MoveEffect.PassThrough)
                    {
                        // The streak would stretch right through the target.
                        by.Ribbon.Clear();
                        DrawNeedle(side, by);
                    }

                    var way = through.normalized + by.StrikeWay.normalized * FollowsLimb;
                    if (combatEvent.Move.IsSpecial && !IsOfStone(by) && !IsOfPaper(by)) StrikeSpecial(point, way, special, strength);
                    else Glint(point, way, _glint, strength);
                    Discharge(by, point, way, strength, combatEvent.Move.IsSpecial);
                    if (target.Health == 0 && !target.IsDummy) ShowKnockout(point, way, ground);
                    else if (fight.HitStop >= GreatHitStop) RaiseDust(ground, through, 4, 1.2f);
                    else if (fight.HitStop >= HeavyHitStop) RaiseDust(ground, through, 3, 0.8f);

                    break;
                case CombatEventKind.HitBlocked:
                    // As small as the lightest hit: it stopped here.
                    Glint(point, through, _glint, 0f);
                    break;
                case CombatEventKind.MarkBurst:
                    // The mark is already gone from the count, so the count is its place in the row.
                    BurstMark(
                        MarkPoints.World(target, target.Marks, towardCamera), 0.9f + 0.15f * combatEvent.Index, special);
                    break;
                case CombatEventKind.FinisherStarted:
                    if (IsOfPaper(by)) Glint(point, through, _glint, 1f);
                    else StrikeSpecial(point, through, special, 1.5f);
                    Discharge(by, point, through, 1f, true);
                    RaiseDust(ground, through, 4, 1.2f);
                    break;
                case CombatEventKind.FinisherStrike when IsOfStone(by) || IsOfPaper(by):
                    Glint(point, through, _glint, 1f);
                    break;
                case CombatEventKind.FinisherStrike:
                    StrikeSpecial(point, through, special, 1f);
                    Discharge(by, point, through, 1f, true);
                    break;
                case CombatEventKind.FinisherBurst when FighterBurns && by == _fighterTraces:
                    RaiseDust(ground, Vector3.zero, 5, 1.5f);
                    break;
                case CombatEventKind.FinisherBurst when IsOfPaper(by):
                    Glint(point, through, _glint, 1f);
                    RaiseDust(ground, Vector3.zero, 6, 1.6f);
                    break;
                case CombatEventKind.FinisherBurst when IsOfStone(by):
                    // No light: the weight of the stone is the blow.
                    RaiseDust(ground, Vector3.zero, 6, 1.8f);
                    break;
                case CombatEventKind.FinisherBurst when IsElectric(by):
                    // The lightning comes with the floor, a moment later.
                    StrikeSpecial(point, Vector3.down, special, 1.5f);
                    Discharge(by, point, Vector3.down, 1f, true);
                    break;
                case CombatEventKind.FinisherBurst:
                    // A fighter who stores hits leaves no marks that could burst.
                    for (var i = 0; side.Data.Store == null && i < FighterState.MostMarks; i++)
                        BurstMark(MarkPoints.World(target, i, towardCamera), 1.1f, special);
                    var chest = MarkPoints.World(target, 0, towardCamera);
                    Add(_flash, chest, Vector3.right, special, BurstFlash, BurstFlash, 10);
                    AddPulse(chest, special, 0.4f, 4.6f, 36);
                    RaiseDust(ground, Vector3.zero, 5, 1.5f);
                    break;
            }
        }

        /// <param name="strength">1 for a hit with the freeze of a heavy one.</param>
        private void Glint(Vector3 point, Vector3 way, Color color, float strength)
        {
            var size = Mathf.Min(LargestFlash, FlashSize * (0.6f + 0.4f * strength));
            Add(_flash, point, way, color, size, size, FlashTicks);
        }

        /// <param name="strength">1 for a hit with the freeze of a heavy one.</param>
        private void StrikeSpecial(Vector3 point, Vector3 way, Color color, float strength)
        {
            Glint(point, way, color, strength);
            _sparks.Throw(point, way, SparkSpread, Mathf.RoundToInt(SpecialSparks * strength), SparkSpeed, color);
        }

        /// <summary>The electricity that jumps off a hit, for a fighter who has it.</summary>
        /// <param name="strength">1 for a hit with the freeze of a heavy one.</param>
        private void Discharge(Traces by, Vector3 point, Vector3 way, float strength, bool isSpecial)
        {
            if (!IsElectric(by)) return;

            var share = Mathf.Clamp(strength, WeakestDischarge, 1f);
            if (isSpecial)
                _arcs.Discharge(
                    point, way, SpecialArcs, SpecialArcLength * share, SpecialArcWidth, SpecialArcTicks, by.Color);
            else
                _arcs.Discharge(
                    point, way, Mathf.RoundToInt(HitArcs * share), HitArcLength * share, HitArcWidth, HitArcTicks, by.Color);
        }

        private bool IsElectric(Traces by) => FighterIsElectric && by == _fighterTraces;

        private bool IsOfStone(Traces by) => FighterIsOfStone && by == _fighterTraces;

        private bool IsOfPaper(Traces by) => FighterIsOfPaper && by == _fighterTraces;

        private void ShowKnockout(Vector3 point, Vector3 way, Vector3 ground)
        {
            Add(_flash, point, way, _glint, KnockoutFlash, KnockoutFlash, 10);
            _sparks.Throw(point, way, SpecialSpread, KnockoutSparks, SparkSpeed * 1.2f, _amber);
            RaiseDust(ground, way, 5, 1.4f);
        }

        private void BurstMark(Vector3 point, float size, Color color)
        {
            Add(_flash, point, Vector3.up, color, size, size, FlashTicks + 2);
            _sparks.Throw(point, Vector3.up * 0.4f, SpecialSpread, SpecialSparks / 2, SparkSpeed * 0.7f, color);
        }

        private void AddPulse(Vector3 point, Color color, float startSize, float endSize, int life) =>
            Add(_pulse, point, Vector3.right, color, startSize, endSize, life);

        /// <summary>Puffs in a ring around the feet, pushed along with the blow.</summary>
        private void RaiseDust(Vector3 ground, Vector3 push, int puffs, float size)
        {
            push.y = 0f;
            push = push.normalized * (DustDrift * 0.6f);
            for (var i = 0; i < puffs; i++)
            {
                var outward = Quaternion.Euler(0f, 360f * i / puffs + _seed * 11f, 0f) * Vector3.forward;
                Add(
                    _dust, ground + outward * 0.12f + Vector3.up * DustHeight, Vector3.right, _dustColor, size * 0.3f, size,
                    DustTicks, outward * (DustDrift * size) + push + Vector3.up * (0.14f * size));
            }
        }

        private void Add(
            Material material, Vector3 position, Vector3 direction, Color color, float startSize, float endSize,
            int life, Vector3 drift = default)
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
            effect.Drift = drift;
            effect.IsLight = material == _flash || material == _pulse;
            effect.Renderer.sharedMaterial = material;
            effect.Renderer.enabled = true;
        }

        private void BeginTick(Fight fight, FighterState side, Traces traces, Vector3 strikePoint)
        {
            if (fight.HasAdvanced && side.Action == FighterAction.Down && side.Frame == FallPath.LandTickOf(side))
            {
                var isThrown = GrabThrow.LandsNow(fight, side);
                RaiseDust(GroundSpace.ToWorld(side.Position), Vector3.zero, isThrown ? 5 : 3, isThrown ? 1.5f : 1.1f);
            }

            if (fight.HasAdvanced && FighterIsElectric && side == fight.Fighter && FallPath.SlamsNow(side))
            {
                var ground = GroundSpace.ToWorld(side.Opponent.Position);
                Add(_flash, ground, Vector3.right, _fighterTraces.Color, LightningStart, LightningEnd, LightningTicks);
                RaiseDust(ground, Vector3.zero, 6, 1.6f);
            }

            traces.FollowLimb(strikePoint, fight.HitStop > 0);
            if (fight.HasAdvanced && side.Action == FighterAction.Attack && side.Frame == side.Move.Frames.FirstActiveFrame)
                LetSoundOut(side, side.Move, traces, strikePoint);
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
                FighterAction.Attack =>
                    side.Move.Effect is not (
                        MoveEffect.Detonate or MoveEffect.Return or MoveEffect.Catch or MoveEffect.Flare or
                        MoveEffect.Recall or MoveEffect.Rocks or
                        MoveEffect.Grab or MoveEffect.Toss or MoveEffect.Burst or MoveEffect.Blades) &&
                    side.Frame > side.Move.Frames.Startup - StreakTicks &&
                    side.Frame <= side.Move.Frames.FirstActiveFrame,
                // There the plates strike, from all sides, or the floor does, or paper.
                FighterAction.Finisher => !IsElectric(traces) && !IsOfStone(traces) && !IsOfPaper(traces) &&
                    StrikesSoon(side.Data.Finisher, side.Frame),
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

        /// <summary>How far the returned strike gets: to the front of the other's body, or as far as it reaches.</summary>
        /// <param name="move">Passed in, because whoever is hit on the same tick has no move any more.</param>
        private static Vector3 SoundEnd(FighterState side, MoveData move)
        {
            var box = move.Hit.Box;
            var radius = side.Opponent.Data.Movement.HurtRadius;
            var (ahead, aside) = side.Position.Locate(side.Opponent.Position, side.Aim);
            var meets = ahead > 0 && ahead - radius < box.Reach && aside <= radius + box.Width;
            var length = (meets ? ahead - radius : box.Reach) * GroundSpace.MetersPerUnit;
            return GroundSpace.ToWorld(side.Position) + GroundSpace.ToWorld(side.Aim).normalized * length +
                Vector3.up * SoundHeight;
        }

        /// <summary>How strong the hit is that goes back, 0 to 1.</summary>
        private static float StoredShare(FighterState side) =>
            side.Data.Store == null ? 1f : Mathf.Clamp01(side.Returned / (float)side.Data.Store.Most);

        private static bool WasCaught(Fight fight)
        {
            for (var i = 0; i < fight.Events.Count; i++)
                if (fight.Events[i].Kind == CombatEventKind.HitCaught) return true;
            return false;
        }

        private static bool HitsAllAround(HitBox box) => box.Width >= box.Reach;

        /// <summary>What a move of sound looks like on the frame it goes off, whether it hits somebody or not.</summary>
        private void LetSoundOut(FighterState side, MoveData move, Traces traces, Vector3 hand)
        {
            var place = GroundSpace.ToWorld(side.Position);
            if (move.Effect == MoveEffect.Return)
            {
                var from = hand;
                var end = SoundEnd(side, move);
                var share = StoredShare(side);
                DrawLine(traces, from, end, Mathf.Lerp(FaintAnswer, 1f, share));
                var rings = Mathf.RoundToInt(Mathf.Lerp(FaintAnswerRings, AnswerRings, share));
                for (var i = 0; i < rings; i++)
                    AddPulse(
                        Vector3.Lerp(from, end, i / (rings - 1f)), traces.Color, 0.1f,
                        (AnswerRing + AnswerRingGrowth * i) * Mathf.Lerp(0.7f, 1.3f, share), SwallowTicks + 2 * i);
                Glint(from, end - from, traces.Color, share);
            }
            else if (HitsAllAround(move.Hit.Box))
            {
                AddPulse(place + Vector3.up * DustHeight, traces.Color, 0.4f, 3.4f, TollTicks);
                Add(_flash, hand, Vector3.up, traces.Color, FlashSize, FlashSize, FlashTicks);
                RaiseDust(place, Vector3.zero, 6, 1.5f);
            }
        }

        private void DrawNeedle(FighterState side, Traces traces)
        {
            var height = Vector3.up * 1.2f;
            DrawLine(traces, GroundSpace.ToWorld(side.Position) + height, traces.Before + height);
        }

        /// <param name="width">1 for the usual one.</param>
        private void DrawLine(Traces traces, Vector3 from, Vector3 end, float width = 1f)
        {
            _properties.Clear();
            _properties.SetColor(_colorId, traces.Color);
            traces.Line.SetPropertyBlock(_properties);
            traces.Line.SetPosition(0, from);
            traces.Line.SetPosition(1, end);
            traces.Line.enabled = true;
            traces.LineTicksLeft = LineTicks;
            traces.LineWidth = width;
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
            public Color Color;
            public Vector3 Before;
            private Vector3 _limb;
            public int LineTicksLeft;
            public float LineWidth = 1f;

            /// <summary>How the fist or foot moved on the last tick outside a freeze.</summary>
            public Vector3 StrikeWay { get; private set; }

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

            public void FollowLimb(Vector3 place, bool isFrozen)
            {
                if (!isFrozen || StrikeWay == Vector3.zero) StrikeWay = place - _limb;
                _limb = place;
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

                Line.widthMultiplier = _lineWidth * LineWidth * LineTicksLeft / LineTicks;
                LineTicksLeft--;
                if (LineTicksLeft == 0) Line.enabled = false;
            }
        }

        private struct Effect
        {
            public MeshRenderer Renderer;
            public Vector3 Position;
            public Vector3 Direction;
            public Vector3 Drift;
            public Color Color;
            public float StartSize;
            public float EndSize;
            public float Seed;
            public int Life;
            public int TicksLeft;
            public bool IsLight;
        }
    }
}
