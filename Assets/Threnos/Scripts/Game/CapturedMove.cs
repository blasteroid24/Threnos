using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// A captured animation for one move. The clip can have any speed: combat's frame data decides when it hits,
    /// and the clip is stretched to fit.
    /// </summary>
    [CreateAssetMenu(menuName = "Threnos/Captured move")]
    internal sealed class CapturedMove : ScriptableObject
    {
        private const float StartupPull = 0.25f;
        private const float ShortWindUpFrom = 0.45f;

        [SerializeField, Tooltip("The move's id in the fighter file.")] private string _moveId;
        [SerializeField] private AnimationClip _clip;
        [SerializeField, Tooltip("Seconds into the clip when the strike is fully out.")] private float _hitTime;
        [SerializeField, Tooltip("Seconds into the clip when the strike starts to pull back.")] private float _leaveTime;
        [SerializeField, Tooltip("Meters from the fighter to the end of the strike at the hit.")] private float _reach;
        [SerializeField, Tooltip("Meters the body may give way up close. A limb that is still too long folds.")]
        private float _mostStepBack;
        [SerializeField, Tooltip("On: it works without the limb touching anybody, so the body stays in its place.")]
        private bool _worksFromAfar;
        [SerializeField, Tooltip("On: it strikes with the other arm or leg than another fighter's move of the same name.")]
        private bool _isMirrored;
        [SerializeField, Tooltip("On: it strikes with the limb below, whatever another fighter's move of the same name does.")]
        private bool _hasOwnLimb;
        [SerializeField] private StrikeLimb _limb;
        [SerializeField, Tooltip("Only for a grab. The clip above is then the throw.")] private CapturedGrab _grab;

        public string MoveId => _moveId;
        public AnimationClip Clip => _clip;
        public float Reach => _reach;
        public float MostStepBack => _mostStepBack;

        /// <summary>Whether it strikes with the other arm or leg than <see cref="PlaceholderPoses.StrikeFor"/> says.</summary>
        public bool IsMirrored => _isMirrored;

        public bool WorksFromAfar => _worksFromAfar;

        /// <summary>Null for everything that is not a grab.</summary>
        public CapturedGrab Grab => _grab;

        /// <param name="usual">What <see cref="PlaceholderPoses.StrikeFor"/> says it strikes with.</param>
        public StrikeLimb LimbOr(StrikeLimb usual) => _hasOwnLimb ? _limb : usual;

        /// <summary>The moment to show when a finisher uses the move as one quick strike.</summary>
        /// <param name="ticks">Ticks since the hit, below 0 before it.</param>
        /// <param name="windUpTicks">How long before the hit the strike starts. It skips the slow gather, and
        /// waits drawn back until then.</param>
        /// <param name="holdTicks">How long the strike stays out.</param>
        public float TimeAroundHit(float ticks, int windUpTicks, int holdTicks)
        {
            if (ticks >= 0) return Mathf.Lerp(_hitTime, _leaveTime, ticks / holdTicks);
            var progress = Mathf.Max(0f, 1f + ticks / windUpTicks);
            return _hitTime * Mathf.Lerp(ShortWindUpFrom, 1f, progress * progress);
        }

        /// <summary>Which moment of the clip belongs to a combat frame. The first active frame is always the hit.</summary>
        /// <param name="frame">Slow motion also shows the moments between two frames.</param>
        public float TimeAt(in MoveFrames frames, float frame)
        {
            switch (frames.PhaseAt(Mathf.Max(1, Mathf.FloorToInt(frame))))
            {
                case MovePhase.Startup:
                    // Starts a little slower and ends a little faster, so the strike snaps out.
                    var startup = frame / (float)frames.FirstActiveFrame;
                    return _hitTime * Mathf.Lerp(startup, startup * startup, StartupPull);
                case MovePhase.Active:
                    return Mathf.Lerp(_hitTime, _leaveTime, (frame - frames.FirstActiveFrame) / (float)frames.Active);
                default:
                    var recovery = (frame - frames.Startup - frames.Active) / (float)frames.Recovery;
                    return Mathf.Lerp(_leaveTime, _clip.length, recovery);
            }
        }
    }
}
