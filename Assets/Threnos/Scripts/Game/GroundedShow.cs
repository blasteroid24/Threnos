using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Grounded: the plates are walls in the air that she jumps off, from one strike to the next. She hangs under the highest pair
    /// in the silence, and then rides the target down to the floor, where the lightning goes.
    /// </summary>
    internal sealed class GroundedShow
    {
        /// <summary>From one strike until she stands on the next wall, and until she jumps off it. The clip is drawn for it.</summary>
        private const int WallAfterStrike = 13;
        private const int JumpAfterStrike = 16;
        private const int ArriveTicks = 14;
        private const int HomeAfterBurst = 22;
        private const int HomeBeforeEnd = MagnetSounds.FinisherHomeBeforeEnd;

        // The walls, from under the target: meters ahead of it, to the left, and up. The clip has her feet there.
        private static readonly Vector3 FarWall = new(1.42f, -0.42f, 1.65f);
        private static readonly Vector3 NearWall = new(-1.42f, -0.42f, 1.95f);
        private static readonly Vector3 LowWall = new(1.37f, -0.42f, 0.9f);
        private static readonly Vector3 Ceiling = new(0f, -0.05f, 4.08f);
        private const float HalfWall = 0.1f;
        private const float WallSize = 1.25f;
        private const float PushedBack = 0.12f;
        private const int PushedTicks = 9;
        private const int MoveTicks = 20;

        /// <summary>In the silence the other two pairs stand on both sides of the one who hangs there.</summary>
        private const float GuardDistance = 1f;
        private const float GuardHeight = 0.6f;
        private const float ShoulderAside = 0.65f;
        private const float ShoulderHeight = 1.3f;

        private const int ChargeEvery = 2;
        private const int JoinEvery = 8;
        private const int SilentAfterStrike = 18;

        /// <summary>No line is drawn in the last moment before she lets go.</summary>
        private const int LetsGoBeforeBurst = 13;
        private const int StillTicks = 14;
        private const int DiveTicks = 5;
        private const int AfterglowTicks = 34;
        private const int AfterglowEvery = 3;

        /// <summary>The strikes land on the chest, and what is known of the target is the middle of its body.</summary>
        public const float ChestAboveMiddle = 0.35f;

        private const float LightningTop = 6.5f;
        private const float LightningWidth = 0.19f;
        private const int LightningTicks = 26;
        private const int CrackTicks = 170;
        private const float CrackSize = 4.2f;

        private readonly MagnetPlates _plates;
        private readonly PlateFormation _formation;
        private readonly Current _current;
        private int _pair;

        public GroundedShow(MagnetPlates plates, PlateFormation formation, Current current)
        {
            _plates = plates;
            _formation = formation;
            _current = current;
        }

        /// <summary>Whether the small arcs of the plates have to be quiet now.</summary>
        public bool IsSilent { get; private set; }

        public void Tick(Fight fight, FighterState side, float frame, Vector3 body)
        {
            var finisher = side.Data.Finisher;
            var target = GroundSpace.ToWorld(side.Opponent.Position);
            var under = new FloorFrame(target, target - GroundSpace.ToWorld(side.Position));
            CarryPlates(finisher, under, frame, Mathf.Max(0f, body.y - 1f));
            IsSilent = side.Frame > finisher.LastStrike + SilentAfterStrike && side.Frame < finisher.BurstFrame;
            if (fight.HasAdvanced) Discharge(finisher, side.Frame, under, body);
        }

        private void CarryPlates(FinisherData finisher, FloorFrame under, float frame, float lift)
        {
            var share = Ramp.UpAndDown(
                frame, 2f, 2f + ArriveTicks, finisher.BurstFrame + HomeAfterBurst, finisher.Total - HomeBeforeEnd);
            var second = finisher.FirstStrike + finisher.StrikeGap;
            var up = Ramp.Up(frame, second + 2, second + 2 + MoveTicks);
            var guard = Ramp.Up(frame, finisher.LastStrike + 6, finisher.LastStrike + 6 + MoveTicks);

            var far = FarWall + Vector3.right * Pushed(finisher, 0, frame);
            Wall(0, under, Vector3.Lerp(far, Ceiling, up), under.Ahead * (1f - up) + Vector3.up * (up + 0.001f), share);
            var near = NearWall + Vector3.left * Pushed(finisher, 1, frame);
            Wall(1, under, Vector3.Lerp(near, new Vector3(-GuardDistance, 0f, GuardHeight + lift), guard), -under.Ahead, share);
            var low = LowWall + Vector3.right * Pushed(finisher, 2, frame);
            Wall(2, under, Vector3.Lerp(low, new Vector3(GuardDistance, 0f, GuardHeight + lift), guard), under.Ahead, share);
            _formation.Send(
                _plates.Count - 1, under.At(0f, ShoulderAside, ShoulderHeight + lift), under.Left, WallSize, share);
        }

        /// <summary>One plate of each leg, side by side.</summary>
        private void Wall(int plate, FloorFrame under, Vector3 place, Vector3 facing, float share)
        {
            _formation.Send(plate, under.At(place.x, place.y + HalfWall, place.z), facing, WallSize, share);
            _formation.Send(plate + _plates.PerLeg, under.At(place.x, place.y - HalfWall, place.z), facing, WallSize, share);
        }

        private static float Pushed(FinisherData finisher, int strike, float frame) =>
            PushedBack * Ramp.Kick(frame, finisher.FirstStrike + strike * finisher.StrikeGap + JumpAfterStrike, PushedTicks);

        private void Discharge(FinisherData finisher, int frame, FloorFrame under, Vector3 body)
        {
            var feet = (_plates.FootOf(true) + _plates.FootOf(false)) / 2f;
            var burst = finisher.BurstFrame;
            var lands = burst + finisher.SlamTicks;
            if (frame == lands)
            {
                Land(under);
                return;
            }

            if (frame == burst)
            {
                _current.Bolt(under.At(Ceiling.x, Ceiling.y, LightningTop), feet, 0.12f, 12);
                _current.Burst(feet, 8, 1.1f, 0.04f, 10);
                return;
            }

            if (frame > lands)
            {
                if (frame > lands + AfterglowTicks || frame % AfterglowEvery != 0) return;
                _current.CrackleOn(body, 2, 0.016f);
                _current.Crackle(1, 0.016f);
                return;
            }

            if (frame >= burst - DiveTicks)
            {
                _current.Crackle(2, 0.02f);
                return;
            }

            if (frame == burst - LetsGoBeforeBurst)
            {
                _current.Burst(under.At(Ceiling.x, Ceiling.y, Ceiling.z), 8, 0.7f, 0.05f, 9);
                return;
            }

            Strikes(finisher, frame, feet, body);
        }

        private void Strikes(FinisherData finisher, int frame, Vector3 feet, Vector3 body)
        {
            if (frame < finisher.FirstStrike)
            {
                if (frame % ChargeEvery != 0) return;
                _current.AlongTheFloor(feet, 3, 0.5f, 0.018f, 6);
                _current.Crackle(2, 0.014f);
                return;
            }

            if (finisher.StrikeAt(frame) >= 0)
            {
                _current.Burst(body + Vector3.up * ChestAboveMiddle, 6, 0.9f, 0.034f, 9);
                return;
            }

            if (frame < finisher.LastStrike)
            {
                var since = (frame - finisher.FirstStrike) % finisher.StrikeGap;
                if (since == WallAfterStrike) _current.Burst(feet, 5, 0.5f, 0.03f, 9);
                else if (since == JumpAfterStrike) _current.Burst(feet, 6, 0.6f, 0.045f, 11);
                else if (frame % ChargeEvery == 0) _current.Crackle(1, 0.016f);
            }

            if (frame % JoinEvery == 0 && frame < finisher.BurstFrame - LetsGoBeforeBurst - StillTicks)
            {
                _current.Line(_plates.CenterOf(_pair), IsSilent ? body : _plates.CenterOf((_pair + 1) % _plates.Count), 0.012f, 8);
                _pair = (_pair + 1) % _plates.Count;
            }
        }

        private void Land(FloorFrame under)
        {
            var floor = under.Origin;
            _current.Clear();
            _current.Lightning(floor, LightningTop, under.Ahead, LightningWidth, LightningTicks);
            _current.Crack(floor, CrackSize, CrackTicks);
            _current.AlongTheFloor(floor, 14, 2.2f, 0.08f, 34);
            _current.Ring(floor, 0.3f, 4.5f, 0.16f, 26);
            _current.Ring(floor, 0.2f, 3.2f, 0.08f, 34);
            _current.Ring(floor, 0.1f, 2f, 0.05f, 42);
        }
    }
}
