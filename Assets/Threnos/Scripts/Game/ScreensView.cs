using System;
using System.Collections.Generic;
using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Draws every screen around the fight, and moves smoothly from one to the next.</summary>
    internal sealed class ScreensView
    {
        private const string TouchClass = "touch";
        private const string LearningClass = "learning";
        private const string MovesClass = "columns";
        private const string MovesPrefix = "moves-";
        private const float FadeSeconds = 0.35f;
        private const float CoverSeconds = 0.22f;
        private const float BylineAfterSeconds = 1.1f;
        private const float BeginAfterSeconds = 2f;

        private static readonly Vector2 FromLeft = new Vector2(-140f, 0f);
        private static readonly Vector2 FromBelow = new Vector2(0f, 60f);

        private readonly VisualElement _root;
        private readonly SafeArea _safeArea;
        private readonly Dictionary<GameScreen, ScreenPanel> _screens;
        private readonly ScreenPanel[] _all;
        private readonly ScreenPanel _byline;
        private readonly ScreenPanel _begin;
        private readonly ScreenPanel _shade;
        private readonly ScreenPanel _dim;
        private readonly ScreenPanel _cover;
        private readonly ScreenPanel _hud;
        private readonly GameName _name;
        private readonly VisualElement _nameWhileLoading;
        private readonly VisualElement _nameOnTitle;
        private readonly VisualElement _nameInMenu;
        private readonly VisualElement _announcement;
        private readonly Label _result;
        private readonly Label _controlsDone;
        private readonly Label _fighterName;
        private readonly Label _fighterStyle;
        private readonly Label _arenaName;
        private readonly Label _arenaStyle;
        private readonly VisualElement _travel;
        private readonly Label _travelName;
        private readonly List<VisualElement> _moveLists;
        private GameScreen _screen = GameScreen.Loading;
        private float _titleSeconds;

        /// <param name="hud">The fight's own bars and buttons, which fade like a screen.</param>
        public ScreensView(VisualElement root, VisualElement hud)
        {
            _root = root;
            _safeArea = new SafeArea(root.Q("screens-safe-area"));
            Line = new LoadingLine(root);
            Sound = new StepRow(root, "sound");
            Shake = new StepRow(root, "shake");
            Flashes = new StepRow(root, "flashes");
            Vibration = new StepRow(root, "vibration");
            _announcement = hud.Q("announcement");
            _result = root.Q<Label>("result-title");
            _controlsDone = root.Q<Label>("controls-done-word");
            _nameWhileLoading = root.Q("loading-name");
            _nameOnTitle = root.Q("name-on-title");
            _nameInMenu = root.Q("name-in-menu");
            _name = new GameName(root.Q("name"), _nameWhileLoading);

            _screens = new Dictionary<GameScreen, ScreenPanel>
            {
                [GameScreen.Loading] = new ScreenPanel(root.Q("loading"), Vector2.zero, 0.6f),
                [GameScreen.Title] = new ScreenPanel(root.Q("title"), Vector2.zero, 0.3f, "begin"),
                [GameScreen.Menu] = new ScreenPanel(root.Q("menu"), FromLeft, 0.45f, "match"),
                [GameScreen.Controls] = new ScreenPanel(root.Q("controls"), FromBelow, FadeSeconds, "controls-done"),
                [GameScreen.Fight] = new ScreenPanel(root.Q("fight"), Vector2.zero, FadeSeconds),
                [GameScreen.Pause] = new ScreenPanel(root.Q("pause"), FromBelow, 0.25f, "resume"),
                [GameScreen.Result] = new ScreenPanel(root.Q("result"), FromBelow, FadeSeconds, "rematch"),
                [GameScreen.Settings] = new ScreenPanel(root.Q("settings"), FromBelow, FadeSeconds, "settings-back"),
                [GameScreen.Credits] = new ScreenPanel(root.Q("credits"), FromBelow, FadeSeconds, "credits-back"),
            };
            _byline = new ScreenPanel(root.Q("byline"), Vector2.zero, 0.7f);
            _begin = new ScreenPanel(root.Q("begin-word"), Vector2.zero, 0.7f);
            _shade = new ScreenPanel(root.Q("shade"), Vector2.zero, 0.6f);
            _dim = new ScreenPanel(root.Q("dim"), Vector2.zero, 0.25f);
            _cover = new ScreenPanel(root.Q("cover"), Vector2.zero, CoverSeconds);
            _hud = new ScreenPanel(hud, Vector2.zero, FadeSeconds);
            _all = new List<ScreenPanel>(_screens.Values) { _byline, _begin, _shade, _dim, _cover, _hud }.ToArray();

            _fighterName = root.Q<Label>("menu-fighter-name");
            _fighterStyle = root.Q<Label>("menu-fighter-style");
            _arenaName = root.Q<Label>("menu-arena-name");
            _arenaStyle = root.Q<Label>("menu-arena-style");
            _travel = root.Q("travel");
            _travelName = root.Q<Label>("travel-name");
            TravelLine = new LoadingLine(root, "travel-fill");
            Travels = false;
            _moveLists = root.Query(className: MovesClass).ToList();
            Show(GameScreen.Loading, false);
            _screens[GameScreen.Loading].SkipToEnd();
        }

        public IPanel Panel => _root.panel;
        public LoadingLine Line { get; }

        /// <summary>The line that fills while another arena loads.</summary>
        public LoadingLine TravelLine { get; }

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

        public bool HudIsShown
        {
            set => _hud.IsShown = value;
        }

        private bool IsReady => _screens[_screen].IsReady && !_cover.IsShown;

        /// <param name="isLearning">Whether the controls page leads into the first fight.</param>
        public void Show(GameScreen screen, bool isLearning)
        {
            if (screen == GameScreen.Title)
            {
                _titleSeconds = 0f;

                // They were only drawn behind the loading screen, to be ready.
                _hud.IsShown = false;
                _hud.SkipToEnd();
            }

            if (screen == GameScreen.Controls)
            {
                _root.EnableInClassList(LearningClass, isLearning);
                _controlsDone.text = isLearning ? "FIGHT" : "BACK";
            }

            _screen = screen;

            // "Round 1" stands where the word "Paused" does.
            _announcement.visible = screen != GameScreen.Pause;
            foreach (var pair in _screens) pair.Value.IsShown = pair.Key == screen;
            _screens[GameScreen.Menu].KeepsPlace = screen == GameScreen.Menu;
            _shade.IsShown = screen is GameScreen.Title or GameScreen.Menu;
            _dim.IsShown =
                screen is GameScreen.Pause or GameScreen.Settings or GameScreen.Credits or GameScreen.Controls;
            _name.Show(screen switch
            {
                GameScreen.Loading => _nameWhileLoading,
                GameScreen.Title => _nameOnTitle,
                GameScreen.Menu => _nameInMenu,
                _ => null,
            });
        }

        public void ShowResult(string words) => _result.text = words;

        /// <summary>Call once per rendered frame.</summary>
        public void Advance(float seconds, bool hasTouch)
        {
            _safeArea.Keep();
            _root.EnableInClassList(TouchClass, hasTouch);

            var onTitle = _screen == GameScreen.Title;
            if (onTitle) _titleSeconds += seconds;
            _byline.IsShown = onTitle && _titleSeconds > BylineAfterSeconds;
            _begin.IsShown = onTitle && _titleSeconds > BeginAfterSeconds;

            // On its way up from the title the name crosses the place of the buttons.
            _screens[GameScreen.Menu].IsShown = _screen == GameScreen.Menu && _name.HasPassed;

            // The bars change along with the fight, unseen.
            if (IsDark) _hud.SkipToEnd();
            foreach (var panel in _all) panel.Advance(seconds);
            _name.Advance(seconds);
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
            _arenaStyle.text = style;
            _travelName.text = name;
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
