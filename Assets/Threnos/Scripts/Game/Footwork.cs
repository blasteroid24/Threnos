using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The clips a fighter shows between moves. They stay on the spot: combat moves the fighter, and the walks play as
    /// fast as the fighter really goes, so standing feet do not slide.
    /// </summary>
    [CreateAssetMenu(menuName = "Threnos/Footwork")]
    internal sealed class Footwork : ScriptableObject
    {
        [SerializeField] private AnimationClip _stance;
        [SerializeField] private AnimationClip _guard;
        [SerializeField] private AnimationClip _walkForward;
        [SerializeField, Tooltip("Meters one loop of the clip covers.")] private float _forwardStride;
        [SerializeField] private AnimationClip _walkBack;
        [SerializeField, Tooltip("Meters one loop of the clip covers.")] private float _backStride;
        [SerializeField] private AnimationClip _sidestepLeft;
        [SerializeField] private AnimationClip _sidestepRight;
        [SerializeField] private AnimationClip _dashForward;
        [SerializeField] private AnimationClip _dashBack;

        public AnimationClip Stance => _stance;
        public AnimationClip Guard => _guard;
        public AnimationClip WalkForward => _walkForward;
        public float ForwardStride => _forwardStride;
        public AnimationClip WalkBack => _walkBack;
        public float BackStride => _backStride;
        public AnimationClip SidestepLeft => _sidestepLeft;
        public AnimationClip SidestepRight => _sidestepRight;
        public AnimationClip DashForward => _dashForward;
        public AnimationClip DashBack => _dashBack;

        public IEnumerable<AnimationClip> Clips =>
            new[]
            {
                _stance, _guard, _walkForward, _walkBack, _sidestepLeft, _sidestepRight, _dashForward, _dashBack,
            };
    }
}
