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

        [SerializeField, Tooltip("The move's id in the fighter file.")] private string _moveId;
        [SerializeField] private AnimationClip _clip;
        [SerializeField, Tooltip("Seconds into the clip when the strike is fully out.")] private float _hitTime;
        [SerializeField, Tooltip("Seconds into the clip when the strike starts to pull back.")] private float _leaveTime;
        [SerializeField, Tooltip("Meters from the fighter to the striking foot at the hit.")] private float _reach;

        public string MoveId => _moveId;
        public AnimationClip Clip => _clip;
        public float Reach => _reach;

        /// <summary>Which moment of the clip belongs to a combat frame. The first active frame is always the hit.</summary>
        public float TimeAt(in MoveFrames frames, int frame)
        {
            switch (frames.PhaseAt(frame))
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
