using System;
using Threnos.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// The screens around the fight: loading, menu, pause, result and their pages. <see cref="ScreenFlow"/>
    /// decides what leads where; this passes presses to it and carries out what follows.
    /// It runs before the fight, so a pause already counts in the frame it was asked for.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    internal sealed class GameScreens : MonoBehaviour
    {
        private const float ToMenuSeconds = 2.4f;
        private const float ToFightSeconds = 1.3f;

        /// <summary>The effects are on screen for a few frames, because a driver may prepare them one frame late.</summary>
        private const int RehearsalFrames = 3;

        [SerializeField] private UIDocument _document;
        [SerializeField] private InputActionAsset _actions;
        [SerializeField] private TrainingRoom _room;
        [SerializeField] private TrainingHud _hud;
        [SerializeField] private ScreenCamera _camera;
        [SerializeField] private SideCamera _sideCamera;
        [SerializeField] private HitEffects _effects;
        [SerializeField] private ScreenMusic _music;
        [SerializeField] private ButtonSounds _buttonSounds;
        [SerializeField] private ArenaStage _stage;
        [SerializeField] private MenuEmbers _embers;

        private ScreensView _view;
        private ScreenControls _controls;
        private SavedSettings _settings;
        private VisualElement[] _usedButtons;
        private Action _inTheDark;
        private bool _walksIn;
        private int _loadedFrames;
        private bool _choiceWaits;

        /// <summary>While true the menu waits, because the opening of the app is not over yet.</summary>
        internal bool WaitsForIntro { private get; set; }

        /// <summary>Whether everything is loaded, so the menu could be shown.</summary>
        internal bool IsLoaded { get; private set; }

        /// <summary>How much of the game is loaded, from 0 to 1.</summary>
        internal float LoadedShare { get; private set; }

        internal ScreenFlow Flow { get; private set; }

        /// <summary>Whether the change to the current screen is still going on behind it.</summary>
        internal bool IsChanging => _inTheDark != null || _walksIn || _stage.IsChanging;

        private void Awake()
        {
            _settings = new SavedSettings();
            _controls = new ScreenControls(_actions);
            Flow = new ScreenFlow(_settings.KnowsControls);
        }

        private void OnEnable() => _controls.Enable();

        private void Start()
        {
            _view = new ScreensView(_document.rootVisualElement, _hud.Root, _room.Fighters, _stage.Arenas);
            // An older version of the game may have fewer fighters than the one that saved the choice.
            _choiceWaits = _settings.Fighter < _room.Fighters.Count && _settings.Fighter != _room.Chosen;
            _view.LoadingLineIsShown = !WaitsForIntro;
            ShowFighter();
            _stage.Open(_settings.Arena < _stage.Arenas.Count ? _settings.Arena : 0);
            ShowArena(_stage.Chosen);
            ShowLoaded(LoadingLine.FightShare);
            ApplySettings();
            _camera.CutToOpening();
        }

        private void OnDisable()
        {
            _controls.Disable();

            // Both belong to the whole app and would outlive this scene.
            AudioListener.pause = false;
            AudioListener.volume = 1f;
        }

        private void OnApplicationPause(bool isAway)
        {
            if (isAway) LeaveApp();
        }

        private void OnApplicationFocus(bool isInFront)
        {
            if (!isInFront) LeaveApp();
        }

        /// <summary>The player went to another app, or a call came in. Coming back never starts the fight again by itself.</summary>
        internal void LeaveApp()
        {
            if (Flow.Pause()) ShowScreen();
        }

        private void Update()
        {
            var seconds = Time.unscaledDeltaTime;
            if (Flow.Current == GameScreen.Loading) Rehearse();
            else HandlePresses();

            if (IsFighting && _room.Match.Phase == MatchPhase.MatchOver && Flow.EndMatch())
            {
                _view.ShowResult(_hud.ResultText);
                ShowScreen();
            }

            MoveOn(seconds);
            // A page to read covers the fight. Pause leaves its bars in view.
            _view.HudIsShown = Flow.Current == GameScreen.Loading || (!_room.StandsBy &&
                Flow.Current is not (GameScreen.Controls or GameScreen.Settings or GameScreen.Credits));
            _view.Advance(seconds, _controls.HasTouch);
            HoldTheFight();
            _music.IsWanted = _room.StandsBy && !_walksIn && Flow.Current != GameScreen.Loading;
            _music.Advance(seconds);
            _embers.AreWanted = _room.StandsBy && !_walksIn;
        }

        private bool IsFighting => Flow.Current == GameScreen.Fight && !IsChanging;

        private void HandlePresses()
        {
            if (_view.Buttons != _usedButtons)
            {
                _usedButtons = _view.Buttons;
                _controls.Use(_usedButtons);
            }

            _controls.Read(_view.Panel);
            if (_controls.GoesBack)
            {
                GoBack();
                return;
            }

            var pressed = _controls.Confirms ? _view.MainButton : _controls.Pressed;
            if (pressed != null) Press(pressed.name);
        }

        private void Press(string button)
        {
            switch (button)
            {
                case "match":
                    if (!Flow.PlayMatch()) return;
                    if (Flow.Current == GameScreen.Fight) WalkIn();
                    break;
                case "practice":
                    if (!Flow.Practice()) return;
                    if (Flow.Current == GameScreen.Fight) WalkIn();
                    break;
                case "controls-done":
                    if (!Flow.StartFirstFight())
                    {
                        GoBack();
                        return;
                    }

                    _settings.KnowsControls = true;
                    WalkIn();
                    break;
                case "pause-button":
                    if (!Flow.Pause()) return;
                    break;
                case "resume":
                    if (!Flow.Resume()) return;
                    break;
                case "restart":
                    if (!Flow.Restart()) return;
                    StartInTheDark();
                    break;
                case "rematch":
                    if (!Flow.Rematch()) return;
                    StartInTheDark();
                    break;
                case "show-controls":
                    if (!Flow.ShowControls()) return;
                    break;
                case "quit":
                case "to-menu":
                    if (!Flow.QuitToMenu()) return;
                    LeaveInTheDark();
                    break;
                case "open-settings":
                case "pause-settings":
                    if (!Flow.OpenSettings()) return;
                    break;
                case "open-credits":
                    if (!Flow.OpenCredits()) return;
                    break;
                case "settings-back":
                case "credits-back":
                case "controls-back":
                    GoBack();
                    return;
                default:
                    if (!ChoosePicture(button)) ChangeSetting(button);
                    // Afterwards, so the player hears the volume that was just chosen.
                    _buttonSounds.Move();
                    return;
            }

            Answer(button);
            ShowScreen();
        }

        private void Answer(string button)
        {
            if (button is "quit" or "to-menu") _buttonSounds.Back();
            else if (Flow.Current == GameScreen.Fight && button != "resume") _buttonSounds.StartFight();
            else _buttonSounds.Confirm();
        }

        /// <returns>Whether the button was a picture of a fighter or an arena.</returns>
        private bool ChoosePicture(string button)
        {
            var fighter = _view.Fighters.IndexOf(button);
            var arena = _view.Arenas.IndexOf(button);
            if (fighter >= 0 && fighter != _room.Chosen) Choose(fighter);
            if (arena >= 0 && arena != _stage.Chosen) ChooseArena(arena);
            return fighter >= 0 || arena >= 0;
        }

        private void Choose(int index)
        {
            _room.Choose(index);
            _settings.Fighter = index;
            ShowFighter();
        }

        /// <summary>The menu shows the place itself, so it changes at once, in the dark.</summary>
        private void ChooseArena(int index)
        {
            _settings.Arena = index;
            ShowArena(index);
            _view.TravelLine.Show(0f);
            ChangeInTheDark(travels: true, () => _stage.Open(index));
        }

        private void ShowArena(int index)
        {
            var arena = _stage.Arenas[index];
            _view.ShowArena(arena.Name, arena.Style);
            _view.Arenas.Choose(index);
        }

        private void ShowFighter()
        {
            var chosen = _room.Fighters[_room.Chosen];
            _view.ShowFighter(_room.Fight.Fighter.Data, chosen.File.name, chosen.Style);
            _view.Fighters.Choose(_room.Chosen);
        }

        private void GoBack()
        {
            var from = Flow.Current;
            if (!Flow.Back())
            {
                AppExit.GoHome();
                return;
            }

            _buttonSounds.Back();
            if (from == GameScreen.Result) LeaveInTheDark();
            ShowScreen();
        }

        private void ShowScreen() => _view.Show(Flow.Current, Flow.IsLearning);

        /// <summary>From the menu into the fight: the camera moves to its place, then the first round begins.</summary>
        private void WalkIn()
        {
            _walksIn = true;
            _room.LetOpponentIn();
            _camera.MoveToFight(_sideCamera, _room.Fight, ToFightSeconds);
        }

        private void StartInTheDark() => ChangeInTheDark(travels: false, () =>
        {
            _camera.Release();
            _room.LetOpponentIn();
            _room.Begin(Flow.IsPractice);
        });

        private void LeaveInTheDark() => ChangeInTheDark(travels: false, () =>
        {
            _room.StandBy();
            _camera.CutToMenu();
        });

        /// <param name="travels">Whether the dark stays until another arena is there, and says which.</param>
        private void ChangeInTheDark(bool travels, Action change)
        {
            _view.Travels = travels;
            _inTheDark = change;
        }

        /// <summary>Carries out the change that belongs to the current screen.</summary>
        private void MoveOn(float seconds)
        {
            // While the game loads, its own screen lies over everything.
            var travels = _stage.IsChanging && Flow.Current != GameScreen.Loading;
            if (travels) _view.TravelLine.Show(_stage.LoadedShare);
            _view.Covers = _inTheDark != null || travels;
            if (_inTheDark != null)
            {
                if (_view.IsDark && !travels)
                {
                    _walksIn = false;
                    _inTheDark();
                    _inTheDark = null;
                    _view.Covers = _stage.IsChanging;
                }

                if (_walksIn) return;
            }

            // Pausing on the way in stops the camera too.
            if (_walksIn && Flow.Current != GameScreen.Fight) return;

            _camera.Advance(seconds);
            if (!_walksIn || _camera.IsMoving) return;

            _walksIn = false;
            _camera.Release();
            _room.Begin(Flow.IsPractice);
        }

        private void HoldTheFight()
        {
            _room.IsHeld = !_room.StandsBy && !IsFighting && Flow.Current != GameScreen.Result;
            AudioListener.pause = _room.IsHeld;
        }

        /// <summary>Behind the loading screen, draws everything once that a fight draws for the first time.</summary>
        private void Rehearse()
        {
            if (_stage.IsChanging)
            {
                ShowLoaded(Mathf.Lerp(LoadingLine.FightShare, LoadingLine.ArenaShare, _stage.LoadedShare));
                return;
            }

            _loadedFrames++;
            if (_loadedFrames == 2)
            {
                _room.Rehearse();
            }
            else if (_loadedFrames == 2 + RehearsalFrames)
            {
                _room.StandBy();
                if (_choiceWaits) Choose(_settings.Fighter);
                _camera.CutToOpening();
                ShowLoaded(1f);
            }
            else if (_loadedFrames > 2 + RehearsalFrames)
            {
                IsLoaded = true;
                if (WaitsForIntro) return;

                Flow.FinishLoading();
                _camera.MoveToMenu(ToMenuSeconds);
                ShowScreen();
            }
        }

        private void ShowLoaded(float share)
        {
            LoadedShare = share;
            _view.Line.Show(share);
        }

        private void ChangeSetting(string button)
        {
            switch (button)
            {
                case "sound-less": _settings.Sound--; break;
                case "sound-more": _settings.Sound++; break;
                case "shake-less": _settings.Shake--; break;
                case "shake-more": _settings.Shake++; break;
                case "flashes-less": _settings.Flashes--; break;
                case "flashes-more": _settings.Flashes++; break;
                case "vibration-less": _settings.Vibration--; break;
                case "vibration-more": _settings.Vibration++; break;
                default: throw new InvalidOperationException($"Nothing belongs to the button \"{button}\".");
            }

            ApplySettings();
        }

        private void ApplySettings()
        {
            AudioListener.volume = SavedSettings.ShareOf(_settings.Sound);
            _sideCamera.ShakeShare = SavedSettings.ShareOf(_settings.Shake);
            _effects.FlashShare = SavedSettings.ShareOf(_settings.Flashes);
            foreach (var fighter in _room.Fighters) fighter.View.FlashShare = _effects.FlashShare;
            _room.Vibration.Share = SavedSettings.ShareOf(_settings.Vibration);
            _view.Sound.Show(_settings.Sound);
            _view.Shake.Show(_settings.Shake);
            _view.Flashes.Show(_settings.Flashes);
            _view.Vibration.Show(_settings.Vibration);
        }
    }
}
