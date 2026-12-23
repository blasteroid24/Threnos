using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Turns the light with the camera, so sidestepping around the dummy never leaves the fighters lit from behind.
    /// Place the light for a camera that looks along +Z, which is where every fight starts.
    /// </summary>
    internal sealed class CameraLight : MonoBehaviour
    {
        [SerializeField] private Camera _camera;

        private Quaternion _placed;

        private void Awake() => _placed = transform.rotation;

        // The camera moves in Update.
        private void LateUpdate() =>
            transform.rotation = Quaternion.Euler(0f, _camera.transform.eulerAngles.y, 0f) * _placed;
    }
}
