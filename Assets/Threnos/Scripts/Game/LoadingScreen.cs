using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The first thing the app shows. It loads the arena, whose own screens start out looking the same.</summary>
    internal sealed class LoadingScreen : MonoBehaviour
    {
        /// <summary>Unity counts to here, and does the rest in the frame that opens the scene.</summary>
        private const float LoadedProgress = 0.9f;
        private const string PictureClass = "name-picture";

        [SerializeField] private UIDocument _document;
        [SerializeField] private string _arenaScene = "BellFoundry";

        private LoadingLine _line;
        private AsyncOperation _loading;

        private void Start()
        {
            // The arena draws the name itself, so it can move on to the title. Here it stands in its place.
            _document.rootVisualElement.Q("loading-name").AddToClassList(PictureClass);
            _line = new LoadingLine(_document.rootVisualElement);
            _loading = SceneManager.LoadSceneAsync(_arenaScene);
        }

        private void Update() =>
            _line.Show(Mathf.Clamp01(_loading.progress / LoadedProgress) * LoadingLine.ArenaShare);
    }
}
