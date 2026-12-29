using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The little film before the first round, counted in the ticks that are left until it may be fought: the own fighter comes closer, then
    /// the other one, and then both take their last steps while the camera glides in and the round is announced. Only a picture: in combat
    /// they stand in their places all the time.
    /// </summary>
    internal static class OpeningScene
    {
        public const int Ticks = Match.EntranceTicks + Match.IntroTicks;

        /// <summary>Longer than the other one, for the frames of the versus screen open over it.</summary>
        public const int OwnShotTicks = 100;
        public const int OtherShotTicks = 82;

        /// <summary>Meters to the place where the fight starts. From farther away somebody would come out of a wall in one of the arenas.</summary>
        internal const float CloseShotMeters = 3.6f;
        internal const float LastMeters = 1.6f;

        /// <summary>The last step becomes slower for this long.</summary>
        private const int SlowTicks = 20;

        /// <summary>The camera of the last shot rests a moment at both ends.</summary>
        private const int CameraRests = 4;

        private const float CloseFieldOfView = 33f;
        private const float WideFieldOfView = 39f;
        private const float WideDistance = 5.9f;
        private const float WideHeight = 0.75f;
        private const float WideLookHeight = 1.3f;

        /// <summary>The height of the face these pictures were made for, in meters. Whoever is taller is seen from farther away.</summary>
        private const float UsualFace = 1.6f;

        internal enum Part
        {
            None,
            OwnShot,
            OtherShot,
            Together,
        }

        public static Part PartAt(int ticksLeft)
        {
            if (ticksLeft <= 0) return Part.None;

            var tick = Ticks - ticksLeft;
            return tick < OwnShotTicks ? Part.OwnShot : tick < OwnShotTicks + OtherShotTicks ? Part.OtherShot : Part.Together;
        }

        /// <summary>Meters to the place where the fight starts. Each shot begins somewhere else, unseen.</summary>
        /// <param name="speed">Meters a second, before the last step.</param>
        public static float MetersLeft(int ticksLeft, float speed)
        {
            var part = PartAt(ticksLeft);
            if (part == Part.None) return 0f;
            if (part != Part.Together) return CloseShotMeters - TickOfPart(ticksLeft) * speed / CombatClock.TicksPerSecond;

            var ticks = ArrivalTick(speed) - TickOfPart(ticksLeft);
            if (ticks <= 0f) return 0f;

            var even = ticks < SlowTicks ? ticks * ticks / (2f * SlowTicks) : ticks - SlowTicks * 0.5f;
            return even * speed / CombatClock.TicksPerSecond;
        }

        /// <summary>Ticks since somebody arrived at their place. Below 0 they still walk.</summary>
        public static int GestureTick(int ticksLeft, float speed) => PartAt(ticksLeft) switch
        {
            Part.None => int.MaxValue,
            Part.Together => TickOfPart(ticksLeft) - Mathf.CeilToInt(ArrivalTick(speed)),
            _ => -1,
        };

        /// <summary>Whether this one is in the picture.</summary>
        public static bool Shows(bool isOwn, int ticksLeft) => PartAt(ticksLeft) switch
        {
            Part.OwnShot => isOwn,
            Part.OtherShot => !isOwn,
            _ => true,
        };

        /// <param name="own">The place where the own fighter starts the fight.</param>
        /// <param name="other">The same for the other one.</param>
        /// <param name="ownMeters">Meters the own fighter still has to walk.</param>
        /// <param name="ownFace">Meters their face is above the floor.</param>
        public static FinisherShot ShotAt(int ticksLeft, Vector3 own, Vector3 other, float ownMeters, float otherMeters, float ownFace, float otherFace)
        {
            var part = PartAt(ticksLeft);
            if (part == Part.None) return default;

            var ahead = (other - own).normalized;
            var toCamera = Vector3.Cross(Vector3.up, ahead);
            var tick = TickOfPart(ticksLeft);
            switch (part)
            {
                case Part.OwnShot:
                {
                    var way = tick / (float)OwnShotTicks;
                    var size = ownFace / UsualFace;
                    return Close(
                        own - ahead * ownMeters, ahead * Mathf.Lerp(3.35f, 1.85f, way) + toCamera * Mathf.Lerp(1.05f, 0.9f, way),
                        Mathf.Lerp(0.62f, 0.87f, way), Mathf.Lerp(1.12f, 1.28f, way), size);
                }

                case Part.OtherShot:
                {
                    // From the boots up to the face.
                    var way = tick / (float)OtherShotTicks;
                    var up = Smooth(way * 1.15f);
                    var size = otherFace / UsualFace;
                    return Close(
                        other + ahead * otherMeters, -ahead * Mathf.Lerp(2.05f, 1.31f, way) + toCamera * Mathf.Lerp(1.05f, 1.25f, way),
                        Mathf.Lerp(0.38f, 1.18f, up), Mathf.Lerp(0.6f, 1.4f, up), size);
                }

                default:
                {
                    var length = Ticks - OwnShotTicks - OtherShotTicks;
                    var middle = (own + other) * 0.5f;
                    return new FinisherShot(
                        middle + toCamera * WideDistance + Vector3.up * WideHeight, middle + Vector3.up * WideLookHeight, WideFieldOfView,
                        1f - Smooth((tick - CameraRests) / (length - 2f * CameraRests)), isInSky: false);
                }
            }
        }

        private static FinisherShot Close(Vector3 walker, Vector3 toCamera, float height, float lookHeight, float size) => new FinisherShot(
            walker + (toCamera + Vector3.up * height) * size, walker + Vector3.up * (lookHeight * size), CloseFieldOfView, 1f, isInSky: false);

        private static int TickOfPart(int ticksLeft)
        {
            var tick = Ticks - ticksLeft;
            return PartAt(ticksLeft) switch
            {
                Part.OwnShot => tick,
                Part.OtherShot => tick - OwnShotTicks,
                _ => tick - OwnShotTicks - OtherShotTicks,
            };
        }

        private static float ArrivalTick(float speed) => LastMeters / speed * CombatClock.TicksPerSecond + SlowTicks * 0.5f;

        /// <summary>From 0 to 1, without a jolt at either end.</summary>
        internal static float Smooth(float share)
        {
            share = Mathf.Clamp01(share);
            return share * share * share * (share * (share * 6f - 15f) + 10f);
        }
    }
}
