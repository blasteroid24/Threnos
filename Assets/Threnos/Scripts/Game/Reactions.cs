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
        [SerializeField, Tooltip("Optional. Without it a light blow on the guard uses a pose.")] private Flinch _blockLight;
        [SerializeField, Tooltip("Thrown on the back. The peak is the landing.")] private Flinch _fall;
        [SerializeField, Tooltip("Legs swept away. The peak is the landing, and it ends like the fall.")]
        private Flinch _sweepFall;
        [SerializeField, Tooltip("Folded over a knee or a kick from below.")] private Flinch _lifted;
        [SerializeField, Tooltip("Moves that throw the head back, however light they are.")]
        private string[] _staggeringMoves = Array.Empty<string>();
        [SerializeField, Tooltip("The moves that fold the body like that.")] private string[] _liftingMoves = Array.Empty<string>();
        [SerializeField, Tooltip("Begins where the fall ends.")] private AnimationClip _getUp;
        [SerializeField, Tooltip("The last hit of a round. The peak is the landing.")] private Flinch _knockout;
        [SerializeField, Tooltip("Optional. Beaten by a light blow to the head. Starts bent by the blow, like the next two. The peak is the landing.")]
        private Flinch _knockoutHead;
        [SerializeField, Tooltip("Optional. Beaten by a blow to the body.")] private Flinch _knockoutBody;
        [SerializeField, Tooltip("Optional. Beaten by a blow to the legs.")] private Flinch _knockoutLegs;
        [SerializeField, Tooltip("Optional. Goes on from the landing of anybody who was thrown and does not get up. The peak is the landing.")]
        private Flinch _staysDown;
        [SerializeField, Tooltip("Kicked off the floor. Optional, like the next three: the reactions above stand in.")]
        private Flinch _launched;
        [SerializeField, Tooltip("Hit again while in the air.")] private Flinch _airHit;
        [SerializeField, Tooltip("Coming down out of the air. The peak is when the body meets the floor.")]
        private Flinch _airFall;
        [SerializeField, Tooltip("Goes on from there and ends where getting up begins. The peak is when the body meets the floor.")]
        private Flinch _airLand;

        public Flinch Head => _head;
        public Flinch HeadHard => _headHard;
        public Flinch Body => _body;
        public Flinch BodyHard => _bodyHard;
        public Flinch Leg => _leg;
        public Flinch Stagger => _stagger;
        public Flinch BlockHard => _blockHard;
        public Flinch BlockLight => _blockLight;
        public Flinch Fall => _fall;
        public Flinch SweepFall => _sweepFall;
        public Flinch Lifted => _lifted;
        public AnimationClip GetUp => _getUp;
        public Flinch Knockout => _knockout;
        public Flinch KnockoutHead => _knockoutHead;
        public Flinch KnockoutBody => _knockoutBody;
        public Flinch KnockoutLegs => _knockoutLegs;
        public Flinch StaysDown => _staysDown;
        public Flinch Launched => Or(_launched, _lifted);
        public Flinch AirHit => Or(_airHit, _bodyHard);
        public Flinch AirFall => Or(_airFall, _fall);

        /// <summary>The fall itself goes on after its landing, so without a clip for this it is not left.</summary>
        public Flinch AirLand => Or(_airLand, AirFall);

        /// <summary>Whether there is a clip for somebody who hangs in the air and is hit there.</summary>
        public bool HasAirHit => _airHit.Clip != null;

        public bool Staggers(string moveId) => Array.IndexOf(_staggeringMoves, moveId) >= 0;

        public bool Lifts(string moveId) => Array.IndexOf(_liftingMoves, moveId) >= 0;

        public IEnumerable<AnimationClip> Clips => new[]
            {
                _head, _headHard, _body, _bodyHard, _leg, _stagger, _blockHard, _fall, _sweepFall, _lifted, _knockout,
                Launched, AirHit, AirFall, AirLand,
            }
            .Select(flinch => flinch.Clip).Append(_getUp).Concat(Optional(_blockLight))
            .Concat(Optional(_knockoutHead)).Concat(Optional(_knockoutBody)).Concat(Optional(_knockoutLegs))
            .Concat(Optional(_staysDown));

        private static IEnumerable<AnimationClip> Optional(Flinch flinch)
        {
            if (flinch.Clip != null) yield return flinch.Clip;
        }

        private static Flinch Or(in Flinch own, in Flinch standIn) => own.Clip != null ? own : standIn;
    }
}
