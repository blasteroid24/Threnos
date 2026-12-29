using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Where a finisher or the opening scene wants the camera on one combat tick. The default leaves the camera alone.</summary>
    internal readonly struct FinisherShot
    {
        /// <summary>Meters, and degrees. More than that in one tick is a cut to another shot.</summary>
        private const float FarthestMove = 0.6f;
        private const float WidestZoom = 4f;

        public FinisherShot(Vector3 position, Vector3 target, float fieldOfView, float share, bool isInSky)
        {
            Position = position;
            Target = target;
            FieldOfView = fieldOfView;
            Share = share;
            IsInSky = isInSky;
        }

        public Vector3 Position { get; }

        /// <summary>What the camera looks at.</summary>
        public Vector3 Target { get; }

        public float FieldOfView { get; }

        /// <summary>0 is the usual view of the fight, 1 is only this shot.</summary>
        public float Share { get; }

        /// <summary>Far above the arena, which must not be in the picture.</summary>
        public bool IsInSky { get; }

        /// <summary>The view between two ticks. A cut stays a cut.</summary>
        /// <param name="share">0 is the shot before, 1 this one.</param>
        public FinisherShot After(in FinisherShot before, float share)
        {
            if (share >= 1f || before.Share <= 0f || Share <= 0f || before.IsInSky != IsInSky ||
                (Position - before.Position).sqrMagnitude > FarthestMove * FarthestMove ||
                (Target - before.Target).sqrMagnitude > FarthestMove * FarthestMove ||
                Mathf.Abs(FieldOfView - before.FieldOfView) > WidestZoom)
                return this;

            return new FinisherShot(
                Vector3.Lerp(before.Position, Position, share), Vector3.Lerp(before.Target, Target, share),
                Mathf.Lerp(before.FieldOfView, FieldOfView, share), Mathf.Lerp(before.Share, Share, share), IsInSky);
        }
    }
}
