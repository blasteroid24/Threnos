using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The stones, the dust and the end of The Last Arch. What stands there follows from the frame of the finisher.</summary>
    internal sealed class LastArch
    {
        private const int MostStrikes = 4;
        private const float StoneDepth = 0.56f;
        private const float KeystoneTall = 0.6f;

        /// <summary>What a joint takes away from the wedges, or their crooked faces would cut into each other.</summary>
        private const float Joint = 0.012f;

        /// <summary>The body lies in the middle, so the pieces fly out to all sides and none falls on it.</summary>
        private const float FlyOut = 1.6f;
        private const float FlyApart = 2.6f;

        /// <summary>On the far side they have to get past the head of whoever falls that way.</summary>
        private const float FlyPast = 4.2f;
        private const float FallFaster = 1.2f;
        // Gone when both stand again, so that nobody fights between the stones.
        private const int Life = 62;
        private const int CrackLife = 190;

        /// <summary>In the silence only dust falls.</summary>
        private const int DustEvery = 7;

        /// <summary>For the camera, in meters: the top of the arch and some air.</summary>
        private const float Headroom = 1.1f;
        private const int LooksBackUp = 34;

        /// <summary>The light in the stones swells through the silence, from this to all of it.</summary>
        private const float CalmLight = 0.5f;

        /// <summary>This long after the keystone they hit the floor, and it cracks.</summary>
        private const int FloorTicks = 6;

        private readonly Rubble _rubble;
        private readonly FloorCracks _cracks;
        private readonly StoneDust _dust;
        private readonly RockShape[][] _stones = new RockShape[MostStrikes][];
        private readonly RockShape _keystone;
        private readonly Dice _dice = new Dice(40961);
        private readonly bool[] _stands = new bool[MostStrikes];
        private readonly Pose[][] _poses = new Pose[MostStrikes][];
        private bool _keystoneStands;
        private int _lastFrame;
        private Vector3 _center;
        private Vector3 _away;

        public LastArch(Rubble rubble, FloorCracks cracks, StoneDust dust)
        {
            _rubble = rubble;
            _cracks = cracks;
            _dust = dust;
            for (var strike = 0; strike < MostStrikes; strike++)
            {
                _stones[strike] = new RockShape[ArchPath.StonesOf(strike)];
                _poses[strike] = new Pose[_stones[strike].Length];
                for (var i = 0; i < _stones[strike].Length; i++)
                {
                    var seed = (uint)(2203 + 977 * strike + 311 * i);
                    _stones[strike][i] = strike < ArchPath.Sides
                        ? RockShape.Carve(seed, new Vector3(ArchPath.Thickness, ArchPath.PillarHeight - Joint, StoneDepth), 8, 13, 0.1f)
                        : Wedge(seed, ArchPath.WedgeAngle / 2f, ArchPath.Radius, ArchPath.Thickness, StoneDepth, 6);
                }
            }

            _keystone = Wedge(8821, ArchPath.HalfKeystoneAngle, ArchPath.KeystoneRadius, KeystoneTall, StoneDepth + 0.08f, 7);
        }

        /// <summary>A stone whose two joints point at the middle of the circle.</summary>
        private static RockShape Wedge(uint seed, float halfAngle, float radius, float tall, float deep, int cells) =>
            RockShape.Carve(
                seed, new Vector3(2f * radius * Mathf.Tan(halfAngle * Mathf.Deg2Rad) - Joint, tall, deep), cells, 9, 0.08f, halfAngle);

        /// <summary>Whether a stone struck on this tick.</summary>
        public bool HasHit { get; private set; }

        /// <summary>Where that was.</summary>
        public Vector3 Place { get; private set; }

        /// <summary>Meters above the heads that have to be in the picture.</summary>
        public float NeedsAbove { get; private set; }

        public void Forget()
        {
            for (var i = 0; i < MostStrikes; i++) _stands[i] = false;
            _keystoneStands = false;
            _lastFrame = 0;
            HasHit = false;
            NeedsAbove = 0f;
        }

        /// <param name="frame">The frame to show, which in slow motion can lie between two.</param>
        /// <param name="from">Where he is shown.</param>
        public void Tick(FighterState side, float frame, Vector3 from)
        {
            HasHit = false;
            NeedsAbove = 0f;
            if (side.Action != FighterAction.Finisher)
            {
                // Whatever ended it, nothing may stay in the air.
                for (var i = 0; i < MostStrikes; i++) Fall(i);
                Forget();
                return;
            }

            var finisher = side.Data.Finisher;
            if (side.Frame < _lastFrame) Forget();
            _center = GroundSpace.ToWorld(side.Opponent.Position);
            var away = _center - from;
            away.y = 0f;
            if (away.sqrMagnitude > 0.01f) _away = away.normalized;
            NeedsAbove = side.Frame < finisher.BurstFrame + LooksBackUp ? Headroom : 0f;

            var swell = Mathf.InverseLerp(finisher.LastStrike, finisher.BurstFrame, frame);
            for (var i = 0; i < Mathf.Min(finisher.Strikes, MostStrikes); i++)
            {
                if (frame >= ArchPath.FallsOn(finisher, i))
                {
                    Fall(i);
                    continue;
                }

                for (var stone = 0; stone < _stones[i].Length; stone++)
                {
                    if (!ArchPath.IsThere(finisher, i, stone, frame)) continue;

                    _poses[i][stone] = PoseOf(finisher, i, stone, frame);
                    _rubble.Show(_stones[i][stone], _poses[i][stone], Mathf.Lerp(CalmLight, 1f, swell));
                }

                if (Passes(side, ArchPath.RisesOn(finisher, i))) OpenTheFloor(i);
                if (!Passes(side, finisher.FirstStrike + i * finisher.StrikeGap)) continue;

                _stands[i] = true;
                Strike(i);
            }

            if (side.Frame > finisher.LastStrike && side.Frame < finisher.BurstFrame && side.Frame != _lastFrame &&
                side.Frame % DustEvery == 0)
                LetDustFall();
            Drop(side, finisher, frame);
            _lastFrame = side.Frame;
        }

        private bool Passes(FighterState side, int frame) => _lastFrame < frame && side.Frame >= frame;

        private Pose PoseOf(FinisherData finisher, int strike, int stone, float frame)
        {
            var (outward, height, aside, angle) = ArchPath.StoneAt(finisher, strike, stone, frame);
            var way = _away * ArchPath.SideOf(strike);
            // On the same side for both halves.
            var beside = Vector3.Cross(Vector3.up, _away);
            var outer = way * Mathf.Cos(angle * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(angle * Mathf.Deg2Rad);
            return new Pose(
                _center + way * outward + Vector3.up * height + beside * aside,
                Quaternion.LookRotation(Vector3.Cross(way, Vector3.up), outer));
        }

        private Vector3 FootOf(int strike)
        {
            var foot = _center + _away * (ArchPath.SideOf(strike) * ArchPath.Radius);
            foot.y = 0f;
            return foot;
        }

        private void OpenTheFloor(int strike)
        {
            var foot = FootOf(strike);
            _cracks.Open(foot, strike < ArchPath.Sides ? 1.9f : 1.5f, CrackLife);
            _dust.Ring(foot, 6, 1.7f, 0.95f, 42, 0.5f);
            _rubble.Grit(foot, Vector3.up, 0.7f, 10, 0.1f, 4f);
        }

        private void Strike(int strike)
        {
            var way = _away * ArchPath.SideOf(strike);
            HasHit = true;
            Place = _center + way * 0.3f + Vector3.up * (strike < ArchPath.Sides ? 0.85f : 1.45f);
            _rubble.Grit(Place, way + Vector3.up, 0.8f, 9, 0.06f, 4f);
            _dust.Cloud(Place, way * 0.5f, 3, 0.4f, 0.8f, 34, 0.42f);
        }

        private void LetDustFall()
        {
            var strike = (int)(_dice.Roll() * MostStrikes);
            if (!_stands[strike]) return;

            // Out of a joint: from the inner side of the arch.
            var pose = _poses[strike][(int)(_dice.Roll() * _poses[strike].Length)];
            var middle = _center + Vector3.up * ArchPath.PillarHeight;
            var inward = (middle - pose.position).normalized * (ArchPath.Thickness / 2f);
            var at = pose.position + inward + pose.rotation * new Vector3(0f, 0f, _dice.Between(-0.25f, 0.25f));
            _dust.Blow(at, Vector3.down * 0.9f, 0.5f, 46, 0.34f);
            _rubble.Grit(at, Vector3.down, 0.3f, 2, 0.035f, 0.4f);
        }

        private void Drop(FighterState side, FinisherData finisher, float frame)
        {
            if (ArchPath.IsKeystoneThere(finisher, frame))
            {
                _rubble.Show(_keystone, KeystoneAt(ArchPath.KeystoneHeight(finisher, frame)), 1f);
                _keystoneStands = true;
            }
            else if (_keystoneStands)
            {
                // It breaks where it closed the arch, and its pieces fly over the body to both sides.
                _keystoneStands = false;
                _rubble.Shatter(
                    KeystoneAt(ArchPath.KeystoneHeight(finisher, finisher.BurstFrame)), _keystone.Size, new Vector3Int(2, 2, 2),
                    Vector3.down * FallFaster, FlyApart * 1.3f, Life, 1f);
            }

            if (Passes(side, finisher.BurstFrame))
            {
                HasHit = true;
                Place = _center + Vector3.up * 1.6f;
                _rubble.Grit(Place, Vector3.up, 1f, 16, 0.08f, 6f);
                _dust.Cloud(Place, Vector3.up * 0.3f, 4, 0.6f, 1.1f, 44, 0.45f);
            }

            if (!Passes(side, finisher.BurstFrame + FloorTicks)) return;

            _rubble.Grit(_center, Vector3.up, 1f, 14, 0.09f, 5.5f);
            _cracks.Open(_center, 4.2f, CrackLife);
            _dust.Ring(_center, 12, 4.6f, 1.7f, 62, 0.5f);
        }

        private Pose KeystoneAt(float height) =>
            new Pose(_center + Vector3.up * height, Quaternion.LookRotation(Vector3.Cross(_away, Vector3.up), Vector3.up));

        private void Fall(int strike)
        {
            if (!_stands[strike]) return;

            _stands[strike] = false;
            var way = _away * ArchPath.SideOf(strike);
            var isPillar = strike < ArchPath.Sides;
            var velocity = way * (ArchPath.SideOf(strike) > 0 ? FlyPast : FlyOut) + Vector3.down * (isPillar ? 0f : FallFaster);
            for (var i = 0; i < _stones[strike].Length; i++)
                _rubble.Shatter(
                    _poses[strike][i], _stones[strike][i].Size, isPillar ? new Vector3Int(1, 3, 2) : new Vector3Int(2, 1, 2), velocity,
                    FlyApart, Life, 0.8f);
            _dust.Cloud(_poses[strike][0].position, Vector3.down * 0.3f, 3, 0.6f, 1.2f, 50, 0.42f);
        }
    }
}
