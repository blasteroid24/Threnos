using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Which expression a move has on which combat frame. Between two keys it goes over evenly.</summary>
    [Serializable]
    internal struct FaceTrack
    {
        [Serializable]
        public struct Key
        {
            public int Frame;
            public FaceLook Look;
        }

        [SerializeField, Tooltip("In the order of their frames.")] private Key[] _keys;

        public FaceLook At(float frame)
        {
            if (_keys == null || _keys.Length == 0) return default;
            if (frame <= _keys[0].Frame) return _keys[0].Look;

            for (var i = 1; i < _keys.Length; i++)
            {
                if (frame >= _keys[i].Frame) continue;

                var passed = (frame - _keys[i - 1].Frame) / (_keys[i].Frame - _keys[i - 1].Frame);
                return FaceLook.Lerp(_keys[i - 1].Look, _keys[i].Look, passed);
            }

            return _keys[^1].Look;
        }
    }
}
