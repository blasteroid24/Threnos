using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The space Moonfall is drawn in. Its middle is on the floor where he stands at the first palm. Places are given as x toward the
    /// camera of the fight, y up and z toward the target, in meters.
    /// </summary>
    internal readonly struct MoonfallStage
    {
        /// <summary>Where the body goes that is kicked into the moon: away from the camera and ahead. The clips are drawn for it.</summary>
        public static readonly Vector3 Throw = new Vector3(-0.788f, 0f, 0.616f);

        /// <summary>Across that way, level.</summary>
        public static readonly Vector3 Across = new Vector3(0.616f, 0f, 0.788f);

        private readonly Vector3 _middle;
        private readonly Vector3 _right;
        private readonly Vector3 _ahead;

        /// <param name="ahead">Level, from him to the target.</param>
        /// <param name="view">Where the camera of the fight stands.</param>
        public MoonfallStage(Vector3 middle, Vector3 ahead, Vector3 view)
        {
            _middle = middle;
            _ahead = ahead.normalized;
            _right = Vector3.Cross(Vector3.up, _ahead);
            Side = Vector3.Dot(view - middle, _right) < 0f ? -1f : 1f;
        }

        /// <summary>1 when the fight is seen from his right, -1 from his left.</summary>
        public float Side { get; }

        public Quaternion Rotation => Quaternion.LookRotation(_ahead, Vector3.up);

        /// <summary>A place that is the same for the bodies, whichever side the camera is on.</summary>
        public Vector3 World(Vector3 place) => _middle + _right * place.x + Vector3.up * place.y + _ahead * place.z;

        /// <summary>A place that changes sides with the camera.</summary>
        public Vector3 Seen(Vector3 place) => World(new Vector3(place.x * Side, place.y, place.z));
    }
}
