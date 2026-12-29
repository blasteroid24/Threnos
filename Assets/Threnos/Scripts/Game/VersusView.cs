using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// Who meets whom, on two film frames that slide together over the screen. While they are closed, the fighters and the arena
    /// load behind them.
    /// </summary>
    internal sealed class VersusView
    {
        private const float SlideSeconds = 0.32f;

        /// <summary>Long enough to read two names.</summary>
        private const float ReadSeconds = 1.2f;

        private readonly IReadOnlyList<PlayableFighter> _fighters;
        private readonly IReadOnlyList<PlayableArena> _arenas;
        private readonly Texts _texts;
        private readonly VisualElement _root;
        private readonly VisualElement _middle;
        private readonly Label _arenaName;
        private readonly Side _own;
        private readonly Side _other;
        private float _amount;
        private float _closedSeconds;

        public VersusView(VisualElement root, IReadOnlyList<PlayableFighter> fighters, IReadOnlyList<PlayableArena> arenas, Texts texts)
        {
            _fighters = fighters;
            _arenas = arenas;
            _texts = texts;
            _root = root.Q("versus");
            _middle = root.Q("versus-middle");
            _arenaName = root.Q<Label>("versus-arena");
            _own = new Side(root.Q("versus-own"));
            _other = new Side(root.Q("versus-other"));
            Draw();
        }

        public bool IsShown { get; set; }

        /// <summary>Whether nothing behind it can be seen.</summary>
        public bool IsClosed => _amount == 1f;

        /// <summary>Whether it was closed long enough.</summary>
        public bool IsRead => _closedSeconds >= ReadSeconds;

        /// <param name="ownPlayer">What the player on the left is called.</param>
        public void Fill(int own, int other, int arena, string ownPlayer, string otherPlayer)
        {
            var isSame = own == other;
            var (left, right) = (_fighters[own], _fighters[other]);
            _own.Show(left.VersusPicture, left.VersusBackdrop, left.Light, ownPlayer, NameOf(left), _texts[left.StyleKey]);
            _other.Show(
                isSame ? right.OtherVersusPicture : right.VersusPicture, right.VersusBackdrop, isSame ? right.OtherLight : right.Light,
                otherPlayer, NameOf(right), _texts[right.StyleKey]);
            _arenaName.text = _texts[_arenas[arena].NameKey];
            _closedSeconds = 0f;
        }

        /// <summary>Call once per rendered frame.</summary>
        public void Advance(float seconds)
        {
            if (IsShown && IsClosed) _closedSeconds += seconds;
            if (_amount > 0f)
            {
                _own.Advance(seconds);
                _other.Advance(seconds);
            }

            if (_amount == (IsShown ? 1f : 0f)) return;

            _amount = Mathf.MoveTowards(_amount, IsShown ? 1f : 0f, seconds / SlideSeconds);
            Draw();
        }

        private string NameOf(PlayableFighter fighter) => _texts[fighter.File.name + ".name"].ToUpperInvariant();

        private void Draw()
        {
            _root.style.display = _amount > 0f ? DisplayStyle.Flex : DisplayStyle.None;

            // They fall into place, and are drawn apart faster and faster.
            var away = 1f - _amount;
            var way = IsShown ? away * away * away : 1f - Mathf.Pow(_amount, 3f);
            _own.SlideTo(-way);
            _other.SlideTo(way);
            _middle.style.opacity = Mathf.Clamp01(_amount * 4f - 3f);
        }

        private sealed class Side
        {
            /// <summary>In percent of the screen. Each half reaches over the middle by its slant.</summary>
            private const float WholeWay = 62f;

            private readonly VisualElement _root;
            private readonly VersusHalf _half;
            private readonly Label _player;
            private readonly Label _name;
            private readonly Label _style;

            public Side(VisualElement root)
            {
                _root = root;
                _half = root.Q<VersusHalf>();
                _player = root.Q<Label>(className: "versus__player");
                _name = root.Q<Label>(className: "versus__name");
                _style = root.Q<Label>(className: "versus__style");
            }

            public void Show(Texture2D picture, Texture2D backdrop, Color light, string player, string name, string style)
            {
                _half.Show(picture, backdrop, light);
                _player.text = player;
                _name.text = name;
                _style.text = style;
            }

            public void Advance(float seconds) => _half.Advance(seconds);

            public void SlideTo(float way) => _root.style.translate = new Translate(Length.Percent(way * WholeWay), 0f);
        }
    }
}
