using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The first thing the app shows. It loads the fight, whose own screens start out looking the same.</summary>
    internal sealed class LoadingScreen : MonoBehaviour
    {
        private const string PictureClass = "name-picture";

        [SerializeField] private UIDocument _document;
        [SerializeField] private string _fightScene = "Fight";

        private LoadingLine _line;
        private AsyncOperation _loading;

        private void Start()
        {
            // The fight draws the name itself, so it can move on to the title. Here it stands in its place.
            _document.rootVisualElement.Q("loading-name").AddToClassList(PictureClass);
            _line = new LoadingLine(_document.rootVisualElement);
            _loading = SceneManager.LoadSceneAsync(_fightScene);
        }

        private void Update() => _line.Show(LoadingLine.ShareOf(_loading) * LoadingLine.FightShare);
    }
}
