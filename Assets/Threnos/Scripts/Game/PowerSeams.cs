using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The glowing seams in the guards. The light climbs from wrist to elbow and from ankle to knee as
    /// power fills, so the body shows the meter.</summary>
    internal sealed class PowerSeams : MonoBehaviour
    {
        private static readonly int PowerId = Shader.PropertyToID("_Power");

        [SerializeField] private Renderer _renderer;
        [SerializeField] private Material _seams;
        [SerializeField, Range(0f, 1f), Tooltip("How much of it is lit without any power.")] private float _least;

        private Material _own;

        private void Awake()
        {
            // A copy, so playing never changes the material asset.
            _own = new Material(_seams);
            var materials = _renderer.sharedMaterials;
            for (var i = 0; i < materials.Length; i++)
                if (materials[i] == _seams) materials[i] = _own;
            _renderer.sharedMaterials = materials;
        }

        private void OnDestroy()
        {
            if (_own != null) Destroy(_own);
        }

        /// <param name="power">0 is empty, 1 is full.</param>
        public void Show(float power) => _own.SetFloat(PowerId, Mathf.Lerp(_least, 1f, power));
    }
}
