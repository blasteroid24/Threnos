using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The clips a fighter shows when it is hit, falls and gets up. They stay on the spot: combat does the sliding.</summary>
    [CreateAssetMenu(menuName = "Threnos/Reactions")]
    internal sealed class Reactions : ScriptableObject
    {
        /// <summary>A clip and the moment in it where the body is bent the farthest.</summary>
        [Serializable]
        public struct Flinch
        {
            public AnimationClip Clip;
            [Tooltip("Seconds into the clip.")] public float Peak;
        }

        [SerializeField] private Flinch _head;
        [SerializeField] private Flinch _headHard;
        [SerializeField] private Flinch _body;
        [SerializeField] private Flinch _bodyHard;
        [SerializeField] private Flinch _leg;
        [SerializeField, Tooltip("Knocked back on their feet, for the heaviest hits.")] private Flinch _stagger;
        [SerializeField] private Flinch _blockHard;
        [SerializeField, Tooltip("Thrown on the back. The peak is the landing.")] private Flinch _fall;
        [SerializeField, Tooltip("Begins where the fall ends.")] private AnimationClip _getUp;
        [SerializeField, Tooltip("The last hit of a round. The peak is the landing.")] private Flinch _knockout;

        public Flinch Head => _head;
        public Flinch HeadHard => _headHard;
        public Flinch Body => _body;
        public Flinch BodyHard => _bodyHard;
        public Flinch Leg => _leg;
        public Flinch Stagger => _stagger;
        public Flinch BlockHard => _blockHard;
        public Flinch Fall => _fall;
        public AnimationClip GetUp => _getUp;
        public Flinch Knockout => _knockout;

        public IEnumerable<AnimationClip> Clips => new[]
            {
                _head, _headHard, _body, _bodyHard, _leg, _stagger, _blockHard, _fall, _knockout,
            }
            .Select(flinch => flinch.Clip).Append(_getUp);
    }
}
