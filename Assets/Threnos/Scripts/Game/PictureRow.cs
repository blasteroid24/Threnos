using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>A row of small pictures in the menu, one of which is chosen.</summary>
    internal sealed class PictureRow
    {
        private const string TileClass = "tile";
        private const string PictureClass = "tile__picture";
        private const string ChosenClass = "tile--chosen";

        private readonly List<VisualElement> _tiles = new List<VisualElement>();

        /// <param name="tileName">What the buttons are called, followed by their place in the row.</param>
        public PictureRow(VisualElement row, string tileName, IEnumerable<Texture2D> pictures)
        {
            foreach (var picture in pictures)
            {
                if (picture == null)
                    throw new InvalidOperationException($"\"{tileName}{_tiles.Count}\" has no picture for the menu.");

                var tile = new VisualElement { name = tileName + _tiles.Count };
                tile.AddToClassList(ScreenButtons.ButtonClass);
                tile.AddToClassList(TileClass);
                var shown = new SlantedPicture(picture);
                shown.AddToClassList(PictureClass);
                tile.Add(shown);
                row.Add(tile);
                _tiles.Add(tile);
            }
        }

        public void Choose(int index)
        {
            for (var i = 0; i < _tiles.Count; i++) _tiles[i].EnableInClassList(ChosenClass, i == index);
        }

        /// <returns>The place in the row of the button with this name, or -1.</returns>
        public int IndexOf(string button) => _tiles.FindIndex(tile => tile.name == button);
    }
}
