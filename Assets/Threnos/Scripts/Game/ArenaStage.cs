using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Threnos.Game
{
    /// <summary>
    /// Puts an arena around the fight. Each has a scene of its own that is loaded beside this one, and the old one leaves
    /// the memory before the next one comes in: a phone never holds two.
    /// </summary>
    internal sealed class ArenaStage : MonoBehaviour
    {
        /// <summary>An arena is drawn for the first time before anybody sees it, because a driver may prepare it late.</summary>
        private const int UnseenFrames = 2;

        [SerializeField, Tooltip("Where the player can choose to fight. The first one is the default.")]
        private PlayableArena[] _arenas;
        [SerializeField] private RoomLight _roomLight;
        [SerializeField] private ArenaSound _sound;
        [SerializeField] private FightSounds _fightSounds;
        [SerializeField] private Light _mainLight;
        [SerializeField] private Light _edgeLight;
        [SerializeField] private Light _sideLight;
        [SerializeField, Tooltip("Take the color of the arena's own light.")] private MenuEmbers _embers;
        [SerializeField, Tooltip("The soft shadows at their feet get the color of the arena.")] private FighterStage _fighters;

        private ArenaLook _look;
        private AsyncOperation _loading;

        public IReadOnlyList<PlayableArena> Arenas => _arenas;

        /// <summary>The place in <see cref="Arenas"/> of the arena that is here, or on its way.</summary>
        public int Chosen { get; private set; }

        /// <summary>While true there may be nothing around the fighters, so something has to cover the picture.</summary>
        public bool IsChanging { get; private set; }

        /// <summary>How much of the arena on its way is loaded.</summary>
        public float LoadedShare => _loading == null ? 0f : LoadingLine.ShareOf(_loading);

        /// <summary>Takes the arena away that is here, if there is one, and brings in another.</summary>
        public void Open(int index)
        {
            if (IsChanging) throw new InvalidOperationException("Another arena is still on its way.");

            Chosen = index;
            IsChanging = true;
            StartCoroutine(Change(_arenas[index].Scene));
        }

        private void OnEnable() => _fighters.Changed += ShadeFighters;

        private void OnDisable() => _fighters.Changed -= ShadeFighters;

        /// <summary>Fighters and arenas come and go on their own, so this follows after either.</summary>
        private void ShadeFighters()
        {
            if (_look == null) return;

            Shade(_fighters.Own);
            Shade(_fighters.Other);
        }

        private void Shade(FighterView fighter)
        {
            var shadow = fighter == null ? null : fighter.SoftShadow;
            if (shadow != null) shadow.sharedMaterial = _look.SoftShadow;
        }

        private IEnumerator Change(string sceneName)
        {
            _loading = null;
            if (_look != null) yield return TakeAway();

            _loading = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive) ??
                throw new InvalidOperationException($"The build has no scene \"{sceneName}\".");
            yield return _loading;
            Settle(SceneManager.GetSceneByName(sceneName));
            for (var i = 0; i < UnseenFrames; i++) yield return null;
            IsChanging = false;
        }

        private IEnumerator TakeAway()
        {
            _sound.FadeOut();
            while (_sound.IsHeard) yield return null;

            var scene = _look.gameObject.scene;
            _sound.Forget();
            _roomLight.Surround(Array.Empty<Renderer>(), _look.Background, Array.Empty<Renderer>(), _mainLight);
            _look = null;
            SceneManager.SetActiveScene(gameObject.scene);
            yield return SceneManager.UnloadSceneAsync(scene);

            // The scene is gone, but Unity keeps its pictures until it is told to look for what nobody uses.
            yield return Resources.UnloadUnusedAssets();
        }

        private void Settle(Scene scene)
        {
            _look = LookOf(scene);

            // The active scene decides the light from all around and what the fighters reflect.
            SceneManager.SetActiveScene(scene);
            RenderSettings.sun = _mainLight;
            _look.MainLight.ApplyTo(_mainLight);
            _look.EdgeLight.ApplyTo(_edgeLight);
            _look.SideLight.ApplyTo(_sideLight);
            _embers.Color = _look.SideLight.Color;
            ShadeFighters();
            _roomLight.Surround(_look.Surfaces, _look.Background, RenderersOf(scene), _mainLight);
            _sound.Begin(_look.Ambience, _look.AmbienceVolume);
            _fightSounds.StandOn(_look.Steps, _look.Falls);
        }

        private static Renderer[] RenderersOf(Scene scene)
        {
            var found = new List<Renderer>();
            foreach (var root in scene.GetRootGameObjects()) found.AddRange(root.GetComponentsInChildren<Renderer>(true));
            return found.ToArray();
        }

        private static ArenaLook LookOf(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent<ArenaLook>(out var look)) return look;

            throw new InvalidOperationException($"No object at the top of the scene \"{scene.name}\" has an ArenaLook.");
        }
    }
}
