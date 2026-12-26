using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Where Bako's rocks are, from the floor until he lets go, and how a flying one gets to the line combat has it on.
    /// Combat only knows when they leave. Places are in meters: x to his right, y up, z ahead of him.</summary>
    internal static class StonePath
    {
        /// <summary>He stamps here in Two Stones, and both come out of the floor.</summary>
        public const int StampFrame = 9;

        /// <summary>The floor cracks here in Boulder, and the rock comes out a little later.</summary>
        public const int CrackFrame = 6;
        public const int PullFrame = 9;

        /// <summary>Half the width in combat from which on it is one big rock, in millimeters.</summary>
        private const int BigWidth = 250;

        private const float RiseTicks = 9f;

        /// <summary>They jump higher than they hang, and drop back.</summary>
        private const float Jump = 0.24f;
        private const float DropTicks = 9f;
        private const float Under = -0.35f;
        private const float BobTicks = 26f;
        private const float Bob = 0.025f;

        /// <summary>The next one to go moves up in front of his fist in this time.</summary>
        private const float LineUpTicks = 9f;

        /// <summary>The second one hangs beside his bare arm and has to go around his front, so it starts earlier.</summary>
        private const float SecondLineUpTicks = 12f;
        private const float Around = 0.4f;

        /// <summary>Of the rock's radius: how far it is ahead of hands that hold its sides, and above hands that carry it.</summary>
        private const float AheadOfTheGrip = 0.75f;
        private const float AboveThePalms = 1.2f;

        private const float WaistFrame = 19f;
        private const float OverheadFrame = 28f;

        /// <summary>Of the flight, in millimeters: by then a rock is on the line combat has it on.</summary>
        private const float OnLineAfter = 900f;

        private static readonly Vector3 First = new Vector3(0.5f, 1.12f, 0.72f);
        private static readonly Vector3 Second = new Vector3(-0.55f, 1.02f, 0.3f);
        private static readonly Vector3 AtTheBareFist = new Vector3(-0.04f, 1.13f, 0.68f);
        private static readonly Vector3 AtTheStoneFist = new Vector3(0.04f, 1.13f, 0.68f);
        private static readonly Vector3 InTheFloor = new Vector3(0f, -0.5f, 0.72f);
        private static readonly Vector3 AtTheWaist = new Vector3(0f, 0.72f, 0.68f);
        private static readonly Vector3 Overhead = new Vector3(0f, 2.32f, 0.02f);

        public static bool IsBig(MoveData move) => move.Hit.Box.Width >= BigWidth;

        /// <summary>The frame on which a rock leaves his hand.</summary>
        public static int ThrowFrame(MoveData move, int index) => move.Frames.FirstActiveFrame + index * move.HitGap;

        /// <summary>The first frame on which a rock can be seen.</summary>
        public static int AppearsOn(MoveData move) => IsBig(move) ? PullFrame : StampFrame;

        /// <summary>Whether this rock of the move is out of the floor and not thrown yet.</summary>
        public static bool IsHeld(MoveData move, int index, int frame) =>
            index < move.Hits && frame >= AppearsOn(move) && frame < ThrowFrame(move, index);

        /// <summary>One of Two Stones: out of the floor with a jump, hanging, then up in front of the fist.</summary>
        /// <param name="leaves">The frame on which it is thrown.</param>
        public static Vector3 Stone(int index, float frame, int leaves)
        {
            var hangs = index == 0 ? First : Second;
            var since = frame - StampFrame;
            var risen = Mathf.Clamp01(since / RiseTicks);
            // Fast at first and slower toward the top, like anything thrown up.
            var height = Mathf.Lerp(Under, hangs.y + Jump, 1f - (1f - risen) * (1f - risen));
            var dropped = Mathf.Clamp01((since - RiseTicks) / DropTicks);
            height -= Jump * dropped * dropped * (3f - 2f * dropped);
            height += Bob * dropped * Mathf.Sin((since - RiseTicks) / BobTicks * 2f * Mathf.PI);
            var place = new Vector3(hangs.x, height, hangs.z);
            var takes = index == 0 ? LineUpTicks : SecondLineUpTicks;
            var linedUp = Mathf.SmoothStep(0f, 1f, (frame - leaves + takes) / takes);
            place = Vector3.Lerp(place, index == 0 ? AtTheBareFist : AtTheStoneFist, linedUp);
            if (index > 0) place.z += Around * Mathf.Sin(linedUp * Mathf.PI);
            return place;
        }

        /// <summary>The big rock, for a body whose hands do not show where it is.</summary>
        public static Vector3 Boulder(float frame)
        {
            if (frame < WaistFrame)
                return Vector3.Lerp(InTheFloor, AtTheWaist, Mathf.SmoothStep(0f, 1f, (frame - PullFrame) / (WaistFrame - PullFrame)));

            var lifted = Mathf.SmoothStep(0f, 1f, (frame - WaistFrame) / (OverheadFrame - WaistFrame));
            var place = Vector3.Lerp(AtTheWaist, Overhead, lifted);
            // Around his face, not through it.
            place.z += 0.24f * Mathf.Sin(lifted * Mathf.PI);
            return place;
        }

        /// <summary>Low hands hold its sides from behind, high hands carry it.</summary>
        /// <param name="hands">The middle between both.</param>
        /// <param name="ahead">Where he looks, one meter long.</param>
        /// <param name="radius">Of the rock.</param>
        /// <param name="path">Where it is without hands.</param>
        public static Vector3 InHands(Vector3 hands, Vector3 ahead, float radius, Vector3 path)
        {
            const float Low = 0.7f;
            const float High = 1.7f;
            const float Trusted = 0.55f;
            const float Lost = 0.95f;

            var raised = Mathf.InverseLerp(Low, High, hands.y);
            var held = hands + ahead * (radius * AheadOfTheGrip * (1f - raised)) + Vector3.up * (radius * AboveThePalms * raised);
            // Hands that are somewhere else do something else.
            return Vector3.Lerp(held, path, Mathf.InverseLerp(Trusted, Lost, Vector3.Distance(held, path)));
        }

        /// <summary>How much of the way from his hand to the line of the flight is still left, 1 to 0.</summary>
        /// <param name="flown">In millimeters.</param>
        public static float Beside(float flown) => 1f - Mathf.SmoothStep(0f, 1f, flown / OnLineAfter);

        /// <summary>The middle of what combat lets it hit, in meters.</summary>
        public static float FlightHeight(MoveData move) =>
            (move.Hit.Box.Bottom + move.Hit.Box.Top) / 2f * GroundSpace.MetersPerUnit;
    }
}
