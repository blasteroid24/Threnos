using System;
using System.Collections.Generic;
using Threnos.Combat;
using Threnos.Online;
using Threnos.Services;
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
        [SerializeField] private FighterStage _fighters;
        [SerializeField] private MenuEmbers _embers;
        [SerializeField, Tooltip("What there is to reach.")] private TextAsset _achievementFile;

        private ScreensView _view;
        private ScreenControls _controls;
        private SavedSettings _settings;
        private VisualElement[] _usedButtons;
        private Action _inTheDark;
        private Action _onceTheyAreHere;
        private Action _behindTheFrames;
        private bool _meets;
        private int _opponent;
        private bool _walksIn;
        private int _loadedFrames;
        private string _roomNote = string.Empty;
        private MatchReport _report;
        private bool _reportIsDue;
        private bool _staysAwake;
        private readonly FrameCost _cost = new FrameCost();

        /// <summary>While true the menu waits, because the opening of the app is not over yet.</summary>
        internal bool WaitsForIntro { private get; set; }

        /// <summary>Whether everything is loaded, so the menu could be shown.</summary>
        internal bool IsLoaded { get; private set; }

        /// <summary>How much of the game is loaded, from 0 to 1.</summary>
        internal float LoadedShare { get; private set; }

        internal ScreenFlow Flow { get; private set; }

        internal FriendPlay Friend { get; private set; }

        internal AccountPlay Account { get; private set; }

        /// <summary>Tests put their own in.</summary>
        internal AchievementPlay Achievements { private get; set; }

        /// <summary>Whom the player meets next, as a place in the list of fighters. A test may want somebody certain.</summary>
        internal Func<int> NextOpponent { private get; set; }

        /// <summary>Whether the change to the current screen is still going on behind it.</summary>
        internal bool IsChanging =>
            _inTheDark != null || _behindTheFrames != null || _onceTheyAreHere != null || _walksIn || _room.IsWaiting || _stage.IsChanging || Friend.IsGettingReady;

        private void Awake()
        {
            _settings = new SavedSettings();
            _controls = new ScreenControls(_actions);
            Flow = new ScreenFlow(_settings.KnowsControls);
            var guest = new UnityGuest(note: DevTools.AreOn && !Application.isEditor ? MatchReport.Write : (Action<string>)null);
            Friend = new FriendPlay(_room.Fighters, _stage.Arenas.Count, new OnlineRooms(guest), _hud.Texts);
            Account = new AccountPlay(new PlayerAccount(guest), _settings, PhoneMark.OfThisPhone(), _hud.Texts);
            Achievements = new AchievementPlay(new PlayGames(), Achievement.ListFrom(_achievementFile.text), Account.Progress, _hud.Texts);
            if (DevTools.AreOn) _report = new MatchReport();
            _room.Cost = _cost;
            NextOpponent = new OpponentDraw(_room.Fighters.Count, Environment.TickCount).Next;
        }

        private void OnEnable() => _controls.Enable();

        private void Start()
        {
            _view = new ScreensView(_document.rootVisualElement, _hud.Root, _room.Fighters, _stage.Arenas, Flow, _hud.Texts);
            _view.LoadingLineIsShown = !WaitsForIntro;
            // The first one for a new player, and for a choice that only a newer version of the game knows.
            _room.Choose(Math.Max(0, SavedFighter));
            ShowFighter();
            _stage.Open(Math.Max(0, SavedArena));
            ShowArena(_stage.Chosen);
            ShowLoaded(LoadingLine.FightShare);
            ApplySettings();
            _camera.CutToOpening();
        }

        private void OnDisable()
        {
            _controls.Disable();
            Friend.Leave();
            KeepAwake(false);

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
            FrameRate.Keep();
            _cost.Read();
            if (IsFighting) RenderSharpness.Look(seconds, _cost.DrawingSeconds);
            Friend.BeginFrame();
            if (Flow.Current == GameScreen.Loading) Rehearse();
            else HandlePresses();

            if (IsMatchOver && Flow.EndMatch())
            {
                CountMatch();
                ShowResult();
                ShowScreen();
            }

            FollowTheRoom();
            FollowTheAccount();
            MoveOn(seconds);
            BeginWhenDark();
            _meets &= _inTheDark != null || _behindTheFrames != null || _onceTheyAreHere != null || _stage.IsChanging || Friend.IsGettingReady;

            // A pause on the way in opens the frames, because its page lies behind them.
            _view.Versus.IsShown = _meets && Flow.Current == GameScreen.Fight;
            if (!_room.IsOnline) Friend.Advance(seconds);
            // A page to read covers the fight. Pause leaves its bars in view.
            _view.HudIsShown = Flow.Current == GameScreen.Loading || (!_room.StandsBy && !_room.IsEntering &&
                Flow.Current is not (GameScreen.Controls or GameScreen.Settings or GameScreen.Credits));
            _view.SkipIsShown = _room.IsEntering && !_room.IsOnline;
            _view.Advance(seconds, _controls.HasTouch);
            HoldTheFight();
            _music.IsWanted = _room.StandsBy && !_walksIn && Flow.Current != GameScreen.Loading;
            _music.Advance(seconds);
            _embers.AreWanted = _room.StandsBy && !_walksIn;
        }

        private void LateUpdate() => Friend.EndFrame();

        private bool IsFighting => Flow.Current == GameScreen.Fight && !IsChanging;

        /// <summary>Online the end can still be a wrong guess. It counts when nothing can change it any more.</summary>
        private bool IsMatchOver => _room.IsOnline
            ? !IsChanging && Friend.Room != null && Friend.Room.IsMatchDone
            : IsFighting && _room.Match.Phase == MatchPhase.MatchOver;

        private void ShowResult()
        {
            var isBroken = _room.IsOnline && Friend.Room.Side.Agreement.IsBroken;
            _view.Result.Show(isBroken ? _hud.Texts["result.none"] : _hud.ResultText, isBroken ? null : _room.Match, _room.Chosen);
            _reportIsDue = _room.IsOnline && _report != null;
        }

        /// <summary>Nobody has won when it was a draw, or when the two devices saw different fights.</summary>
        private void CountMatch()
        {
            var room = _room.IsOnline ? Friend.Room : null;
            if (room != null && room.Side.Agreement.IsBroken) return;

            var outcome = room != null ? room.Side.Match.Outcome : _room.Match.Outcome;
            if (outcome is not (MatchOutcome.FighterWins or MatchOutcome.OpponentWins)) return;

            var fighter = _room.Fighters[room?.MatchFighter ?? _room.Chosen].File.name;
            Account.Progress.CountMatch(fighter, againstFriend: room != null, isWon: outcome == MatchOutcome.FighterWins);
            Achievements.Report();
        }

        /// <summary>Only for us. After a disagreement it waits until the other device has said what it saw.</summary>
        private void ReportWhenKnown(Room room)
        {
            if (!_reportIsDue) return;

            var agreement = room.Side.Agreement;
            var isComing = agreement.IsBroken && agreement.Differences == null;
            if (isComing && room.Stage == RoomStage.Playing && room.End == RoomEnd.None) return;

            _reportIsDue = false;
            var words = _report.InWords(room);
            MatchReport.Keep(words);
            _view.Result.ShowReport(words);
        }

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

            if (IsFighting && _room.IsEntering && _controls.Confirms)
            {
                Press("skip");
                return;
            }

            var strip = _view.Strip;
            if (strip != null && _controls.Steps != 0) strip.Step(_controls.Steps);
            var pressed = _controls.Confirms ? _view.MainButton : _controls.Pressed;

            // Whoever presses MATCH while the film still rolls means the one it rolls to.
            var pushed = strip?.TakePushed(atOnce: pressed != null);
            if (pushed != null) Press(pushed.name);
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
                case "friend-entry":
                    if (!Flow.PlayFriend()) return;
                    OpenFriendPage();
                    break;
                case "create-room":
                    Friend.Create();
                    _buttonSounds.Confirm();
                    return;
                case "share-code":
                    Share();
                    _buttonSounds.Confirm();
                    return;
                case "ready":
                    if (!Friend.Room.SayReady() && !Friend.Room.SayChoosing()) return;
                    _buttonSounds.Confirm();
                    return;
                case "rematch" when Flow.IsOnline:
                    if (Friend.Room.End != RoomEnd.None) LoseRoom();
                    else Friend.Room.SayReady();
                    _buttonSounds.Confirm();
                    return;
                case "to-menu" when Flow.IsOnline:
                    GoBack();
                    return;
                case "controls-done":
                    if (!Flow.StartFirstFight())
                    {
                        GoBack();
                        return;
                    }

                    _settings.KnowsControls = true;
                    if (Flow.Current == GameScreen.Fight) WalkIn();
                    else OpenFriendPage();
                    break;
                case "pause-button":
                    if (!Flow.Pause()) return;
                    break;
                case "skip":
                    _room.SkipEntrance();
                    _buttonSounds.Move();
                    return;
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
                case "change-fighter":
                    _view.Result.IsChoosing = !_view.Result.IsChoosing;
                    _buttonSounds.Move();
                    return;
                case "show-controls":
                    if (!Flow.ShowControls()) return;
                    break;
                case "quit":
                case "to-menu":
                    if (!Flow.QuitToMenu()) return;
                    Friend.Leave();
                    LeaveInTheDark();
                    break;
                case "open-settings":
                case "pause-settings":
                    if (!Flow.OpenSettings()) return;
                    break;
                case "open-credits":
                    if (!Flow.OpenCredits()) return;
                    break;
                case "open-account":
                    if (!Flow.OpenAccount()) return;
                    Account.ForgetMessage();
                    ShowAccount();
                    break;
                case "new-name":
                    if (Account.IsBusy) return;
                    Account.ForgetMessage();
                    Account.Progress.Rename();
                    ShowAccount();
                    _buttonSounds.Move();
                    return;
                case "copy-number":
                    if (Account.Number == null) return;
                    GUIUtility.systemCopyBuffer = Account.Number;
                    ShowAccount(_hud.Texts["account.number-copied"]);
                    _buttonSounds.Confirm();
                    return;
                case "open-achievements":
                    Achievements.Show();
                    ShowAccount();
                    _buttonSounds.Confirm();
                    return;
                case "open-deletion":
                    if (Account.IsBusy || !Flow.OpenDeletion()) return;
                    Account.ForgetMessage();
                    ShowAccount();
                    break;
                case "delete-account":
                case "use-google":
                case "sign-out":
                    var errand = button == "delete-account" ? AccountErrand.Delete
                        : button == "use-google" ? AccountErrand.UseGoogle : AccountErrand.SignOut;
                    if (!Account.Begin(errand)) return;
                    ShowAccount();
                    _buttonSounds.Confirm();
                    return;
                case "account-back":
                case "deletion-back":
                case "settings-back":
                case "credits-back":
                case "controls-back":
                case "friend-back":
                case "room-leave":
                    GoBack();
                    return;
                default:
                    var next = _view.Result.Fighters.IndexOf(button);
                    if (next >= 0)
                    {
                        if (!_view.Result.IsChoosing || !Flow.Rematch()) return;
                        StartInTheDark(next);
                        break;
                    }

                    if (!ChooseForRoom(button) && !TypeCode(button) && !ChoosePicture(button)) ChangeSetting(button);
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

        /// <returns>Whether the button was a picture on the page of the room.</returns>
        private bool ChooseForRoom(string button)
        {
            var fighter = _view.Room.Fighters.IndexOf(button);
            var arena = _view.Room.Arenas.IndexOf(button);
            if (fighter < 0 && arena < 0) return false;

            // Whoever changes something has to say again that they are ready.
            var room = Friend.Room;
            if (room.Stage != RoomStage.Choosing && !room.SayChoosing()) return true;

            if (arena >= 0 && room.IsCreator) room.ChooseArena(arena);
            if (fighter < 0) return true;

            room.ChooseFighter(fighter);
            if (fighter != _room.Chosen) Choose(fighter);
            return true;
        }

        /// <returns>Whether the button was a letter of the code. The last one already looks for the room.</returns>
        private bool TypeCode(string button)
        {
            var pad = _view.Room.Pad;
            if (Friend.IsEntering || !pad.Press(button)) return button.StartsWith(CodePad.KeyPrefix, StringComparison.Ordinal);

            if (pad.IsFull) Friend.Join(pad.Typed);
            return true;
        }

        private void OpenFriendPage()
        {
            Friend.Leave();
            _view.Room.Pad.Clear();
        }

        private void Share()
        {
            var words = _hud.Texts.With("room.invitation", "code", Friend.Code);
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidShare.Send(words, _hud.Texts["room.send-code"]);
#else
            GUIUtility.systemCopyBuffer = words;
            _roomNote = _hud.Texts["room.copied"];
#endif
        }

        /// <summary>The place of the saved fighter in the list, or -1 for nobody, or somebody this version does not have.</summary>
        private int SavedFighter => PlaceOf(_room.Fighters, fighter => fighter.File.name == _settings.Fighter);

        private int SavedArena => PlaceOf(_stage.Arenas, arena => arena.Scene == _settings.Arena);

        private static int PlaceOf<T>(IReadOnlyList<T> list, Predicate<T> isWanted)
        {
            for (var i = 0; i < list.Count; i++)
                if (isWanted(list[i])) return i;

            return -1;
        }

        private void Choose(int index)
        {
            _room.Choose(index);
            _settings.Fighter = _room.Fighters[index].File.name;
            ShowFighter();
        }

        /// <summary>The menu shows the place itself, so it changes at once, in the dark.</summary>
        private void ChooseArena(int index)
        {
            _settings.Arena = _stage.Arenas[index].Scene;
            ShowArena(index);
            _view.TravelLine.Show(0f);
            ChangeInTheDark(travels: true, () => _stage.Open(index));
        }

        private void ShowArena(int index)
        {
            _view.ShowArena(_stage.Arenas[index]);
            _view.Arenas.Choose(index);
        }

        private void ShowFighter()
        {
            _view.ShowFighter(_room.Fight.Fighter.Data, _room.Fighters[_room.Chosen]);
            _view.Fighters.Choose(_room.Chosen);
        }

        private void GoBack()
        {
            // It is only known in a moment who the player is, or whether the account is gone.
            if (Account.IsBusy) return;

            var from = Flow.Current;
            if (from == GameScreen.Result && _view.Result.IsChoosing)
            {
                _view.Result.IsChoosing = false;
                _buttonSounds.Back();
                return;
            }

            if (Flow.IsOnline && from == GameScreen.Result)
            {
                BackToRoom();
                return;
            }

            if (!Flow.Back())
            {
                AppExit.GoHome();
                return;
            }

            _buttonSounds.Back();
            if (from is GameScreen.Friend or GameScreen.Room) Friend.Leave();
            if (from == GameScreen.Result) LeaveInTheDark();
            ShowScreen();
        }

        private void ShowScreen()
        {
            _view.Show(Flow);
            if (Flow.Current == GameScreen.Menu)
            {
                if (!Account.IsGone) Friend.SignIn();
                Account.Save();
                Achievements.Report();
            }
            else if (Flow.Current == GameScreen.Friend) Friend.Prepare();
        }

        /// <summary>Goes where the room has gone, because the other one decides that too.</summary>
        private void FollowTheRoom()
        {
            var room = Friend.Room;
            if (Flow.Current == GameScreen.Friend)
            {
                _view.Room.Message = Friend.Message;
                _view.Room.IsEntering = Friend.IsEntering;
                if (room != null) EnterRoom();
            }

            KeepAwake(room != null);
            if (room == null)
            {
                _view.Connection.Hide();
                _reportIsDue = false;
                return;
            }

            ReportWhenKnown(room);
            if (Flow.Current == GameScreen.Room) _view.Room.Show(room, Friend.Code, _roomNote);
            if (_room.IsOnline && !room.IsMatchDone) _view.Connection.Show(room);
            else _view.Connection.Hide();
            if (Flow.Current == GameScreen.Result) _view.Result.ShowRematch(room.Stage == RoomStage.Ready, NoteForResult(room));

            // The result stays to be read, also when the other one has gone.
            if (room.End != RoomEnd.None && Flow.Current != GameScreen.Result) LoseRoom();
            else if (room.Stage == RoomStage.Preparing && Flow.BeginOnline()) BeginOnline(room);
        }

        /// <summary>Uses what came from the player's other phone, and says how the deletion went.</summary>
        private void FollowTheAccount()
        {
            var mayChange = _room.StandsBy && !IsChanging && Flow.Current is GameScreen.Menu or GameScreen.Settings or GameScreen.Account;
            if (Achievements.Advance()) ShowAccount(Achievements.Message);
            if (!Account.Advance(mayChange)) return;

            if (Account.IsGone && Flow.FinishDeletion()) ShowScreen();
            ShowAccount();
            if (!mayChange) return;

            Achievements.Report();
            ApplySettings();

            // Another phone may have a newer version of the game with more to choose from.
            var (fighter, arena) = (SavedFighter, SavedArena);
            if (fighter >= 0 && fighter != _room.Chosen) Choose(fighter);
            if (arena >= 0 && arena != _stage.Chosen) ChooseArena(arena);
        }

        /// <param name="note">What has just happened. It stays until something else happens.</param>
        private void ShowAccount(string note = "") => _view.Account.Show(Account, Achievements.AreOffered, note);

        private void EnterRoom()
        {
            if (!Flow.EnterRoom()) return;

            var room = Friend.Room;
            _roomNote = string.Empty;
            room.Introduce(Account.Progress.Name);
            room.ChooseFighter(_room.Chosen);
            if (room.IsCreator) room.ChooseArena(_stage.Chosen);
            _buttonSounds.Confirm();
            ShowScreen();
        }

        private string NoteForResult(Room room)
        {
            if (room.End != RoomEnd.None) return Friend.WordsFor(room.End);
            if (room.Side != null && room.Side.Agreement.IsBroken) return _hud.Texts["result.different"];
            return room.OtherStage == RoomStage.Ready ? _hud.Texts["result.friend-wants-rematch"] : string.Empty;
        }

        private void BeginOnline(Room room)
        {
            // The two frames stay until both devices are ready.
            ShowArena(room.MatchArena);
            Meet(
                room.MatchFighter, room.MatchOtherFighter, room.MatchArena,
                PlayerNames.WordsFor(room.Name), PlayerNames.WordsFor(room.OtherName));
            ChangeInTheDark(travels: false, () =>
            {
                _camera.Release();
                _room.StandBy();
                _room.CallBoth(room.MatchFighter, room.MatchOtherFighter);
                if (room.MatchArena != _stage.Chosen) _stage.Open(room.MatchArena);
            });
            _buttonSounds.StartFight();
            ShowScreen();
        }

        /// <summary>The second half of <see cref="BeginOnline"/>, once the arena and both fighters are there.</summary>
        private void BeginWhenDark()
        {
            var room = Friend.Room;
            if (room == null || room.Stage != RoomStage.Preparing || !_view.IsDark || !_view.Versus.IsRead || IsStillLeaving) return;

            _room.SetUpOnline(room, _report);
            ShowFighter();
        }

        private bool IsStillLeaving => _inTheDark != null || _stage.IsChanging || _room.IsWaiting || !_room.StandsBy;

        /// <summary>After a match, to choose something else.</summary>
        private void BackToRoom()
        {
            var room = Friend.Room;
            _buttonSounds.Back();
            if (room.End != RoomEnd.None)
            {
                LoseRoom();
                return;
            }

            // Too late: both wanted a rematch, and it is on its way.
            if (!room.SayChoosing() || !Flow.BackToRoom()) return;

            LeaveInTheDark();
            ShowScreen();
        }

        private void LoseRoom()
        {
            var fought = Flow.Current != GameScreen.Room;
            Friend.Leave(Friend.WordsFor(Friend.Room.End));
            _view.Room.Pad.Clear();
            if (!Flow.LoseRoom()) return;

            if (fought) LeaveInTheDark();
            ShowScreen();
        }

        /// <summary>Nobody touches the screen while they wait for a friend.</summary>
        private void KeepAwake(bool isWanted)
        {
            if (isWanted == _staysAwake) return;

            _staysAwake = isWanted;
            Screen.sleepTimeout = isWanted ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
        }

        /// <summary>From the menu into the fight: the frames close, the opponent arrives behind them, and when they open both walk in.
        /// Practice begins at once.</summary>
        private void WalkIn()
        {
            _walksIn = true;
            _opponent = NextOpponent();
            MeetComputer(_room.Chosen);
            _behindTheFrames = () =>
            {
                _room.CallOpponent(_opponent);
                _onceTheyAreHere = () =>
                {
                    _walksIn = false;
                    _camera.Release();
                    _room.LetOpponentIn();
                    _room.Begin(Flow.IsPractice, withEntrance: true);
                };
            };
        }

        private void MeetComputer(int own) =>
            Meet(own, _opponent, _stage.Chosen, _hud.Texts["word.you"], _hud.Texts["account.computer"]);

        /// <summary>Shows who fights whom until both are there and the names could be read.</summary>
        private void Meet(int own, int other, int arena, string ownPlayer, string otherPlayer)
        {
            _view.Versus.Fill(own, other, arena, ownPlayer, otherPlayer);
            _meets = true;
        }

        private void StartInTheDark() => StartInTheDark(_room.Chosen);

        /// <param name="fighter">Whom the player goes on with.</param>
        private void StartInTheDark(int fighter)
        {
            if (fighter != _room.Chosen) MeetComputer(fighter);
            ChangeInTheDark(travels: false, () => StartAgain(fighter));
        }

        private void StartAgain(int fighter)
        {
            // A rematch goes on at once. Somebody new comes in like the first time.
            var isNew = fighter != _room.Chosen;
            if (isNew)
            {
                _room.StandBy();
                Choose(fighter);
            }

            _camera.Release();

            // A rematch is one against the same opponent.
            _room.CallOpponent(_opponent);
            _onceTheyAreHere = () =>
            {
                _room.LetOpponentIn();
                _room.Begin(Flow.IsPractice, isNew);
            };
        }

        private void LeaveInTheDark()
        {
            _meets = false;
            ChangeInTheDark(travels: false, () =>
            {
                _room.StandBy();
                _camera.CutToMenu();
            });
        }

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
            var staysDark = _onceTheyAreHere != null && !_walksIn;
            _view.Covers = _inTheDark != null || staysDark || travels || Friend.IsGettingReady;
            if (_inTheDark != null)
            {
                if (_view.IsDark && !travels)
                {
                    _walksIn = false;
                    _behindTheFrames = null;
                    _onceTheyAreHere = null;
                    _inTheDark();
                    _inTheDark = null;
                    _view.Covers = _onceTheyAreHere != null || _stage.IsChanging || Friend.IsGettingReady;
                }

                if (_walksIn) return;
            }

            // A pause behind the frames opens them, and nobody arrives until it is over.
            if (_walksIn && Flow.Current != GameScreen.Fight) return;

            if (_behindTheFrames != null)
            {
                if (!_view.Versus.IsClosed) return;

                _behindTheFrames();
                _behindTheFrames = null;
            }

            if (_onceTheyAreHere != null && !_room.IsWaiting && (!_meets || _view.Versus.IsRead))
            {
                _onceTheyAreHere();
                _onceTheyAreHere = null;
                _view.Covers = _stage.IsChanging || Friend.IsGettingReady;
            }

            _camera.Advance(seconds);
        }

        private void HoldTheFight()
        {
            _room.HearsNothing = !IsFighting;
            _room.IsHeld = !_room.StandsBy && !_room.IsOnline && !IsFighting && Flow.Current != GameScreen.Result;
            AudioListener.pause = _room.IsHeld;
        }

        /// <summary>Behind the loading screen, draws everything once that a fight draws for the first time.</summary>
        private void Rehearse()
        {
            if (_stage.IsChanging || _room.IsWaiting)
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
                case "music-less": _settings.Music--; break;
                case "music-more": _settings.Music++; break;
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
            _music.Share = SavedSettings.ShareOf(_settings.Music);
            _sideCamera.ShakeShare = SavedSettings.ShareOf(_settings.Shake);
            _effects.FlashShare = SavedSettings.ShareOf(_settings.Flashes);
            _fighters.FlashShare = _effects.FlashShare;
            _room.Vibration.Share = SavedSettings.ShareOf(_settings.Vibration);
            _view.Music.Show(_settings.Music);
            _view.Sound.Show(_settings.Sound);
            _view.Shake.Show(_settings.Shake);
            _view.Flashes.Show(_settings.Flashes);
            _view.Vibration.Show(_settings.Vibration);
        }
    }
}
