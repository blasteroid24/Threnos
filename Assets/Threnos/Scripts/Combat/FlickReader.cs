namespace Threnos.Combat
{
    /// <summary>
    /// Watches one fighter's directions for forward or back pressed twice in a short time, which is a dash. An attack in between
    /// makes it something else, like the row of a special.
    /// </summary>
    internal sealed class FlickReader
    {
        /// <summary>The longest time from one press to the next.</summary>
        public const int LongestGap = 15;

        private FighterButtons _held;
        private FighterButtons _first;
        private int _gap;

        /// <returns>The dash whose second press is on this tick, or none.</returns>
        public FighterButtons Read(in FighterInput input)
        {
            // A stick only says where it is held, so a press is also a direction that was not held before.
            var pressed = ((input.Held & ~_held) | input.Pressed) & FighterButtons.Directions;
            _held = input.Held & FighterButtons.Directions;

            var dash = FighterButtons.None;
            var isDown = ((input.Held | pressed) & FighterButtons.Down) != 0;
            var way = pressed & (FighterButtons.Forward | FighterButtons.Back);
            if (isDown || way == (FighterButtons.Forward | FighterButtons.Back))
            {
                _first = FighterButtons.None;
            }
            else if (way != FighterButtons.None)
            {
                if (way == _first) dash = way == FighterButtons.Forward ? FighterButtons.DashForward : FighterButtons.DashBack;
                _first = dash == FighterButtons.None ? way : FighterButtons.None;
                _gap = 0;
            }

            if ((input.Pressed & FighterButtons.Attacks) != 0) _first = FighterButtons.None;
            return dash;
        }

        public void Age()
        {
            _gap++;
            if (_gap > LongestGap) _first = FighterButtons.None;
        }

        /// <summary>What is held stays known, or a direction held all along would count as pressed again.</summary>
        public void Clear() => _first = FighterButtons.None;

        public void SaveOrRestore(SavedMoment moment)
        {
            _held = (FighterButtons)moment.Keep((int)_held, nameof(_held));
            _first = (FighterButtons)moment.Keep((int)_first, nameof(_first));
            _gap = moment.Keep(_gap, nameof(_gap));
        }
    }
}
