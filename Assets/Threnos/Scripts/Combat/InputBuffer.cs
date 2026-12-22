namespace Threnos.Combat
{
    /// <summary>
    /// Remembers the latest action press for a few ticks, with the direction held at that moment, so a button
    /// pressed slightly early still counts.
    /// </summary>
    public sealed class InputBuffer
    {
        public const int BufferTicks = 8;

        private int _age;

        public FighterButtons Button { get; private set; }
        public FighterButtons Direction { get; private set; }

        public void Record(in FighterInput input)
        {
            var pressed = input.Pressed & (FighterButtons.Attacks | FighterButtons.Sidesteps);
            if (pressed == FighterButtons.None) return;

            Button = Strongest(pressed);
            Direction = input.Held & (FighterButtons.Down | FighterButtons.Forward);
            _age = 0;
        }

        public void Age()
        {
            if (Button == FighterButtons.None) return;

            _age++;
            if (_age > BufferTicks) Clear();
        }

        public void Clear()
        {
            Button = FighterButtons.None;
            Direction = FighterButtons.None;
            _age = 0;
        }

        /// <summary>
        /// Two buttons on the same tick: the bigger commitment wins, so the result never depends on read order.
        /// </summary>
        private static FighterButtons Strongest(FighterButtons pressed)
        {
            if ((pressed & FighterButtons.Special3) != 0) return FighterButtons.Special3;
            if ((pressed & FighterButtons.Special2) != 0) return FighterButtons.Special2;
            if ((pressed & FighterButtons.Special1) != 0) return FighterButtons.Special1;
            if ((pressed & FighterButtons.Heavy) != 0) return FighterButtons.Heavy;
            if ((pressed & FighterButtons.Palm) != 0) return FighterButtons.Palm;
            if ((pressed & FighterButtons.Light) != 0) return FighterButtons.Light;
            return (pressed & FighterButtons.SidestepLeft) != 0
                ? FighterButtons.SidestepLeft
                : FighterButtons.SidestepRight;
        }
    }
}
