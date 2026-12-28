using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Threnos.Game
{
    /// <summary>
    /// Brings in the bodies that are needed and takes the others out of the memory: one behind the menu, two in a fight. Each
    /// comes from a scene of its own that is loaded beside this one. There are never more than two of those.
    /// </summary>
    internal sealed class FighterStage : MonoBehaviour
    {
        private const int MostLoaded = 2;

        /// <summary>A driver may prepare what it draws for the first time one frame late.</summary>
        private const int RehearsalFrames = 3;

        [SerializeField, Tooltip("Far from the arena, and off. It draws a new body and its effects once before the fight does, or they would come with a pause. The camera of the fight draws after it, over all of it.")]
        private Camera _rehearsal;
        [SerializeField, Tooltip("In front of that camera.")] private Transform _rehearsalPlace;

        private readonly List<string> _loaded = new List<string>();
        private string _ownScene;
        private string _otherScene;
        private string _wantedOwn;
        private string _wantedOther;
        private float _flashShare = 1f;

        /// <summary>Somebody arrived or left.</summary>
        public event Action Changed;

        /// <summary>The player's side. While another one is on the way, the last one stays.</summary>
        public FighterView Own { get; private set; }

        /// <summary>The other side. Null while nobody is wanted there, and until they have arrived.</summary>
        public FighterView Other { get; private set; }

        /// <summary>Whether <see cref="Own"/> is the one that was called last.</summary>
        public bool HasOwn => Own != null && _ownScene == _wantedOwn;

        /// <summary>Whether everybody who was called is there.</summary>
        public bool HasEverybody => HasOwn && _otherScene == _wantedOther;

        /// <summary>True until everybody is there and all the others are out of the memory.</summary>
        public bool IsBusy { get; private set; }

        /// <summary>The player's own choice, for everybody who is here or comes later.</summary>
        public float FlashShare
        {
            set
            {
                _flashShare = value;
                if (Own != null) Own.FlashShare = value;
                if (Other != null) Other.FlashShare = value;
            }
        }

        /// <summary>Says who is needed from now on. Whoever is here already stays.</summary>
        /// <param name="own">The scene of the player's side.</param>
        /// <param name="other">That of the other side, which can be the same one. Null for nobody.</param>
        public void Call(string own, string other)
        {
            _wantedOwn = own ?? throw new ArgumentNullException(nameof(own));
            _wantedOther = other;
            if (_otherScene != null && _otherScene != _wantedOther) SendOtherAway();
            if (IsBusy) return;

            IsBusy = true;
            StartCoroutine(Settle());
        }

        private IEnumerator Settle()
        {
            // Two calls in one frame are one wish.
            yield return null;
            while (true)
            {
                // The one on show stays until the next one is there. Only when there is no room they have to go first.
                var mustMakeRoom = _loaded.Count == MostLoaded && !_loaded.Contains(_wantedOwn);
                var spare = HasOwn || mustMakeRoom ? Spare() : null;
                if (spare != null)
                {
                    yield return Unload(spare);
                    continue;
                }

                var next = !HasOwn ? _wantedOwn : _otherScene != _wantedOther ? _wantedOther : null;
                if (next == null) break;

                if (_loaded.Contains(next)) yield return LetIn(next);
                else yield return Load(next);
            }

            IsBusy = false;
        }

        /// <returns>A scene that nobody needs, or null. That of the body on show comes last.</returns>
        private string Spare()
        {
            string spare = null;
            foreach (var scene in _loaded)
            {
                if (scene == _wantedOwn || scene == _wantedOther) continue;

                spare = scene;
                if (scene != _ownScene) break;
            }

            return spare;
        }

        private IEnumerator Load(string sceneName)
        {
            yield return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive) ??
                throw new InvalidOperationException($"The build has no scene \"{sceneName}\".");
            _loaded.Add(sceneName);
        }

        private IEnumerator Unload(string sceneName)
        {
            if (_ownScene == sceneName)
            {
                Destroy(Own.gameObject);
                (Own, _ownScene) = (null, null);
                Changed?.Invoke();
            }

            _loaded.Remove(sceneName);
            yield return SceneManager.UnloadSceneAsync(sceneName);

            // The scene is gone, but Unity keeps what was in it until it is told to look for what nobody uses.
            yield return Resources.UnloadUnusedAssets();
        }

        private IEnumerator LetIn(string sceneName)
        {
            // Into this scene. A new object goes to the active one, and that is the arena, which can be taken away.
            var prefab = BodyIn(SceneManager.GetSceneByName(sceneName));
            var body = Instantiate(prefab, new InstantiateParameters { scene = gameObject.scene });
            body.name = prefab.name;
            body.FlashShare = _flashShare;
            yield return Rehearse(body);

            // Something else may have been asked for in the meantime.
            if (!HasOwn && sceneName == _wantedOwn)
            {
                if (Own != null) Destroy(Own.gameObject);
                (Own, _ownScene) = (body, sceneName);
            }
            else if (HasOwn && _otherScene == null && sceneName == _wantedOther)
            {
                (Other, _otherScene) = (body, sceneName);
            }
            else
            {
                Destroy(body.gameObject);
                yield break;
            }

            Changed?.Invoke();
        }

        private IEnumerator Rehearse(FighterView body)
        {
            body.transform.SetPositionAndRotation(_rehearsalPlace.position, _rehearsalPlace.rotation);
            _rehearsal.gameObject.SetActive(true);
            body.Rehearse();
            for (var i = 0; i < RehearsalFrames; i++) yield return null;

            _rehearsal.gameObject.SetActive(false);
        }

        private void SendOtherAway()
        {
            Destroy(Other.gameObject);
            (Other, _otherScene) = (null, null);
            Changed?.Invoke();
        }

        private static FighterView BodyIn(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent<StoredFighter>(out var stored)) return stored.Body;

            throw new InvalidOperationException($"No object at the top of the scene \"{scene.name}\" has a StoredFighter.");
        }
    }
}
