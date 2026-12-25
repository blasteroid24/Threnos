using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Gives a face its expression through the shapes of the mesh, without bones. Moves on combat ticks.</summary>
    internal sealed class FaceShapes : MonoBehaviour
    {
        private const float FullWeight = 100f;

        /// <summary>Quick enough for a blow, and still never a jump.</summary>
        private const float MostPerTick = 0.34f;

        private const int BlinkTicks = 9;
        private const int TicksBetweenBlinks = 190;

        /// <summary>Every second pause is shorter by this, so the blinks do not look like a clock.</summary>
        private const int ShorterPause = 70;

        [SerializeField] private SkinnedMeshRenderer _renderer;
        [SerializeField] private string _shut = "Shut";
        [SerializeField] private string _brow = "Brow";
        [SerializeField] private string _effort = "Effort";
        [SerializeField] private string _mouth = "Mouth";
        [SerializeField, Tooltip("While reeling from a hit.")] private FaceLook _hurt;
        [SerializeField, Tooltip("While lying on the floor.")] private FaceLook _lying;

        private int _shutIndex;
        private int _browIndex;
        private int _effortIndex;
        private int _mouthIndex;
        private FaceLook _shown;
        private float _blink;
        private bool _isShortPause;

        public FaceLook Hurt => _hurt;
        public FaceLook Lying => _lying;

        /// <summary>What the face shows now, without the blink.</summary>
        public FaceLook Shown => _shown;

        public void Forget()
        {
            _shown = default;
            _blink = 0f;
            Write(0f);
        }

        /// <param name="ticks">Less than 1 in slow motion.</param>
        public void Tick(in FaceLook wanted, float ticks)
        {
            var most = MostPerTick * ticks;
            _shown.Shut = Mathf.MoveTowards(_shown.Shut, wanted.Shut, most);
            _shown.Brow = Mathf.MoveTowards(_shown.Brow, wanted.Brow, most);
            _shown.Effort = Mathf.MoveTowards(_shown.Effort, wanted.Effort, most);
            _shown.Mouth = Mathf.MoveTowards(_shown.Mouth, wanted.Mouth, most);
            Write(Blink(ticks));
        }

        private float Blink(float ticks)
        {
            _blink += ticks;
            var pause = _isShortPause ? TicksBetweenBlinks - ShorterPause : TicksBetweenBlinks;
            if (_blink < pause) return 0f;

            var passed = (_blink - pause) / BlinkTicks;
            if (passed < 1f) return Mathf.Sin(passed * Mathf.PI);

            _blink = 0f;
            _isShortPause = !_isShortPause;
            return 0f;
        }

        private void Write(float blink)
        {
            _renderer.SetBlendShapeWeight(_shutIndex, FullWeight * Mathf.Max(blink, _shown.Shut));
            _renderer.SetBlendShapeWeight(_browIndex, FullWeight * _shown.Brow);
            _renderer.SetBlendShapeWeight(_effortIndex, FullWeight * _shown.Effort);
            _renderer.SetBlendShapeWeight(_mouthIndex, FullWeight * _shown.Mouth);
        }

        private void Awake()
        {
            _shutIndex = IndexOf(_shut);
            _browIndex = IndexOf(_brow);
            _effortIndex = IndexOf(_effort);
            _mouthIndex = IndexOf(_mouth);
        }

        private int IndexOf(string shape)
        {
            var index = _renderer.sharedMesh.GetBlendShapeIndex(shape);
            if (index < 0) throw new MissingReferenceException($"The mesh of '{name}' has no face shape '{shape}'.");
            return index;
        }
    }
}
