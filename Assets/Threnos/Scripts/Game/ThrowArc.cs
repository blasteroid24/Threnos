using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The way of somebody who is thrown over a shoulder. In combat they are on the other side at once.
    /// Nobody holds them. For a throw by hand see <see cref="GrabThrow"/>.</summary>
    internal static class ThrowArc
    {
        /// <summary>They land when the clip of the fall does.</summary>
        public const int Ticks = FallPath.LandTick;

        /// <summary>High enough to clear the one who throws.</summary>
        private const float Height = 1.7f;

        /// <summary>The one who throws turns under them: not before the pull has taken them off the floor, and done when they come down.</summary>
        private const int TurnFrom = 3;
        private const int TurnUntil = 16;

        /// <summary>Meters. Somebody thrown over a shoulder lies with the head toward the thrower, so without this it would lie on their feet.</summary>
        private const float LiesFartherBy = 0.55f;

        /// <summary>Whether somebody is in the air after a throw.</summary>
        public static bool Carries(FighterState side) => WasThrown(side) && side.Frame < Ticks;

        /// <summary>True on the one frame on which they hit the floor.</summary>
        public static bool LandsNow(FighterState side) => WasThrown(side) && side.JustReached(Ticks);

        /// <summary>How far the one who throws has come around, 0 to 1.</summary>
        /// <param name="frame">Ticks since the throw. 0 is the hit itself.</param>
        public static float TurnedAt(int frame) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TurnFrom, TurnUntil, frame));

        /// <param name="frame">Ticks since the throw. 0 is the hit itself.</param>
        public static Vector3 At(Vector3 from, Vector3 to, float frame)
        {
            var way = Mathf.Clamp01(frame / Ticks);
            return Vector3.Lerp(from, to, way) + Vector3.up * (Height * 4f * way * (1f - way));
        }

        /// <summary>How much farther from the thrower the body is shown than combat has it. Gone once they have come around on the way up.</summary>
        /// <param name="turned">How far they have come around, 0 to 1.</param>
        public static float FartherBy(float frame, float turned) =>
            LiesFartherBy * Mathf.SmoothStep(0f, 1f, frame / Ticks) * (1f - turned);

        /// <summary>Whether somebody is down after a throw, in the air or on the floor.</summary>
        public static bool WasThrown(FighterState side) =>
            side.Action == FighterAction.Down && side.HitBy?.PullTo < 0 && side.HitBy.Effect != MoveEffect.Grab;
    }
}
