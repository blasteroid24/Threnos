using System;
using System.Collections.Generic;
using System.Linq;
using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Draws every screen around the fight, and moves smoothly from one to the next.</summary>
    internal sealed class ScreensView
    {
        private const string TouchClass = "touch";
        private const string CalmClass = "dim--calm";
        private const string LearningClass = "learning";
        private const string MovesClass = "columns";
        private const string MovesPrefix = "moves-";
        private const float FadeSeconds = 0.35f;
        private const float CoverSeconds = 0.22f;

        private static readonly Vector2 FromLeft = new Vector2(-140f, 0f);
        private static readonly Vector2 FromBelow = new Vector2(0f, 60f);

        private readonly VisualElement _root;
        private readonly SafeArea _safeArea;
        private readonly Dictionary<GameScreen, ScreenPanel> _screens;
        private readonly ScreenPanel[] _all;
        private readonly ScreenPanel _shade;
        private readonly ScreenPanel _dim;
        private readonly VisualElement _dimElement;
        private readonly ScreenPanel _cover;
        private readonly ScreenPanel _hud;
        private readonly VisualElement _announcement;
        private readonly Label _result;
        private readonly Label _resultNote;
        private readonly Label _resultReport;
        private readonly Label _rematchWord;
        private readonly Label _toMenuWord;
        private readonly Label _pauseTitle;
        private readonly VisualElement _restart;
        private readonly VisualElement _openAccount;
        private readonly Label _controlsDone;
        private readonly Label _fighterName;
        private readonly Label _fighterStyle;
        private readonly Label _arenaName;
        private readonly VisualElement _loadingLine;
        private readonly VisualElement _travel;
        private readonly Label _travelName;
        private readonly Label _travelStyle;
        private readonly List<VisualElement> _moveLists;
        private GameScreen _screen = GameScreen.Loading;

        /// <param name="hud">The fight's own bars and buttons, which fade like a screen.</param>
        public ScreensView(
            VisualElement root, VisualElement hud, IReadOnlyList<PlayableFighter> fighters, IReadOnlyList<PlayableArena> arenas,
            ScreenFlow flow)
        {
            _root = root;
            _safeArea = new SafeArea(root.Q("screens-safe-area"));
            Line = new LoadingLine(root);
            Music = new StepRow(root, "music");
            Sound = new StepRow(root, "sound");
            Shake = new StepRow(root, "shake");
            Flashes = new StepRow(root, "flashes");
            Vibration = new StepRow(root, "vibration");
            _announcement = hud.Q("announcement");
            _result = root.Q<Label>("result-title");
            _resultNote = root.Q<Label>("result-note");
            _resultReport = root.Q<Label>("result-report");
            _rematchWord = root.Q<Label>("rematch-word");
            _toMenuWord = root.Q<Label>("to-menu-word");
            _pauseTitle = root.Q<Label>("pause-title");
            _restart = root.Q("restart");
            _openAccount = root.Q("open-account");
            Connection = new ConnectionSign(root);
            _controlsDone = root.Q<Label>("controls-done-word");

            // Before the screens are looked through for their buttons.
            Room = new RoomView(root, fighters, arenas);
            Account = new AccountView(root, fighters);
            Fighters = new PictureRow(root.Q("menu-fighters"), "fighter-", fighters.Select(fighter => fighter.Portrait));
            Arenas = new PictureRow(root.Q("menu-arenas"), "arena-", arenas.Select(arena => arena.Picture));

            _screens = new Dictionary<GameScreen, ScreenPanel>
            {
                [GameScreen.Loading] = new ScreenPanel(root.Q("loading"), Vector2.zero, 0.6f),
                [GameScreen.Menu] = new ScreenPanel(root.Q("menu"), FromLeft, 0.45f, "match"),
                [GameScreen.Controls] = new ScreenPanel(root.Q("controls"), FromBelow, FadeSeconds, "controls-done"),
                [GameScreen.Fight] = new ScreenPanel(root.Q("fight"), Vector2.zero, FadeSeconds),
                [GameScreen.Pause] = new ScreenPanel(root.Q("pause"), FromBelow, 0.25f, "resume"),
                [GameScreen.Result] = new ScreenPanel(root.Q("result"), FromBelow, FadeSeconds, "rematch"),
                [GameScreen.Settings] = new ScreenPanel(root.Q("settings"), FromBelow, FadeSeconds, "settings-back"),
                [GameScreen.Credits] = new ScreenPanel(root.Q("credits"), FromBelow, FadeSeconds, "credits-back"),
                [GameScreen.Account] = new ScreenPanel(root.Q("account"), FromBelow, FadeSeconds, "account-back"),
                [GameScreen.Deletion] = new ScreenPanel(root.Q("deletion"), FromBelow, FadeSeconds, "deletion-back"),
                [GameScreen.Friend] = new ScreenPanel(root.Q("friend"), FromBelow, FadeSeconds, "create-room"),
                [GameScreen.Room] = new ScreenPanel(root.Q("room"), FromBelow, FadeSeconds, "ready"),
            };
            _shade = new ScreenPanel(root.Q("shade"), Vector2.zero, 0.6f);
            _dimElement = root.Q("dim");
            _dim = new ScreenPanel(_dimElement, Vector2.zero, 0.25f);
            _cover = new ScreenPanel(root.Q("cover"), Vector2.zero, CoverSeconds);
            _hud = new ScreenPanel(hud, Vector2.zero, FadeSeconds);
            _all = new List<ScreenPanel>(_screens.Values) { _shade, _dim, _cover, _hud }.ToArray();

            _fighterName = root.Q<Label>("menu-fighter-name");
            _fighterStyle = root.Q<Label>("menu-fighter-style");
            _arenaName = root.Q<Label>("menu-arena-name");
            _loadingLine = root.Q("loading-line");
            _travel = root.Q("travel");
            _travelName = root.Q<Label>("travel-name");
            _travelStyle = root.Q<Label>("travel-style");
            TravelLine = new LoadingLine(root, "travel-fill");
            Travels = false;
            _moveLists = root.Query(className: MovesClass).ToList();
            Show(flow);
            _screens[GameScreen.Loading].SkipToEnd();
        }

        public IPanel Panel => _root.panel;
        public LoadingLine Line { get; }

        /// <summary>The line that fills while another arena loads.</summary>
        public LoadingLine TravelLine { get; }

        /// <summary>The faces to choose a fighter by.</summary>
        public PictureRow Fighters { get; }

        public PictureRow Arenas { get; }
        public RoomView Room { get; }
        public AccountView Account { get; }
        public ConnectionSign Connection { get; }
        public StepRow Music { get; }
        public StepRow Sound { get; }
        public StepRow Shake { get; }
        public StepRow Flashes { get; }
        public StepRow Vibration { get; }

        /// <summary>What can be pressed now: nothing until the screen has mostly arrived.</summary>
        public VisualElement[] Buttons => IsReady ? _screens[_screen].Buttons : Array.Empty<VisualElement>();

        /// <summary>What Enter presses now, or null.</summary>
        public VisualElement MainButton => IsReady ? _screens[_screen].MainButton : null;

        /// <summary>The dark between two places that cannot be shown moving into each other.</summary>
        public bool Covers
        {
            set => _cover.IsShown = value;
        }

        /// <summary>Whether the dark says where it leads, because it lasts as long as the arena takes to load.</summary>
        public bool Travels
        {
            set => _travel.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Whether nothing can be seen, so everything behind may change at once.</summary>
        public bool IsDark => _cover.IsFull;

        /// <summary>Whether the loading screen says how far it is. The opening of the app has its own line.</summary>
        public bool LoadingLineIsShown
        {
            set => _loadingLine.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public bool HudIsShown
        {
            set => _hud.IsShown = value;
        }

        private bool IsReady => _screens[_screen].IsReady && !_cover.IsShown;

        /// <summary>Goes over to the current screen of <paramref name="flow"/>.</summary>
        public void Show(ScreenFlow flow)
        {
            var screen = flow.Current;
            if (_screen == GameScreen.Loading && screen == GameScreen.Menu)
            {
                // They were only drawn behind the loading screen, to be ready.
                _hud.IsShown = false;
                _hud.SkipToEnd();
            }

            if (screen == GameScreen.Controls)
            {
                _root.EnableInClassList(LearningClass, flow.IsLearning);
                _controlsDone.text = !flow.IsLearning ? "BACK" : flow.LearnsForFriend ? "GO ON" : "FIGHT";
            }

            _screen = screen;
            _pauseTitle.text = flow.IsOnline ? "THE FIGHT GOES ON" : "PAUSED";
            _restart.style.display = flow.IsOnline ? DisplayStyle.None : DisplayStyle.Flex;
            _toMenuWord.text = flow.IsOnline ? "ROOM" : "MENU";
            if (screen == GameScreen.Settings) _openAccount.style.display = flow.MayOpenAccount ? DisplayStyle.Flex : DisplayStyle.None;

            // "Round 1" stands where the word "Paused" does.
            _announcement.visible = screen != GameScreen.Pause;
            foreach (var pair in _screens) pair.Value.IsShown = pair.Key == screen;
            _shade.IsShown = screen == GameScreen.Menu;
            // Behind words and letters to read, a fighter is only in the way. Not while the page fades out: it would flicker.
            var isCalm = screen is GameScreen.Friend or GameScreen.Room or GameScreen.Account or GameScreen.Deletion;
            if (isCalm || screen != GameScreen.Menu) _dimElement.EnableInClassList(CalmClass, isCalm);
            _dim.IsShown = isCalm ||
                screen is GameScreen.Pause or GameScreen.Settings or GameScreen.Credits or GameScreen.Controls;
        }

        /// <summary>Only for us, below the result of an online match.</summary>
        public void ShowReport(string words)
        {
            _resultReport.text = words;
            _resultReport.style.display = DisplayStyle.Flex;
        }

        public void ShowResult(string words)
        {
            _result.text = words;
            _resultReport.style.display = DisplayStyle.None;
            ShowRematch(isWanted: false, string.Empty);
        }

        /// <param name="isWanted">Whether this player has asked for another match and waits for the other one.</param>
        /// <param name="note">Under the result.</param>
        public void ShowRematch(bool isWanted, string note)
        {
            _rematchWord.text = isWanted ? "WAITING" : "REMATCH";
            _resultNote.text = note;
        }

        /// <summary>Call once per rendered frame.</summary>
        public void Advance(float seconds, bool hasTouch)
        {
            _safeArea.Keep();
            _root.EnableInClassList(TouchClass, hasTouch);

            // The bars change along with the fight, unseen.
            if (IsDark) _hud.SkipToEnd();
            foreach (var panel in _all) panel.Advance(seconds);
        }

        /// <param name="file">The name of the fighter's file. The controls page has a part for each.</param>
        /// <param name="style">One line about how the fighter fights.</param>
        public void ShowFighter(FighterData fighter, string file, string style)
        {
            _fighterName.text = fighter.Name.ToUpperInvariant();
            _fighterStyle.text = style;
            foreach (var moves in _moveLists)
                moves.style.display = moves.name == MovesPrefix + file ? DisplayStyle.Flex : DisplayStyle.None;

            var shown = _moveLists.Find(moves => moves.name == MovesPrefix + file) ??
                throw new InvalidOperationException($"The controls page has no \"{MovesPrefix + file}\".");
            NameSpecials(shown, fighter);
        }

        /// <param name="style">One line about the place.</param>
        public void ShowArena(string name, string style)
        {
            _arenaName.text = name;
            _travelName.text = name;
            _travelStyle.text = style;
        }

        private static void NameSpecials(VisualElement root, FighterData fighter)
        {
            var row = 0;
            foreach (var move in fighter.Moves)
            {
                if (!move.IsSpecial) continue;

                row++;
                root.Q<Label>($"special-{row}-name").text = move.Name.ToUpperInvariant();
                root.Q<Label>($"special-{row}-cost").text = $"{move.Cost} POWER";
                root.Q<Label>($"special-{row}-presses").text = PressesOf(move);
            }
        }

        private static string PressesOf(MoveData move) => move.Direction switch
        {
            MoveDirection.Command => string.Join(", ", move.Command),
            MoveDirection.Any => $"{move.Button} button",
            _ => $"{move.Direction} + {move.Button}",
        };
    }
}
