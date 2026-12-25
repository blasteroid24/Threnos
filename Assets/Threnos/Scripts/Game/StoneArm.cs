using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Bako's stone side. No clip moves the blocks on the shoulder, so each one turns part of the way with the arm,
    /// more the closer it sits to it. It reads the shape of the skeleton once, standing with arms out.
    /// </summary>
    internal sealed class StoneArm : MonoBehaviour
    {
        [Serializable]
        private struct Block
        {
            public Transform Bone;
            [Range(0f, 1f), Tooltip("How much of the arm's swing it follows.")] public float Follow;
        }

        [SerializeField] private Transform _upperArm;
        [SerializeField] private Transform _lowerArm;
        [SerializeField, Tooltip("On the same parent as the upper arm.")] private Block[] _blocks;
        [SerializeField, Range(0f, 1f), Tooltip("Thick stone fingers would sink into each other in a full fist.")]
        private float _fingerShare;

        private Quaternion _armRest;
        private Vector3 _armAlong;
        private Quaternion[] _blockRest;

        /// <summary>How far the right fingers close; 1 is a full fist. Bare fingers close all the way.</summary>
        public float FingerShare => IsWorn ? _fingerShare : 1f;

        /// <summary>Whether the stone hand is still on. Without it nothing holds the arm back.</summary>
        public bool IsWorn { get; set; } = true;

        /// <summary>Call once per combat tick, when the body has its pose.</summary>
        public void Tick()
        {
            var turn = Quaternion.Inverse(_armRest) * _upperArm.localRotation;
            // An arm that only rolls about its own length must not turn the shoulder.
            var swing = _armRest * Quaternion.FromToRotation(_armAlong, turn * _armAlong) * Quaternion.Inverse(_armRest);
            for (var i = 0; i < _blocks.Length; i++)
                _blocks[i].Bone.localRotation =
                    Quaternion.Slerp(Quaternion.identity, swing, _blocks[i].Follow) * _blockRest[i];
        }

        private void Awake()
        {
            _armRest = _upperArm.localRotation;
            _armAlong = _lowerArm.localPosition.normalized;
            _blockRest = new Quaternion[_blocks.Length];
            for (var i = 0; i < _blocks.Length; i++)
            {
                if (_blocks[i].Bone.parent != _upperArm.parent)
                    throw new InvalidOperationException($"{_blocks[i].Bone.name} must be on the same parent as the arm.");
                _blockRest[i] = _blocks[i].Bone.localRotation;
            }
        }
    }
}
