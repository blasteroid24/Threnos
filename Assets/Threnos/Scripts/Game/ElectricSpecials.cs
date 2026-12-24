using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// What Isolde's magnets do: Recall sends the plates out and back, Live Wire runs along the floor, Polarity is a cage, and
    /// Grounded ends in one lightning. It only shows what combat did, on combat ticks.
    /// </summary>
    internal sealed class ElectricSpecials
    {
        private const int LeadTicks = 12;

        /// <summary>Her hands thrust out here, and later haul the plates in. The fists reach the hips when most are home.</summary>
        private const int RecallLeadTicks = 11;
        private const int RecallTurnsAfter = 2;
        private const int RecallWayHomeTicks = 14;

        /// <summary>The plates are there just before they hit.</summary>
        private const int EarlyTicks = 1;
        private const int HomeBeforeEnd = 4;
        private const int HoldAfterLastHit = 4;
        private const int FinisherEarlyTicks = 5;
        private const int FinisherHoldAfterBurst = 12;
        private const int FinisherHomeBeforeEnd = 10;

        private const float RecallRadius = 0.42f;
        private const float RecallSpread = 0.16f;
        private const float RecallTurn = 7f;
        private const float CageRadius = 0.6f;
        private const float CageSpread = 0.4f;
        private const float CageTurn = 5f;

        /// <summary>In the silence the ring almost stands still.</summary>
        private const float SilentTurn = 0.7f;
        private const float SilenceTicks = 30f;

        /// <summary>A blow draws the ring together, and it opens again.</summary>
        private const float Squeeze = 0.22f;
        private const float SqueezeTicks = 14f;

        private const float GoalHeight = 1.05f;
        private const float CenterPerTick = 0.35f;

        /// <summary>They fly around bodies and not through them.</summary>
        private const float Bulge = 0.4f;

        /// <summary>What is left of the way after a tick, for plates that were interrupted.</summary>
        private const float ReleasedPerTick = 0.82f;
        private const float AtHome = 0.01f;

        private const int LeashEvery = 3;
        private const int LeashTicks = 9;
        private const float LeashWidth = 0.03f;
        private const float LeashJag = 0.09f;
        private const int CageEvery = 3;
        private const int CageTicks = 11;
        private const float CageWidth = 0.036f;
        private const float CageJag = 0.16f;
        private const int SilentEvery = 18;
        private const float SilentWidth = 0.016f;

        /// <summary>No line is drawn in the last moment before the lightning.</summary>
        private const int StillTicks = 14;

        /// <summary>She stamps this long before the lightning, and holds on to the floor.</summary>
        private const int AnchorTicks = 18;
        private const int AnchorArcs = 3;
        private const float AnchorLength = 0.45f;
        private const int AnchorLife = 13;

        /// <summary>The boot meets the floor this long before the first hit. The current leaves it there and then.</summary>
        private const int WireLeadTicks = 7;
        private const int WireParts = 9;
        private const float WireHeight = 0.035f;
        private const float WireZigzag = 0.07f;
        private const float WireWidth = 0.075f;
        private const float WireJag = 0.2f;
        private const int WireTicks = 26;
        private const float SpikeHeight = 0.3f;
        private const float SpikeWidth = 0.028f;
        private const int SpikeTicks = 12;
        private const int StampArcs = 5;
        private const float StampLength = 0.34f;
        private const int ClimbingArcs = 4;
        private const float ClimbingWidth = 0.045f;
        private const int ClimbingTicks = 18;

        private const float LightningTop = 6.5f;
        private const int LightningParts = 6;
        private const float LightningZigzag = 0.3f;
        private const float LightningWidth = 0.2f;
        private const float LightningJag = 0.16f;
        private const int LightningTicks = 44;
        private const int BranchTicks = 26;
        private const float BranchWidth = 0.06f;
        private const float BranchLength = 1.1f;
        private const int GroundArcs = 8;
        private const float GroundLength = 1.2f;
        private const float GroundWidth = 0.05f;
        private const int GroundTicks = 30;

        private readonly MagnetPlates _plates;
        private readonly Arcs _arcs;
        private readonly Color _color;
        private readonly float[] _shares;
        private readonly Vector3[] _places;
        private readonly Vector3[] _outward;
        private Vector3 _center;
        private bool _hasCenter;
        private float _turned;
        private int _wait;
        private int _pair;
        private int _wireDone;
        private bool _hasStamped;
        private bool _isAnchored;
        private Vector3 _wireEnd;

        public ElectricSpecials(MagnetPlates plates, Arcs arcs, Color color)
        {
            _plates = plates;
            _arcs = arcs;
            _color = color;
            _shares = new float[plates.Count];
            _places = new Vector3[plates.Count];
            _outward = new Vector3[plates.Count];
        }

        /// <summary>Whether the move strikes where the magnets are, and not with a fist or foot.</summary>
        public bool StrikesFar { get; private set; }

        /// <summary>Where that is.</summary>
        public Vector3 Place { get; private set; }

        /// <summary>Whether the small arcs of the plates have to be quiet now.</summary>
        public bool IsSilent { get; private set; }

        /// <summary>How far the farthest plate is on its way out, 0 to 1.</summary>
        internal float MostOut
        {
            get
            {
                var most = 0f;
                foreach (var share in _shares) most = Mathf.Max(most, share);
                return most;
            }
        }

        public void Forget()
        {
            for (var i = 0; i < _shares.Length; i++) _shares[i] = 0f;
            _hasCenter = false;
            _wireDone = 0;
            _hasStamped = false;
            StrikesFar = false;
            IsSilent = false;
        }

        /// <summary>Call once per combat tick, after the plates have their places at home.</summary>
        /// <param name="frame">The frame to show, which in slow motion can lie between two.</param>
        /// <param name="body">The middle of the opponent's body, if it is known.</param>
        public void Tick(Fight fight, FighterState side, float frame, Vector3? body)
        {
            StrikesFar = false;
            IsSilent = false;
            var steers = false;
            if (side.Action == FighterAction.Finisher)
            {
                steers = true;
                Ground(fight, side, frame, body ?? ChestOf(side.Opponent));
            }
            else if (side.Action == FighterAction.Attack)
            {
                switch (side.Move.Effect)
                {
                    case MoveEffect.Recall:
                        steers = true;
                        SendOut(side, frame, body);
                        break;
                    case MoveEffect.Polarity:
                        steers = true;
                        Cage(side, frame, body);
                        break;
                    case MoveEffect.LiveWire:
                        RunAlongTheFloor(fight, side, body);
                        break;
                }
            }

            if (side.Action != FighterAction.Attack || side.Move.Effect != MoveEffect.LiveWire)
            {
                _wireDone = 0;
                _hasStamped = false;
            }

            if (side.Action != FighterAction.Finisher) _isAnchored = false;
            if (!steers) Release();
        }

        private void SendOut(FighterState side, float frame, Vector3? body)
        {
            var frames = side.Move.Frames;
            var holds = side.HasHitCleanly && side.Opponent.Action == FighterAction.Airborne && body.HasValue;
            Follow(holds ? body.Value : GoalOf(side));
            Steer(
                side, frame, frames.FirstActiveFrame - RecallLeadTicks, frames.FirstActiveFrame - EarlyTicks,
                frames.FirstActiveFrame + RecallTurnsAfter,
                frames.FirstActiveFrame + RecallTurnsAfter + RecallWayHomeTicks, RecallRadius, RecallSpread, RecallTurn);
            StrikesFar = true;
            Place = holds ? body.Value : _center;

            if (!IsDue(LeashEvery) || MostOut < 0.1f) return;

            // One line for each boot: that is what holds them.
            for (var leg = 0; leg < 2; leg++)
            {
                var plate = leg * _plates.PerLeg + (int)(_arcs.Roll() * _plates.PerLeg);
                _arcs.Reach(
                    _plates.FootOf(leg == 0), _plates.CenterOf(plate), LeashWidth, LeashTicks, _color, LeashJag);
            }
        }

        private void Cage(FighterState side, float frame, Vector3? body)
        {
            var move = side.Move;
            var frames = move.Frames;
            var holds = side.HasHitCleanly && body.HasValue;
            Follow(holds ? body.Value : GoalOf(side));
            var lastHit = frames.FirstActiveFrame + (move.Hits - 1) * move.HitGap;
            Steer(
                side, frame, frames.FirstActiveFrame - LeadTicks, frames.FirstActiveFrame - EarlyTicks,
                lastHit + HoldAfterLastHit, frames.Total - HomeBeforeEnd, CageRadius, CageSpread, CageTurn);
            StrikesFar = true;
            Place = holds ? body.Value : _center;
            if (frame >= frames.FirstActiveFrame - EarlyTicks && frame <= lastHit + HoldAfterLastHit && IsDue(CageEvery))
                JoinPlates(CageWidth, CageTicks);
        }

        private void Ground(Fight fight, FighterState side, float frame, Vector3 body)
        {
            var finisher = side.Data.Finisher;
            Follow(body);
            var sinceLast = frame - finisher.LastStrike;
            var sinceBlow = frame < finisher.FirstStrike ? SqueezeTicks
                : Mathf.Min(SqueezeTicks, sinceLast >= 0f ? sinceLast : (frame - finisher.FirstStrike) % finisher.StrikeGap);
            var radius = CageRadius * (1f - Squeeze * (1f - sinceBlow / SqueezeTicks));
            var turn = Mathf.Lerp(CageTurn, SilentTurn, sinceLast / SilenceTicks);
            Steer(
                side, frame, 0f, finisher.FirstStrike - FinisherEarlyTicks, finisher.BurstFrame + FinisherHoldAfterBurst,
                finisher.Total - FinisherHomeBeforeEnd, radius, CageSpread, turn);
            StrikesFar = true;
            Place = body;

            for (var i = 0; i < fight.Events.Count; i++)
            {
                if (fight.Events[i].By != side) continue;
                if (fight.Events[i].Kind == CombatEventKind.FinisherStrike) StrikeFromAllSides(body);
                else if (fight.Events[i].Kind == CombatEventKind.FinisherBurst) StrikeDown(body, side);
            }

            if (!_isAnchored && side.Frame >= finisher.BurstFrame - AnchorTicks)
            {
                _isAnchored = true;
                AlongTheFloor(_plates.FootOf(true), AnchorArcs, AnchorLength, AnchorLife);
                AlongTheFloor(_plates.FootOf(false), AnchorArcs, AnchorLength, AnchorLife);
            }

            IsSilent = sinceLast > SqueezeTicks;
            if (!IsSilent)
            {
                if (frame >= finisher.FirstStrike - FinisherEarlyTicks && IsDue(CageEvery)) JoinPlates(CageWidth, CageTicks);
            }
            else if (frame < finisher.BurstFrame - StillTicks && IsDue(SilentEvery))
            {
                JoinPlates(SilentWidth, CageTicks);
            }
        }

        private void AlongTheFloor(Vector3 foot, int count, float length, int life)
        {
            foot.y = WireHeight;
            for (var i = 0; i < count; i++)
                _arcs.Reach(
                    foot, foot + Around(i, count) * length, SpikeWidth, life, _color, WireJag, lowest: WireHeight / 2f);
        }

        private void RunAlongTheFloor(Fight fight, FighterState side, Vector3? body)
        {
            var move = side.Move;
            var start = _plates.FootOf(false);
            start.y = WireHeight;
            var way = GroundSpace.ToWorld(side.Aim).normalized;
            var goal = GoalOf(side);
            StrikesFar = true;
            Place = side.HasHitCleanly && body.HasValue ? body.Value : goal;

            // It is there on the first active frame, whatever happens on the way.
            var sinceStamp = side.Frame - (move.Frames.FirstActiveFrame - WireLeadTicks);
            var steps = WireParts * Mathf.Clamp(sinceStamp, 0, WireLeadTicks) / WireLeadTicks;
            if (sinceStamp >= 0 && !_hasStamped)
            {
                _hasStamped = true;
                _wireEnd = start;
                AlongTheFloor(start, StampArcs, StampLength, SpikeTicks);
            }

            var reach = GroundSpace.ToWorld(side.Position) + way * (move.Hit.Box.Reach * GroundSpace.MetersPerUnit);
            reach.y = WireHeight;
            for (; _wireDone < steps; _wireDone++)
            {
                var next = Vector3.Lerp(_wireEnd, reach, 1f / (WireParts - _wireDone));
                if (_wireDone < WireParts - 1)
                    next += Vector3.Cross(Vector3.up, way) * ((_wireDone & 1) == 0 ? WireZigzag : -WireZigzag);
                _arcs.Reach(_wireEnd, next, WireWidth, WireTicks, _color, WireJag, isPart: true, lowest: WireHeight / 2f);
                var spike = Vector3.up * (SpikeHeight * (0.4f + 0.6f * _arcs.Roll())) + way * (SpikeHeight * _arcs.Roll());
                _arcs.Reach(next, next + spike, SpikeWidth, SpikeTicks, _color, CageJag, lowest: WireHeight / 2f);
                _wireEnd = next;
            }

            for (var i = 0; i < fight.Events.Count; i++)
            {
                if (fight.Events[i].By != side || fight.Events[i].Kind != CombatEventKind.HitLanded) continue;

                // Up through whoever stands on it.
                var chest = ChestOf(side.Opponent);
                for (var arc = 0; arc < ClimbingArcs; arc++)
                {
                    var aside = Around(arc, ClimbingArcs) * (0.12f + 0.12f * _arcs.Roll());
                    _arcs.Reach(
                        new Vector3(chest.x, WireHeight, chest.z) + aside * 1.8f, chest + aside + Vector3.up * (0.4f * _arcs.Roll()),
                        ClimbingWidth, ClimbingTicks, _color, CageJag, lowest: 0f);
                }
            }
        }

        private void StrikeFromAllSides(Vector3 body)
        {
            for (var i = 0; i < _plates.Count; i++)
                _arcs.Reach(_plates.CenterOf(i), body, CageWidth, CageTicks, _color, CageJag);
        }

        /// <summary>One lightning, through the body into the floor. It is bright once and then only fades.</summary>
        private void StrikeDown(Vector3 body, FighterState side)
        {
            _arcs.Clear();
            var ground = new Vector3(body.x, WireHeight, body.z);
            var toward = GroundSpace.ToWorld(side.Position) - ground;
            toward.y = 0f;
            var across = toward.normalized;
            var from = ground + Vector3.up * LightningTop;
            for (var part = 1; part <= LightningParts; part++)
            {
                var to = Vector3.Lerp(ground + Vector3.up * LightningTop, ground, part / (float)LightningParts);
                if (part < LightningParts)
                {
                    // Near the body it is on the line through it.
                    var free = Mathf.Clamp01(Mathf.Abs(to.y - body.y) - 0.3f);
                    to += across * (((part & 1) == 0 ? LightningZigzag : -LightningZigzag) * free);
                    var branch = new Vector3(0f, -0.8f, 0f) + across * ((part & 1) == 0 ? 0.8f : -0.8f);
                    _arcs.Reach(to, to + branch * BranchLength, BranchWidth, BranchTicks, _color, LightningJag, lowest: WireHeight);
                }

                _arcs.Reach(from, to, LightningWidth, LightningTicks, _color, LightningJag, isPart: true, lowest: WireHeight / 2f);
                from = to;
            }

            for (var i = 0; i < GroundArcs; i++)
                _arcs.Reach(
                    ground, ground + Around(i, GroundArcs) * (GroundLength * (0.55f + 0.45f * _arcs.Roll())),
                    GroundWidth, GroundTicks, _color, WireJag, lowest: WireHeight / 2f);
        }

        private void JoinPlates(float width, int life)
        {
            for (var i = 0; i < 2; i++)
            {
                _arcs.Reach(
                    _plates.CenterOf(_pair), _plates.CenterOf((_pair + 1) % _plates.Count), width, life, _color, CageJag);
                _pair = (_pair + 1) % _plates.Count;
            }
        }

        private void Steer(
            FighterState side, float frame, float leaves, float arrives, float turns, float home, float radius, float spread,
            float turn)
        {
            _turned = Mathf.Repeat(_turned + turn, 360f);
            var owner = GroundSpace.ToWorld(side.Position);
            var toOwner = owner - _center;
            toOwner.y = 0f;
            var across = Vector3.Cross(Vector3.up, toOwner).normalized;
            for (var i = 0; i < _shares.Length; i++)
            {
                var share = PlatePath.ShareAt(frame, i, _shares.Length, leaves, arrives, turns, home);
                var outward = PlatePath.Outward(i, _shares.Length, _turned, toOwner);
                var around = across * ((i & 1) == 0 ? Bulge : -Bulge) * Mathf.Sin(share * Mathf.PI);
                _shares[i] = share;
                _outward[i] = outward;
                _places[i] = _center + outward * radius + Vector3.up * PlatePath.HeightOf(i, spread) + around;
            }

            // At once, because the lines between them are drawn next.
            CarryAll();
        }

        /// <summary>Whatever happens to her, the plates come home.</summary>
        private void Release()
        {
            _hasCenter = false;
            for (var i = 0; i < _shares.Length; i++)
            {
                _shares[i] *= ReleasedPerTick;
                if (_shares[i] < AtHome) _shares[i] = 0f;
            }

            CarryAll();
        }

        private void CarryAll()
        {
            for (var i = 0; i < _shares.Length; i++)
                if (_shares[i] > 0f) _plates.Carry(i, _places[i], _outward[i], _shares[i]);
        }

        private void Follow(Vector3 goal)
        {
            _center = _hasCenter ? Vector3.Lerp(_center, goal, CenterPerTick) : goal;
            _hasCenter = true;
        }

        private bool IsDue(int every)
        {
            _wait = Mathf.Min(_wait, every) - 1;
            if (_wait > 0) return false;

            _wait = every;
            return true;
        }

        /// <summary>As far as the move reaches, or up to whoever stands in its way.</summary>
        private static Vector3 GoalOf(FighterState side)
        {
            var box = side.Move.Hit.Box;
            var radius = side.Opponent.Data.Movement.HurtRadius;
            var (ahead, aside) = side.Position.Locate(side.Opponent.Position, side.Aim);
            var meets = ahead > 0 && ahead - radius < box.Reach && aside <= radius + box.Width;
            var length = (meets ? ahead : box.Reach) * GroundSpace.MetersPerUnit;
            return GroundSpace.ToWorld(side.Position) + GroundSpace.ToWorld(side.Aim).normalized * length +
                Vector3.up * GoalHeight;
        }

        private static Vector3 ChestOf(FighterState side) =>
            GroundSpace.ToWorld(side.Position) + Vector3.up * (GoalHeight + side.Height * GroundSpace.MetersPerUnit);

        private static Vector3 Around(int index, int count) =>
            Quaternion.Euler(0f, 360f * index / count, 0f) * Vector3.forward;
    }
}
