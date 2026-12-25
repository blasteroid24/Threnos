using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>What a grab needs besides the clip of its throw: a clip for a miss, and the other body.</summary>
    [CreateAssetMenu(menuName = "Threnos/Captured grab")]
    internal sealed class CapturedGrab : ScriptableObject
    {
        [SerializeField, Tooltip("As long as the clip of the throw, and the same until the grip.")] private AnimationClip _miss;
        [SerializeField, Tooltip("The one who is thrown, from the grip on. On the spot.")] private AnimationClip _target;
        [SerializeField, Tooltip("Seconds into the clip of the throw when he takes hold.")] private float _gripTime;
        [SerializeField, Tooltip("Seconds from the grip until the body meets the floor.")] private float _landTime;
        [SerializeField, Tooltip(
            "Where the thrown one stands, as seen by the thrower before the throw: x right, y up, z forward, in meters. " +
            "All the time facing the thrower's front.")]
        private Vector3[] _way = Array.Empty<Vector3>();
        [SerializeField, Tooltip("Points of the way in one second.")] private float _pointsPerSecond = 60f;

        public AnimationClip Miss => _miss;
        public AnimationClip Target => _target;
        public float GripTime => _gripTime;
        public float LandTime => _landTime;

        /// <summary>Where the way ends.</summary>
        public Vector3 End => _way[^1];

        /// <param name="seconds">Since the grip.</param>
        public Vector3 WayAt(float seconds)
        {
            var point = Mathf.Clamp(seconds * _pointsPerSecond, 0f, _way.Length - 1);
            var before = Mathf.Min((int)point, _way.Length - 2);
            return Vector3.Lerp(_way[before], _way[before + 1], point - before);
        }
    }
}
