using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The animation of a finisher after it connects: a run of strikes, then an ending.</summary>
    [CreateAssetMenu(menuName = "Threnos/Captured finisher")]
    internal sealed class CapturedFinisher : ScriptableObject
    {
        [SerializeField, Tooltip("Optional. All of it in one clip, one frame for each combat tick. Then the rest is not used.")]
        private AnimationClip _whole;
        [SerializeField, Tooltip("Meters from the target, for someone who strikes from farther away. 0 is up close.")]
        private float _standOff;
        [SerializeField, Tooltip("One for each strike, in order.")] private CapturedMove[] _strikes;
        [SerializeField, Tooltip("Turns away from the target and stays there, or is the last blow.")]
        private AnimationClip _ending;
        [SerializeField, Tooltip("Seconds into the ending when the body has come to rest, or when the last blow is out.")]
        private float _restTime;
        [SerializeField, Tooltip("On: the ending is the last blow, and lands with the burst.")] private bool _endsWithBlow;

        public AnimationClip Whole => _whole;
        public float StandOff => _standOff;
        public AnimationClip Ending => _ending;
        public float RestTime => _restTime;
        public bool EndsWithBlow => _endsWithBlow;
        public IEnumerable<AnimationClip> Clips =>
            _whole != null ? new[] { _whole } : _strikes.Select(strike => strike.Clip).Append(_ending);

        public CapturedMove StrikeAt(int index) => _strikes[index % _strikes.Length];
    }
}
