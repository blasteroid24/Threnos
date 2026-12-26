using System.Collections.Generic;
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
        [SerializeField, Range(0f, 1f), Tooltip("Optional. The share of the startup after which the body stands where it strikes from, for a clip that steps first. At 0 only at the hit.")]
        private float _inPlaceAt;
        [SerializeField, Tooltip("On: it works without the limb touching anybody, so the body stays in its place.")]
        private bool _worksFromAfar;
        [SerializeField, Tooltip("On: it strikes with the other arm or leg than another fighter's move of the same name.")]
        private bool _isMirrored;
        [SerializeField, Tooltip("On: it strikes with the limb below, whatever another fighter's move of the same name does.")]
        private bool _hasOwnLimb;
        [SerializeField] private StrikeLimb _limb;
        [SerializeField, Tooltip("Only for a grab. The clip above is then the throw.")] private CapturedGrab _grab;

        [Header("Optional")]
        [SerializeField, Tooltip("Instead of the clip when a heavy stored hit goes back. It hits and pulls back at the same moments.")]
        private AnimationClip _heavyClip;
        [SerializeField, Tooltip("Instead of the clip after the active frames when it caught nobody. As long as the clip, and the same until then.")]
        private AnimationClip _missedClip;
        [SerializeField, Tooltip("How somebody who stands takes it. The peak is where they are bent the farthest.")]
        private Reactions.Flinch _victim;
        [SerializeField, Tooltip("The same for a heavy stored hit.")] private Reactions.Flinch _heavyVictim;
        [SerializeField, Tooltip("How somebody falls who is thrown down by it. The peak is the landing, and it ends where getting up begins.")]
        private Reactions.Flinch _thrown;
        [SerializeField, Tooltip("How somebody takes it who is kicked off the floor by it, or hangs in the air already. The peak is where they are bent the farthest.")]
        private Reactions.Flinch _flying;
        [SerializeField, Tooltip("Goes on from the tick on which the move caught a blow.")] private AnimationClip _catch;
        [SerializeField, Tooltip("By the frames of the move.")] private FaceTrack _face;
        [SerializeField, Tooltip("The same for a heavy stored hit.")] private FaceTrack _heavyFace;
        [SerializeField, Tooltip("By the ticks since the blow was caught.")] private FaceTrack _catchFace;

        public string MoveId => _moveId;
        public AnimationClip Clip => _clip;
        public float Reach => _reach;
        public float MostStepBack => _mostStepBack;

        /// <summary>The share of the startup in which the body gives way or steps in.</summary>
        public float InPlaceAt => _inPlaceAt > 0f ? _inPlaceAt : 1f;

        /// <summary>Whether it strikes with the other arm or leg than <see cref="PlaceholderPoses.StrikeFor"/> says.</summary>
        public bool IsMirrored => _isMirrored;

        public bool WorksFromAfar => _worksFromAfar;

        /// <summary>Null for everything that is not a grab.</summary>
        public CapturedGrab Grab => _grab;

        /// <summary>Seconds into the clip when the strike is fully out.</summary>
        public float HitTime => _hitTime;

        /// <summary>Null for a move that catches nothing.</summary>
        public AnimationClip Catch => _catch;

        public FaceTrack CatchFace => _catchFace;

        /// <summary>Every clip the fighter shows for this move.</summary>
        public IEnumerable<AnimationClip> OwnClips
        {
            get
            {
                yield return _clip;
                if (_heavyClip != null) yield return _heavyClip;
                if (_missedClip != null) yield return _missedClip;
                if (_catch != null) yield return _catch;
                if (_grab != null) yield return _grab.Miss;
            }
        }

        /// <summary>Every clip the other body shows for this move.</summary>
        public IEnumerable<AnimationClip> TargetClips
        {
            get
            {
                if (_victim.Clip != null) yield return _victim.Clip;
                if (_heavyVictim.Clip != null) yield return _heavyVictim.Clip;
                if (_thrown.Clip != null) yield return _thrown.Clip;
                if (_flying.Clip != null) yield return _flying.Clip;
                if (_grab != null) yield return _grab.Target;
            }
        }

        /// <param name="isHeavy">Whether a heavy stored hit goes back with it.</param>
        public AnimationClip ClipFor(bool isHeavy) => isHeavy && _heavyClip != null ? _heavyClip : _clip;

        /// <summary>Null for a move that ends the same way whether it caught somebody or not.</summary>
        public AnimationClip MissedClip => _missedClip;

        /// <summary>Without a clip for most moves. Then the usual reactions do.</summary>
        public Reactions.Flinch VictimFor(bool isHeavy) =>
            isHeavy && _heavyVictim.Clip != null ? _heavyVictim : _victim;

        /// <summary>Without a clip for most moves. Then the usual falls do.</summary>
        public Reactions.Flinch Thrown => _thrown;

        /// <summary>Without a clip for most moves. Then the usual flights do.</summary>
        public Reactions.Flinch Flying => _flying;

        public FaceTrack FaceFor(bool isHeavy) => isHeavy && _heavyClip != null ? _heavyFace : _face;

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
