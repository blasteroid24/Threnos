using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// A figure of flat folded paper on Oriel's skeleton. It plays her clips in small stiff steps, unfolds from one line, trembles, is
    /// torn and crumples into a ball. It knows nothing of the fight.
    /// </summary>
    internal sealed class PaperFigure : MonoBehaviour
    {
        /// <summary>A sheet folded shut still has the thickness of its layers.</summary>
        public const float Thinnest = 0.03f;

        private static readonly int BallId = Shader.PropertyToID("_Ball");
        private static readonly int RipId = Shader.PropertyToID("_Rip");
        private static readonly int RustleId = Shader.PropertyToID("_Rustle");

        [SerializeField, Tooltip("On the object clips are made for: the parent of the hips.")] private Animator _animator;
        [SerializeField] private Transform _hips;
        [SerializeField] private SkinnedMeshRenderer _paper;
        [SerializeField, Tooltip("Stays flat on the floor.")] private MeshRenderer _shadow;

        private MaterialPropertyBlock _properties;
        private ClipPlayer _player;
        private Quaternion _shadowFlat;
        private float _shadowHeight;
        private Vector4 _ball;
        private Vector4 _rip;
        private Vector4 _rustle;

        public bool IsShown => gameObject.activeSelf;

        /// <summary>In the world. Where the ball is when it crumples.</summary>
        public Vector3 Middle => _hips.position;

        /// <summary>From 0, spread out, to 1, a ball.</summary>
        internal float Crumpled => _ball.w;

        /// <summary>Call once, before anything is shown.</summary>
        public void Prepare(IEnumerable<AnimationClip> clips)
        {
            _properties = new MaterialPropertyBlock();
            _player = new ClipPlayer(_animator, clips);
            _shadowFlat = _shadow.transform.rotation;
            _shadowHeight = _shadow.transform.position.y;
            Hide();
        }

        public void Hide()
        {
            // When a scene is left, its objects go in any order.
            if (this == null) return;

            // Off, not only out of sight: most fights have no paper in them.
            gameObject.SetActive(false);
            _ball = _rip = _rustle = Vector4.zero;
        }

        /// <summary>Puts it into one moment of a clip.</summary>
        /// <param name="open">0 is folded shut to a line, 1 is all of it.</param>
        /// <param name="lean">Degrees toward where it looks.</param>
        /// <param name="shadow">The shadow under the fighters, which each arena has its own of.</param>
        public void Show(AnimationClip clip, float seconds, in Pose place, float open, float lean, Material shadow)
        {
            transform.SetPositionAndRotation(place.position, place.rotation * Quaternion.Euler(lean, 0f, 0f));
            transform.localScale = new Vector3(1f, 1f, Mathf.Max(Thinnest, open));
            if (!IsShown) gameObject.SetActive(true);
            _player.Show(clip, seconds);
            _shadow.sharedMaterial = shadow;
            var middle = Middle;
            _shadow.transform.SetPositionAndRotation(new Vector3(middle.x, _shadowHeight, middle.z), _shadowFlat);
        }

        /// <param name="middle">Where the ball is.</param>
        /// <param name="share">From 0, spread out, to 1, a ball.</param>
        public void Crumple(Vector3 middle, float share)
        {
            _ball = middle;
            _ball.w = share;
        }

        /// <param name="apart">Each half is moved this far, one of them the other way.</param>
        public void Rip(Vector3 apart) => _rip = apart;

        /// <param name="meters">How far its corners tremble.</param>
        /// <param name="turn">Another number gives another tremble.</param>
        public void Rustle(float meters, float turn) => _rustle = new Vector4(meters, turn);

        /// <summary>Hands the shape over to be drawn. Call last on each tick on which it is shown.</summary>
        public void Upload()
        {
            _properties.SetVector(BallId, _ball);
            _properties.SetVector(RipId, _rip);
            _properties.SetVector(RustleId, _rustle);
            _paper.SetPropertyBlock(_properties);
        }

        private void OnDestroy() => _player?.Dispose();
    }
}
