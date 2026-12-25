using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// A paper copy of Oriel: her own body with few flat faces, on her skeleton. It plays her clips and folds shut like a fan. It knows
    /// nothing of the fight.
    /// </summary>
    internal sealed class PaperFigure : MonoBehaviour
    {
        /// <summary>A sheet folded shut still has the thickness of its layers.</summary>
        public const float Thinnest = 0.03f;

        private static readonly int PleatId = Shader.PropertyToID("_Pleat");
        private static readonly int OpenId = Shader.PropertyToID("_Open");

        [SerializeField, Tooltip("On the object clips are made for: the parent of the hips.")] private Animator _animator;
        [SerializeField] private Transform _hips;
        [SerializeField] private SkinnedMeshRenderer _paper;
        [SerializeField, Tooltip("Stays flat on the floor.")] private MeshRenderer _shadow;

        private MaterialPropertyBlock _properties;
        private ClipPlayer _player;
        private Quaternion _shadowFlat;
        private float _shadowHeight;

        public bool IsShown => gameObject.activeSelf;

        /// <summary>In the world.</summary>
        public Vector3 Middle => _hips.position;

        /// <summary>0 is folded shut to a line, 1 is all of it.</summary>
        internal float Open { get; private set; }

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

            // Off, not only out of sight: most of a fight has no copies in it.
            gameObject.SetActive(false);
        }

        /// <summary>Puts it into one moment of a clip.</summary>
        /// <param name="open">0 is folded shut to a line, 1 is all of it.</param>
        /// <param name="shadow">The shadow under the fighters, which each arena has its own of.</param>
        public void Show(AnimationClip clip, float seconds, in Pose place, float open, Material shadow)
        {
            transform.SetPositionAndRotation(place.position, place.rotation);
            if (!IsShown) gameObject.SetActive(true);
            _player.Show(clip, seconds);
            _shadow.sharedMaterial = shadow;
            var middle = Middle;
            _shadow.transform.SetPositionAndRotation(new Vector3(middle.x, _shadowHeight, middle.z), _shadowFlat);

            Open = open;
            var ahead = place.forward;
            _properties.SetVector(PleatId, new Vector4(place.position.x, place.position.z, ahead.x, ahead.z));
            _properties.SetFloat(OpenId, open);
            _paper.SetPropertyBlock(_properties);
        }

        private void OnDestroy() => _player?.Dispose();
    }
}
