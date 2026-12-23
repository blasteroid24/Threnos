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

        public Vector3 Position => _position;
        public Vector3 LookAt => _lookAt;
    }
}
