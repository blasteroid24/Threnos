using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// The faces of all fighters on a loop of film. The chosen one stands in the middle, larger. It can be pushed with a finger,
    /// tapped, or moved a picture at a time, and there can be any number of faces.
    /// </summary>
    internal sealed class FilmStrip : ISwipeable
    {
        private const string StripClass = "strip";
        private const string FilmClass = "film";
        private const string TileClass = "tile";
        private const string PictureClass = "tile__picture";
        private const string ChosenClass = "tile--chosen";

        /// <summary>From one picture to the next, in panel units. The middle one is larger and pushes the others away.</summary>
        private const float TileWidth = 146f;
        private const float MiddleScale = 1.17f;

        private readonly StripMotion _motion;
        private readonly FilmHoles _holes = new FilmHoles();
        private readonly string _tileName;
        private readonly Label _count;
        private readonly VisualElement _film;
        private readonly VisualElement[] _tiles;

        /// <summary>The same faces once more, for the other end of a short loop.</summary>
        private readonly VisualElement[] _again;
        private readonly SwipeFinger _finger = new SwipeFinger();
        private int _chosen;
        private bool _wasPushed;
        private float _drawnAt = float.NaN;

        /// <param name="tileName">What the pictures are called when they are pressed, followed by their place.</param>
        /// <param name="count">Says which one of how many it is. Can be null.</param>
        public FilmStrip(FilmFrame film, string tileName, IReadOnlyList<Texture2D> pictures, Label count = null)
        {
            _film = film;
            _tileName = tileName;
            _count = count;
            _motion = new StripMotion(pictures.Count, isRing: true);
            film.Strip = this;
            foreach (var name in new[] { ScreenButtons.ButtonClass, StripClass, FilmClass }) film.AddToClassList(name);
            film.Add(_holes);
            _again = AddTiles(pictures, "copy-of-" + tileName);
            _tiles = AddTiles(pictures, tileName);
            Mark();
            Draw();
        }

        /// <summary>Marks one and lets it roll to the middle. The first time it is there at once.</summary>
        public void Choose(int index)
        {
            // Somebody is just choosing another one.
            if (index == _chosen && _wasPushed) return;

            _wasPushed = false;
            if (index != _chosen)
            {
                _chosen = index;
                Mark();
            }

            if (float.IsNaN(_film.layout.width) || _film.layout.width == 0f) _motion.Jump(index);
            else if (_motion.Goal != index || _motion.IsHeld) _motion.RollTo(index);
        }

        /// <returns>The place of the picture with this name, or -1.</returns>
        public int IndexOf(string button) => Array.FindIndex(_tiles, tile => tile.name == button);

        /// <summary>One picture further, or back.</summary>
        public void Step(int pictures)
        {
            _motion.Step(pictures);
            _wasPushed = true;
        }

        /// <summary>Whom the player has pushed into the middle. It says so once, when the strip has stopped.</summary>
        /// <param name="atOnce">Do not wait until it has stopped.</param>
        /// <returns>The picture, or null when there is nobody new.</returns>
        public VisualElement TakePushed(bool atOnce)
        {
            if (!_wasPushed || _motion.IsHeld || !(atOnce || _motion.IsStill)) return null;

            _wasPushed = false;
            return _motion.Goal == _chosen ? null : _tiles[_motion.Goal];
        }

        public void Grab(Vector2 at)
        {
            _finger.Grab(at);
            _motion.Grab();
        }

        public void Drag(Vector2 at)
        {
            _motion.Drag(-_finger.Drag(at) / TileWidth);
            _wasPushed |= _finger.IsPushing;
        }

        public VisualElement LetGo()
        {
            _motion.LetGo();
            return _finger.IsPushing ? null : TileAt(_finger.At);
        }

        /// <summary>Call once per rendered frame.</summary>
        public void Advance(float seconds)
        {
            _motion.Advance(seconds);
            if (_motion.Position != _drawnAt) Draw();
        }

        private VisualElement[] AddTiles(IReadOnlyList<Texture2D> pictures, string tileName)
        {
            var tiles = new VisualElement[pictures.Count];
            for (var i = 0; i < tiles.Length; i++)
            {
                if (pictures[i] == null) throw new InvalidOperationException($"\"{_tileName}{i}\" has no picture for the menu.");

                tiles[i] = new VisualElement { name = tileName + i };
                tiles[i].AddToClassList(TileClass);
                var shown = new SlantedPicture(pictures[i]);
                shown.AddToClassList(PictureClass);
                tiles[i].Add(shown);
                _film.Add(tiles[i]);
            }

            return tiles;
        }

        private void Mark()
        {
            for (var i = 0; i < _tiles.Length; i++)
            {
                _tiles[i].EnableInClassList(ChosenClass, i == _chosen);
                _again[i].EnableInClassList(ChosenClass, i == _chosen);
            }

            if (_count != null) _count.text = $"{_chosen + 1} / {_tiles.Length}";
        }

        private void Draw()
        {
            _drawnAt = _motion.Position;
            for (var i = 0; i < _tiles.Length; i++)
            {
                var away = _motion.FromMiddle(i);
                Place(_tiles[i], away);
                Place(_again[i], away < 0f ? away + _tiles.Length : away - _tiles.Length);
            }

            _holes.Position = -_drawnAt * TileWidth;
        }

        private static void Place(VisualElement tile, float away)
        {
            var nearness = Mathf.Clamp01(1f - Mathf.Abs(away));
            var pushed = Mathf.Clamp(away, -1f, 1f) * (MiddleScale - 1f) * 0.5f;
            tile.style.translate = new Translate((away + pushed) * TileWidth, 0f);
            tile.style.scale = new Scale(Vector2.one * Mathf.Lerp(1f, MiddleScale, nearness));
        }

        private VisualElement TileAt(Vector2 at)
        {
            for (var i = 0; i < _tiles.Length; i++)
                if (_tiles[i].worldBound.Contains(at) || _again[i].worldBound.Contains(at)) return _tiles[i];

            return null;
        }
    }
}
