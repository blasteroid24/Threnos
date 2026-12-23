namespace Threnos.Combat
{
    /// <summary>
    /// Remembers the latest action press for a few ticks, with the direction held at that moment, so a button
    /// pressed slightly early still counts.
    /// </summary>
    public sealed class InputBuffer
    {
        public const int BufferTicks = 8;

        private readonly CommandReader _commands;
        private int _age;

        internal InputBuffer(FighterData data)
        {
            _commands = new CommandReader(data);
        }

        public FighterButtons Button { get; private set; }
        public FighterButtons Direction { get; private set; }

        /// <summary>The move whose row of presses ended with this press, or null.</summary>
        public MoveData Command { get; private set; }

        public void Record(in FighterInput input)
        {
            var pressed = input.Pressed & (FighterButtons.Attacks | FighterButtons.Sidesteps);
            var strongest = pressed == FighterButtons.None ? FighterButtons.None : Strongest(pressed);
            var command = _commands.Read(input, strongest & FighterButtons.Attacks);
            if (pressed == FighterButtons.None) return;

            Button = strongest;
            Command = command;
            Direction = input.Held & (FighterButtons.Down | FighterButtons.Forward);
            _age = 0;
        }

        public void Age()
        {
            _commands.Age();
            if (Button == FighterButtons.None) return;

            _age++;
            if (_age > BufferTicks) Clear();
        }

        /// <summary>Forgets the press. A row of presses goes on, because the moves its attacks start are part of it.</summary>
        public void Clear()
        {
            Button = FighterButtons.None;
            Direction = FighterButtons.None;
            Command = null;
            _age = 0;
        }

        public void ClearAll()
        {
            Clear();
            _commands.Clear();
        }

        /// <summary>The press itself still counts.</summary>
        public void ForgetCommand() => Command = null;

        /// <summary>
        /// Two buttons on the same tick: the bigger commitment wins, so the result never depends on read order.
        /// </summary>
        private static FighterButtons Strongest(FighterButtons pressed)
        {
            if ((pressed & FighterButtons.Special) != 0) return FighterButtons.Special;
            if ((pressed & FighterButtons.Heavy) != 0) return FighterButtons.Heavy;
            if ((pressed & FighterButtons.Palm) != 0) return FighterButtons.Palm;
            if ((pressed & FighterButtons.Light) != 0) return FighterButtons.Light;
            return (pressed & FighterButtons.SidestepLeft) != 0
                ? FighterButtons.SidestepLeft
                : FighterButtons.SidestepRight;
        }
    }
}
