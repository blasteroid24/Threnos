using System.Collections.Generic;
using System.Linq;
using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The animation of a finisher after it connects: a run of strikes, then an ending.</summary>
    [CreateAssetMenu(menuName = "Threnos/Captured finisher")]
    internal sealed class CapturedFinisher : ScriptableObject
    {
        [SerializeField, Tooltip("Optional. All of it in one clip, one frame for each combat tick. Then the rest is not used.")]
        private AnimationClip _whole;
        [SerializeField, Tooltip("On: it goes over and around the target, so no limb stops in front of it. Only for one whole clip.")]
        private bool _passesTarget;
        [SerializeField, Tooltip("Meters from the target, for someone who strikes from farther away. 0 is up close.")]
        private float _standOff;
        [SerializeField, Tooltip("Meters the strikes lift the target, all together. 0: nobody is lifted, or their clip does it.")]
        private float _targetLift;
        [SerializeField, Tooltip("Optional. The target during all of it, one frame for each combat tick. Always on the spot.")]
        private AnimationClip _victim;
        [SerializeField, Tooltip("Optional. Which limb lands each strike, and then the burst. Only for one whole clip.")]
        private StrikeLimb[] _limbs;
        [SerializeField, Tooltip("Optional. How open the hands are by combat ticks: 0 a fist, 1 flat. Only for one whole clip.")]
        private AnimationCurve _openHands;
        [SerializeField, Tooltip("Ticks after the burst until the winner steps back. 0: at the usual time.")]
        private int _stepBackAfter;
        [SerializeField, Tooltip("Optional. The expressions during all of it, by combat ticks.")] private FaceTrack _face;
        [SerializeField, Tooltip("One for each strike, in order.")] private CapturedMove[] _strikes;
        [SerializeField, Tooltip("Turns away from the target and stays there, or is the last blow.")]
        private AnimationClip _ending;
        [SerializeField, Tooltip("Seconds into the ending when the body has come to rest, or when the last blow is out.")]
        private float _restTime;
        [SerializeField, Tooltip("On: the ending is the last blow, and lands with the burst.")] private bool _endsWithBlow;

        public AnimationClip Whole => _whole;
        public bool PassesTarget => _passesTarget;
        public float StandOff => _standOff;
        public float TargetLift => _targetLift;
        public AnimationClip Victim => _victim;
        public int StepBackAfter => _stepBackAfter > 0 ? _stepBackAfter : FinisherPath.UsualStepBack;
        public FaceTrack Face => _face;
        public bool HasLimbs => _limbs != null && _limbs.Length > 0;
        public AnimationClip Ending => _ending;
        public float RestTime => _restTime;
        public bool EndsWithBlow => _endsWithBlow;
        public IEnumerable<AnimationClip> Clips
        {
            get
            {
                var own = _whole != null ? new[] { _whole } : _strikes.Select(strike => strike.Clip).Append(_ending);
                return _victim != null ? own.Append(_victim) : own;
            }
        }

        /// <param name="frame">In slow motion it can lie between two.</param>
        /// <returns>0 a fist, 1 a flat hand.</returns>
        public float OpenHandsAt(float frame) => _openHands == null ? 0f : _openHands.Evaluate(frame);

        /// <summary>The limb of the strike that lands on this frame, or of the next one.</summary>
        public StrikeLimb LimbAt(FinisherData finisher, int frame)
        {
            var strike = Mathf.CeilToInt((frame - finisher.FirstStrike) / (float)finisher.StrikeGap);
            return _limbs[Mathf.Clamp(strike, 0, _limbs.Length - 1)];
        }

        public CapturedMove StrikeAt(int index) => _strikes[index % _strikes.Length];
    }
}
