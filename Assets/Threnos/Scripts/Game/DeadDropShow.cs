using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Dead Drop: the plates close under both boots like the head of a hammer, she comes down with a bolt behind her, and where she
    /// lands the floor cracks and current runs off in rings.
    /// </summary>
    internal sealed class DeadDropShow
    {
        private const int CloseAfterLeaving = 5;
        private const int CloseTicks = 7;
        private const int ScatterTicks = 9;
        private const int HomeAfterLanding = 10;
        private const int HomeBeforeEnd = 4;

        // The head of the hammer, seen from the ankle.
        private const float UnderTheAnkle = 0.13f;
        private const float BetweenPlates = 0.13f;
        private const float TiltShare = 0.55f;
        private const float LowestPlate = 0.03f;
        private const float HammerSize = 1.15f;

        private const float ScatterFrom = 0.25f;
        private const float ScatterTo = 1f;
        private const float ScatterHeight = 0.12f;
        private const float ScatterRise = 0.5f;
        private const float ScatterTurn = 25f;

        private const float ThinLine = 0.018f;
        private const float BodyLine = 0.016f;
        private const int ChargeEvery = 2;
        private const int FlightEvery = 3;
        private const int AfterglowTicks = 24;
        private const float BoltTop = 2.2f;
        private const float BoltWidth = 0.08f;
        private const int BoltTicks = 12;
        private const int CrackTicks = 110;
        private const float CrackSize = 2.6f;

        private readonly MagnetPlates _plates;
        private readonly PlateFormation _formation;
        private readonly Current _current;

        public DeadDropShow(MagnetPlates plates, PlateFormation formation, Current current)
        {
            _plates = plates;
            _formation = formation;
            _current = current;
        }

        public void Tick(Fight fight, FighterState side, float frame, Vector3? body)
        {
            var move = side.Move;
            var hit = move.Frames.FirstActiveFrame;
            var lands = hit + (move.Hits - 1) * move.HitGap;
            var from = FloorFrame.Of(side);
            CarryPlates(from, frame, move, lands);
            if (fight.HasAdvanced) Discharge(side, from, hit, lands, body);
        }

        private void CarryPlates(FloorFrame from, float frame, MoveData move, int lands)
        {
            var closes = move.Leap.Leaves + CloseAfterLeaving;
            var share = Ramp.UpAndDown(frame, closes, closes + CloseTicks, lands + HomeAfterLanding, move.Frames.Total - HomeBeforeEnd);
            var scatter = 1f - Mathf.Clamp01((frame - lands) / ScatterTicks);
            scatter = 1f - scatter * scatter;
            var middle = (_plates.FootOf(true) + _plates.FootOf(false)) / 2f;
            for (var i = 0; i < _plates.PerLeg * 2; i++)
            {
                var isLeft = i < _plates.PerLeg;
                var along = i % _plates.PerLeg - 1;
                Vector3 place, facing;
                if (frame < lands)
                {
                    place = _plates.FootOf(isLeft) + Vector3.down * UnderTheAnkle + from.Ahead * (BetweenPlates * along);
                    place.y = Mathf.Max(place.y, LowestPlate);
                    facing = Vector3.down + from.Ahead * (TiltShare * along);
                }
                else
                {
                    facing = Quaternion.Euler(0f, 360f * i / (_plates.PerLeg * 2) + ScatterTurn, 0f) * from.Ahead;
                    place = middle + facing * Mathf.Lerp(ScatterFrom, ScatterTo, scatter);
                    place.y = ScatterHeight + ScatterRise * scatter;
                }

                _formation.Send(i, place, facing, HammerSize, share);
            }
        }

        private void Discharge(FighterState side, FloorFrame from, int hit, int lands, Vector3? body)
        {
            var frame = side.Frame;
            var leaves = side.Move.Leap.Leaves;
            var feet = (_plates.FootOf(true) + _plates.FootOf(false)) / 2f;
            if (frame <= leaves)
            {
                if (frame % ChargeEvery != 0) return;
                _current.AlongTheFloor(feet, 4, 0.45f, ThinLine, 6);
                _current.Crackle(2, BodyLine);
            }
            else if (frame == leaves + 1)
            {
                _current.AlongTheFloor(from.Origin, 8, 0.8f, 0.035f, 12);
                _current.Ring(from.Origin, 0.2f, 1.5f, 0.06f, 14);
            }
            else if (frame == hit)
            {
                _current.Bolt(feet + Vector3.up * BoltTop, feet + Vector3.up * UnderTheAnkle, BoltWidth, BoltTicks);
                _current.Burst(feet, 6, 0.7f, 0.03f, 9);
            }
            else if (frame == lands)
            {
                _current.Crack(feet, CrackSize, CrackTicks);
                _current.AlongTheFloor(feet, 11, 1.5f, 0.055f, 24);
                _current.Ring(feet, 0.25f, 2.6f, 0.1f, 20);
                _current.Ring(feet, 0.1f, 1.6f, 0.05f, 26);
            }
            else if (frame % FlightEvery == 0 && frame < lands + AfterglowTicks)
            {
                _current.Crackle(1, BodyLine);
                if (frame > lands && side.HasHitCleanly && body.HasValue) _current.CrackleOn(body.Value, 2, BodyLine);
            }
        }
    }
}
