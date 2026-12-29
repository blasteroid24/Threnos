using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Where a finisher or the opening scene wants the camera on one combat tick. The default leaves the camera alone.</summary>
    internal readonly struct FinisherShot
    {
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
    }
}
