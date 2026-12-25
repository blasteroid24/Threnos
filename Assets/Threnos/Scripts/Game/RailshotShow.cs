using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Railshot: six plates stand beside her way as two rails, current runs up and down between them faster and faster, and they
    /// shoot her out knee first.
    /// </summary>
    internal sealed class RailshotShow
    {
        private const float FirstPair = 0.55f;
        private const float BetweenPairs = 0.6f;
        private const float RailWidth = 0.52f;
        private const float RailHeight = 1.1f;
        private const float RailSize = 1.6f;
        private const float PairDelay = 1.5f;
        private const int ArriveTicks = 9;

        // Each pair is pushed apart as she passes.
        private const float Recoil = 0.35f;
        private const int RecoilTicks = 14;

        private const float ShoulderBehind = 0.55f;
        private const float ShoulderHeight = 0.95f;
        private const float ShoulderSize = 1.2f;

        private const int StayAfterHit = 10;
        private const int HomeBeforeEnd = 4;
        private const int ChargeTicks = 10;
        private const int ChargeEvery = 2;
        private const int AfterglowTicks = 26;

        /// <summary>She lands behind the hit and slides to a stop.</summary>
        private const int SkidAfterHit = 15;
        private const int SkidTicks = 11;
        private const float SkidLength = 0.6f;

        private const float TrailHeight = 1.1f;
        private const float TrailWidth = 0.09f;
        private const int TrailTicks = 14;
        private const float PierceLength = 1.8f;

        private readonly MagnetPlates _plates;
        private readonly PlateFormation _formation;
        private readonly Current _current;
        private FloorFrame _rails;

        public RailshotShow(MagnetPlates plates, PlateFormation formation, Current current)
        {
            _plates = plates;
            _formation = formation;
            _current = current;
        }

        public void Tick(Fight fight, FighterState side, float frame, Vector3? body)
        {
            var move = side.Move;
            var hit = move.Frames.FirstActiveFrame;
            var leaves = move.Leap.Leaves;
            // They stay where she shot off.
            if (side.Frame <= leaves) _rails = FloorFrame.Of(side);

            for (var i = 0; i < _plates.PerLeg * 2; i++)
            {
                var isLeft = i < _plates.PerLeg;
                var pair = i % _plates.PerLeg;
                var share = Ramp.UpAndDown(
                    frame, 1f + pair * PairDelay, 1f + pair * PairDelay + ArriveTicks,
                    hit + StayAfterHit + pair, move.Frames.Total - HomeBeforeEnd);
                var apart = RailWidth * (1f + Recoil * Ramp.Kick(frame, leaves + 1 + pair, RecoilTicks));
                _formation.Send(
                    i, _rails.At(FirstPair + pair * BetweenPairs, isLeft ? apart : -apart, RailHeight),
                    isLeft ? _rails.Left : -_rails.Left, RailSize, share);
            }

            _formation.Send(
                _plates.Count - 1, _rails.At(-ShoulderBehind, 0f, ShoulderHeight), -_rails.Ahead, ShoulderSize,
                Ramp.UpAndDown(frame, 1f, 1f + ArriveTicks, hit + StayAfterHit, move.Frames.Total - HomeBeforeEnd));

            if (fight.HasAdvanced) Discharge(side, hit, leaves, body);
        }

        private void Discharge(FighterState side, int hit, int leaves, Vector3? body)
        {
            var frame = side.Frame;
            if (frame <= leaves)
            {
                if (frame <= leaves - ChargeTicks || frame % ChargeEvery != 0) return;

                Charge(1f - (leaves - frame) / (float)ChargeTicks);
            }
            else if (frame == leaves + 1)
            {
                for (var leg = 0; leg < 2; leg++)
                    _current.Bolt(_plates.CenterOf(leg * _plates.PerLeg), _plates.CenterOf((leg + 1) * _plates.PerLeg - 1), 0.07f, 12);
                _current.AlongTheFloor(_rails.Origin, 7, 0.9f, 0.04f, 14);
                _current.Ring(_rails.Origin, 0.2f, 1.8f, 0.07f, 16);
            }
            else if (frame == hit)
            {
                _current.Bolt(_rails.At(0f, 0f, TrailHeight), _plates.Trunk, TrailWidth, TrailTicks);
                if (!side.HasHitCleanly || !body.HasValue) return;

                // Out of their back.
                _current.Bolt(body.Value, body.Value + _rails.Ahead * PierceLength, 0.05f, 11);
                _current.Burst(body.Value, 6, 0.8f, 0.035f, 10);
            }
            else if (frame % ChargeEvery == 0 && frame < hit + AfterglowTicks)
            {
                if (frame < hit) _current.Crackle(2, 0.016f);
                else if (side.HasHitCleanly && body.HasValue) _current.CrackleOn(body.Value, 1, 0.018f);

                if (frame < hit + SkidAfterHit || frame > hit + SkidAfterHit + SkidTicks) return;

                Skid(true);
                Skid(false);
            }
        }

        /// <param name="charge">0 to 1.</param>
        private void Charge(float charge)
        {
            var rail = 0.012f + 0.022f * charge;
            for (var pair = 0; pair < _plates.PerLeg; pair++)
            {
                _current.Line(_plates.CenterOf(pair), _plates.CenterOf(pair + _plates.PerLeg), 0.008f + 0.02f * charge, 4);
                if (pair == 0) continue;

                _current.Line(_plates.CenterOf(pair - 1), _plates.CenterOf(pair), rail, 5);
                _current.Line(_plates.CenterOf(pair - 1 + _plates.PerLeg), _plates.CenterOf(pair + _plates.PerLeg), rail, 5);
            }

            _current.Line(_plates.CenterOf(_plates.Count - 1), _plates.Trunk, rail, 5);
            _current.Crackle(1 + (int)(charge * 2f), 0.014f);
            _current.AlongTheFloor(_rails.Origin, 3, 0.2f + 0.6f * charge, 0.016f, 5);
        }

        private void Skid(bool left)
        {
            var foot = _plates.FootOf(left);
            foot.y = Current.FloorHeight;
            _current.Line(foot, foot + _rails.Ahead * SkidLength, 0.03f, 7);
        }
    }
}
