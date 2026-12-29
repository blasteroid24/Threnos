using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The fire of Tamsin's specials: the breath through the lantern, the trail behind it, the slam of Long Haul, and the four
    /// flames of Every Lamp Home that all rush home at once. It only shows what combat did, on combat ticks.
    /// </summary>
    internal sealed class LanternFire : MonoBehaviour
    {
        /// <summary>The breath leaves the lantern this many ticks before it can hit, because it takes that long to get there.</summary>
        internal const int BreathLeadTicks = 6;
        private const int TonguesPerTick = 4;
        private const int BreathLife = 17;

        /// <summary>Meters a tick. With the drag of the air it gets as far as the move does.</summary>
        private const float BreathSpeed = 0.165f;
        private const float BreathScatter = 0.022f;
        private const float BreathRise = -0.004f;
        private static readonly Vector2 BreathSize = new Vector2(0.09f, 0.42f);

        /// <summary>Tongues behind the lantern, one for this many meters.</summary>
        private const float TrailStep = 0.11f;
        private const int MostTrailPerTick = 5;
        private const int TrailLife = 13;
        private const float TrailScatter = 0.006f;
        private static readonly Vector2 TrailSize = new Vector2(0.17f, 0.04f);

        /// <summary>Meters in one tick. Slower than this it only glows.</summary>
        private const float LeastTrail = 0.05f;

        private const int FlameLife = 15;
        private const float FlameRise = 0.012f;
        private const int TicksPerFlame = 2;
        private static readonly Vector2 FlameSize = new Vector2(0.15f, 0.05f);
        private const float FlameGlow = 0.7f;

        /// <summary>All flames reach the target on the frame of the burst.</summary>
        internal const int RushTicks = 9;
        private const float ChestHeight = 1.15f;

        private const int BurstTongues = 34;
        private const float BurstSpeed = 0.13f;
        private static readonly Vector2 BurstSize = new Vector2(0.22f, 0.44f);
        private const int BurstLife = 24;
        private const int SlamTongues = 26;
        private const float SlamSpeed = 0.10f;
        private static readonly Vector2 SlamSize = new Vector2(0.17f, 0.34f);
        private const int SlamLife = 20;

        /// <summary>The floor goes on burning for a moment where a great blow landed.</summary>
        private const int EmberTicks = 40;
        private const float EmberRadius = 0.75f;
        private const int LickTongues = 5;

        /// <summary>A fist of fire before the first round.</summary>
        private const int FistTicks = 30;
        private const int FistHoldsTicks = 16;
        private const int FistBurstTongues = 22;
        private const float FistBurstSpeed = 0.045f;
        private static readonly Vector2 FistBurstSize = new Vector2(0.10f, 0.05f);
        private const int TonguesPerFistTick = 4;
        private const float FistRise = 0.014f;
        private const float FistScatter = 0.010f;
        private static readonly Vector2 FistFlameSize = new Vector2(0.10f, 0.035f);

        /// <summary>A glow is gone after one tick, so one that lasts is made again on each.</summary>
        private const int OneTick = 1;

        /// <summary>For somebody who turned the flashes off.</summary>
        private const float FaintestGlow = 0.25f;

        [SerializeField] private Material _fire;

        private Flames _flames;
        private Vector3 _before;
        private Vector3 _embers;
        private int _emberTicksLeft;

        public bool IsVisible { private get; set; } = true;

        /// <summary>The player's own choice: 0 leaves only a faint glow, 1 is all of it.</summary>
        public float FlashShare { private get; set; } = 1f;

        internal int Burning => _flames.Count;

        public void Forget()
        {
            _flames.Clear();
            _emberTicksLeft = 0;
        }

        /// <summary>Burns once, so the first fire of a fight comes without a pause.</summary>
        public void Rehearse()
        {
            Burst(transform.position + Vector3.up, BurstTongues, BurstSpeed, BurstSize, BurstLife, 1f);
            _flames.Upload();
        }

        /// <summary>Call once per combat tick, after the lantern has its place.</summary>
        /// <param name="body">The middle of the opponent's body, if it is known.</param>
        public void Tick(Fight fight, FighterState side, Vector3 lantern, bool isOut, Vector3? body = null)
        {
            _flames.Tick();
            var target = side.Opponent;
            if (side.Action == FighterAction.Finisher) Finish(fight, side, lantern);
            else if (side.Action == FighterAction.Attack && side.Move.Effect == MoveEffect.Flare) Breathe(fight, side, lantern);
            else if (side.Action == FighterAction.Attack && side.Move.PullTo < 0 && isOut) Trail(lantern, 1f);

            for (var i = 0; i < fight.Events.Count; i++) React(fight.Events[i], side, lantern);
            if (fight.HasNewFrames && ThrowArc.LandsNow(target)) Slam(body ?? GroundSpace.ToWorld(target.Position));
            Smolder();
            _before = lantern;
            _flames.Upload();
        }

        /// <summary>Sets a fist on fire for a moment. Call it before <see cref="Tick"/>.</summary>
        /// <param name="tick">Since it caught fire.</param>
        public void Kindle(int tick, Vector3 fist, Vector3 floor)
        {
            if (tick < 0 || tick >= FistTicks) return;

            var strength = 1f - OpeningScene.Smooth((tick - FistHoldsTicks) / (float)(FistTicks - FistHoldsTicks));
            if (tick == 0)
                for (var i = 0; i < FistBurstTongues; i++) _flames.Blow(fist, Vector3.up * FistRise, FistBurstSpeed, FistBurstSize, FlameLife);
            for (var i = 0; i < TonguesPerFistTick * strength; i++)
                _flames.Blow(fist, Vector3.up * FistRise, FistScatter, FistFlameSize, FlameLife);

            // The tick that comes right after takes one of the two.
            Glow(fist, 0.22f + 0.2f * strength, strength, 2 * OneTick);
            _flames.LightFloor(floor, 1.2f, Dim(0.7f * strength), 2 * OneTick);
        }

        private void Awake() => _flames = new Flames(_fire);

        private void OnDestroy() => _flames?.Dispose();

        private void LateUpdate()
        {
            if (IsVisible) _flames.Draw(gameObject.layer);
        }

        private void React(in CombatEvent hit, FighterState side, Vector3 lantern)
        {
            if (hit.By != side || !hit.Move.IsSpecial) return;

            var chest = GroundSpace.ToWorld(side.Opponent.Position) + Vector3.up * ChestHeight;
            if (hit.Kind == CombatEventKind.FinisherBurst) Explode(chest);
            else if (hit.Kind is CombatEventKind.HitLanded or CombatEventKind.FinisherStrike or CombatEventKind.FinisherStarted)
                // Whoever is thrown is on the other side already, but the lantern still holds them where they are seen.
                Burst(hit.Move.PullTo < 0 ? lantern : chest, LickTongues, BurstSpeed * 0.5f, FlameSize * 1.4f, FlameLife, 0.6f);
        }

        /// <summary>First the lantern flares up, then a stream goes out along the line of the move.</summary>
        private void Breathe(Fight fight, FighterState side, Vector3 lantern)
        {
            var frames = side.Move.Frames;
            var starts = frames.FirstActiveFrame - BreathLeadTicks;
            var ends = frames.Startup + frames.Active - BreathLeadTicks / 2;
            if (side.Frame > ends) return;

            if (side.Frame < starts)
            {
                Glow(lantern, 0.6f, 0.9f * side.Frame / starts, OneTick);
                return;
            }

            Glow(lantern, 0.8f, 1f, OneTick);
            _flames.LightFloor(lantern + Ahead(side) * 0.7f, 1.7f, Dim(0.5f), OneTick);
            // The fire that is out burns on through a freeze, but no more comes.
            if (!fight.HasAdvanced) return;

            var way = Ahead(side) * BreathSpeed + Vector3.up * BreathRise;
            for (var i = 0; i < TonguesPerTick; i++)
                _flames.Blow(lantern + way * (i / (float)TonguesPerTick), way, BreathScatter, BreathSize, BreathLife);
        }

        private void Finish(Fight fight, FighterState side, Vector3 lantern)
        {
            var finisher = side.Data.Finisher;
            if (side.Frame >= finisher.BurstFrame) return;

            var ground = GroundSpace.ToWorld(side.Opponent.Position);
            var outward = Ahead(side);
            Trail(lantern, 1f);
            Glow(lantern, FlameGlow, 0.7f, OneTick);
            var chest = ground + Vector3.up * ChestHeight;
            var rushes = 1f - (finisher.BurstFrame - side.Frame) / (float)RushTicks;
            for (var i = 0; i < Mathf.Min(finisher.Strikes, LanternSwings.FlameCount); i++)
            {
                var since = side.Frame - LanternSwings.FlameFrame(finisher, i);
                if (since < 0) break;

                var place = LanternSwings.FlameAt(i, ground, outward);
                if (since == 0) Burst(place, LickTongues, BurstSpeed * 0.3f, FlameSize, FlameLife, 0.5f);
                if (rushes > 0f)
                {
                    var from = Vector3.Lerp(place, chest, Faster(rushes - 1f / RushTicks));
                    Trail(from, Vector3.Lerp(place, chest, Faster(rushes)), 1.2f);
                    continue;
                }

                Glow(place, FlameGlow, 0.55f + 0.12f * _flames.Roll(), OneTick);
                _flames.LightFloor(place, 1f, Dim(0.25f), OneTick);
                if (fight.HasAdvanced && (side.Frame + i) % TicksPerFlame == 0)
                    _flames.Blow(place + Vector3.down * 0.1f, Vector3.up * FlameRise, 0.003f, FlameSize, FlameLife);
            }
        }

        private void Trail(Vector3 lantern, float share) => Trail(_before, lantern, share);

        private void Trail(Vector3 from, Vector3 to, float share)
        {
            var length = Vector3.Distance(from, to);
            // After a reset it is somewhere else at once.
            if (length < LeastTrail || length > 1.5f) return;

            var count = Mathf.Min(MostTrailPerTick, Mathf.CeilToInt(length / TrailStep));
            for (var i = 0; i < count; i++)
                _flames.Blow(
                    Vector3.Lerp(from, to, (i + 1f) / count), (to - from) * 0.12f, TrailScatter, TrailSize * share, TrailLife);
        }

        private void Explode(Vector3 chest)
        {
            Burst(chest, BurstTongues, BurstSpeed, BurstSize, BurstLife, 1f);
            Ring(chest, SlamTongues, SlamSpeed, SlamSize, SlamLife);
            _flames.LightFloor(chest, 3.4f, Dim(0.9f), BurstLife * 2);
            Ignite(chest);
        }

        private void Slam(Vector3 ground)
        {
            ground.y = 0f;
            Ring(ground, SlamTongues, SlamSpeed, SlamSize, SlamLife);
            Burst(ground + Vector3.up * 0.25f, SlamTongues / 2, SlamSpeed, SlamSize, SlamLife, 0.8f);
            _flames.LightFloor(ground, 2.5f, Dim(0.8f), BurstLife);
            Ignite(ground);
        }

        /// <summary>To all sides and up.</summary>
        private void Burst(Vector3 from, int tongues, float speed, Vector2 size, int life, float glow)
        {
            Glow(from, size.y * 4.5f, glow, life / 2);
            for (var i = 0; i < tongues; i++)
            {
                var way = new Vector3(_flames.Roll() * 2f - 1f, _flames.Roll() * 1.6f - 0.5f, _flames.Roll() * 2f - 1f);
                _flames.Blow(from, way * speed, speed * 0.2f, size, life);
            }
        }

        /// <summary>Along the floor, away from the middle.</summary>
        private void Ring(Vector3 middle, int tongues, float speed, Vector2 size, int life)
        {
            middle.y = 0.1f;
            for (var i = 0; i < tongues; i++)
            {
                var way = Quaternion.AngleAxis(360f * i / tongues, Vector3.up) * Vector3.forward;
                _flames.Blow(middle + way * 0.2f, way * speed, speed * 0.15f, size, life);
            }
        }

        private void Ignite(Vector3 place)
        {
            _embers = new Vector3(place.x, 0.06f, place.z);
            _emberTicksLeft = EmberTicks;
        }

        private void Smolder()
        {
            if (_emberTicksLeft == 0) return;

            _emberTicksLeft--;
            var left = _emberTicksLeft / (float)EmberTicks;
            var way = Quaternion.AngleAxis(360f * _flames.Roll(), Vector3.up) * Vector3.forward;
            _flames.Blow(
                _embers + way * (EmberRadius * _flames.Roll()), Vector3.up * 0.008f, 0.003f, FlameSize * (0.4f + 0.7f * left), FlameLife);
        }

        private void Glow(Vector3 place, float size, float strength, int life) => _flames.Glow(place, size, Dim(strength), life);

        private float Dim(float strength) => strength * Mathf.Lerp(FaintestGlow, 1f, FlashShare);

        private static float Faster(float share) => Mathf.Clamp01(share) * Mathf.Clamp01(share);

        private static Vector3 Ahead(FighterState side)
        {
            var way = side.Action == FighterAction.Attack
                ? GroundSpace.ToWorld(side.Aim)
                : GroundSpace.ToWorld(side.Opponent.Position) - GroundSpace.ToWorld(side.Position);
            return way.normalized;
        }
    }
}
