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
        private const string NarrowClass = "narrow";
        private const float NarrowBelow = 1.6f;
        private const string CalmClass = "dim--calm";
        private const string LearningClass = "learning";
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
        private readonly Label _pauseTitle;
        private readonly VisualElement _restart;
        private readonly VisualElement _skip;
        private readonly VisualElement _openAccount;
        private readonly Label _controlsDone;
        private readonly Label _fighterName;
        private readonly Label _fighterStyle;
        private readonly Label _arenaName;
        private readonly VisualElement _loadingLine;
        private readonly VisualElement _travel;
        private readonly Label _travelName;
        private readonly Label _travelStyle;
        private readonly MoveListView _moves;
        private readonly Texts _texts;
        private GameScreen _screen = GameScreen.Loading;

        /// <param name="hud">The fight's own bars and buttons, which fade like a screen.</param>
        public ScreensView(
            VisualElement root, VisualElement hud, IReadOnlyList<PlayableFighter> fighters, IReadOnlyList<PlayableArena> arenas,
            ScreenFlow flow, Texts texts)
        {
            _root = root;
            _texts = texts;
            texts.WriteInto(root);
            _safeArea = new SafeArea(root.Q("screens-safe-area"));
            // Tablets. They are so much larger that the longest page may use smaller letters there.
            root.RegisterCallback<GeometryChangedEvent>(
                change => root.EnableInClassList(NarrowClass, change.newRect.width < NarrowBelow * change.newRect.height));
            Line = new LoadingLine(root);
            Music = new StepRow(root, "music", texts);
            Sound = new StepRow(root, "sound", texts);
            Shake = new StepRow(root, "shake", texts);
            Flashes = new StepRow(root, "flashes", texts);
            Vibration = new StepRow(root, "vibration", texts);
            _announcement = hud.Q("announcement");
            _pauseTitle = root.Q<Label>("pause-title");
            _restart = root.Q("restart");
            _skip = root.Q("skip");
            _openAccount = root.Q("open-account");
            Connection = new ConnectionSign(root, texts);
            _controlsDone = root.Q<Label>("controls-done-word");

            // Before the screens are looked through for their buttons.
            Room = new RoomView(root, fighters, arenas, texts);
            Account = new AccountView(root, fighters, texts);
            Result = new ResultView(root, fighters, texts);
            Fighters = new FilmStrip(
                root.Q<FilmFrame>("menu-fighters"), "fighter-", fighters.Select(fighter => fighter.Portrait).ToArray(),
                root.Q<Label>("menu-fighters-count"));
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
            Versus = new VersusView(root, fighters, arenas, texts);
            TravelLine = new LoadingLine(root, "travel-fill");
            Travels = false;
            _moves = new MoveListView(root);
            Show(flow);
            _screens[GameScreen.Loading].SkipToEnd();
        }

        public IPanel Panel => _root.panel;
        public LoadingLine Line { get; }

        /// <summary>The line that fills while another arena loads.</summary>
        public LoadingLine TravelLine { get; }

        /// <summary>The faces to choose a fighter by.</summary>
        public FilmStrip Fighters { get; }

        public PictureRow Arenas { get; }
        public RoomView Room { get; }
        public AccountView Account { get; }
        public ResultView Result { get; }
        public VersusView Versus { get; }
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

        /// <summary>The strip on which a fighter is chosen by pushing it, or null. On the result page a tap starts a fight, so there it
        /// only shows who is there.</summary>
        public FilmStrip Strip => !IsReady ? null
            : _screen == GameScreen.Menu ? Fighters
            : _screen == GameScreen.Room ? Room.Fighters : null;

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
        public bool IsDark => _cover.IsFull && (!Versus.IsShown || Versus.IsClosed);

        /// <summary>Whether the loading screen says how far it is. The opening of the app has its own line.</summary>
        public bool LoadingLineIsShown
        {
            set => _loadingLine.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public bool HudIsShown
        {
            set => _hud.IsShown = value;
        }

        /// <summary>Whether the opening scene can be left out.</summary>
        public bool SkipIsShown
        {
            set => _skip.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private bool IsReady => _screens[_screen].IsReady && !_cover.IsShown && !Versus.IsShown;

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
                _controlsDone.text = _texts[!flow.IsLearning ? "button.back" : flow.LearnsForFriend ? "controls.go-on" : "controls.fight"];
            }

            _screen = screen;
            _pauseTitle.text = _texts[flow.IsOnline ? "pause.title-online" : "pause.title"];
            _restart.style.display = flow.IsOnline ? DisplayStyle.None : DisplayStyle.Flex;
            Result.IsOnline = flow.IsOnline;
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

        /// <summary>Call once per rendered frame.</summary>
        public void Advance(float seconds, bool hasTouch)
        {
            _safeArea.Keep();
            _root.EnableInClassList(TouchClass, hasTouch);

            // The bars change along with the fight, unseen.
            if (IsDark) _hud.SkipToEnd();
            foreach (var panel in _all) panel.Advance(seconds);
            Versus.Advance(seconds);
            Fighters.Advance(seconds);
            Room.Fighters.Advance(seconds);
            Result.Fighters.Advance(seconds);
            Account.Records.Advance(seconds);
        }

        /// <param name="fighter">The numbers of <paramref name="chosen"/>. The controls page is made from them.</param>
        public void ShowFighter(FighterData fighter, PlayableFighter chosen)
        {
            _fighterName.text = _texts.NameOf(fighter).ToUpperInvariant();
            _fighterStyle.text = _texts[chosen.StyleKey];
            _moves.Show(new MoveList(fighter, _texts), chosen.NotePicture);
        }

        public void ShowArena(PlayableArena arena)
        {
            _arenaName.text = _texts[arena.NameKey];
            _travelName.text = _arenaName.text;
            _travelStyle.text = _texts[arena.StyleKey];
        }
    }
}
