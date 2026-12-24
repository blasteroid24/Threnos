using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A place to film from. The lens is always the one of the fight.</summary>
    [Serializable]
    internal struct CameraSpot
    {
        [SerializeField] private Vector3 _position;
        [SerializeField] private Vector3 _lookAt;
        [SerializeField, Range(-0.5f, 0.5f)]
        [Tooltip("How far right of the middle that point is shown, as a share of the picture's width on any screen.")]
        private float _across;

        public Quaternion Rotation => Quaternion.LookRotation(_lookAt - _position, Vector3.up);

        public Vector3 PositionFor(Camera camera)
        {
            var height = 2f * Vector3.Distance(_position, _lookAt) * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return _position - Rotation * Vector3.right * (_across * height * camera.aspect);
        }
    }
}
