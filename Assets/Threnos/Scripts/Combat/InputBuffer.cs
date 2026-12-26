namespace Threnos.Combat
{
    /// <summary>
    /// Remembers the last presses until the fighter can act on them, oldest first, so fast tapping loses nothing. It also
    /// knows whether a press ended the row that starts a special.
    /// </summary>
    public sealed class InputBuffer
    {
        /// <summary>How long a press waits. Longer than the recovery of any strike that a follow-up can cut short.</summary>
        public const int BufferTicks = 24;

        /// <summary>More would keep the fighter attacking long after the last tap.</summary>
        public const int MostPresses = 2;

        private readonly FighterData _data;
        private readonly CommandReader _commands;
        private readonly FlickReader _flicks = new FlickReader();
        private readonly WaitingPress[] _waiting = new WaitingPress[MostPresses];
        private int _count;
        private bool _keepsOnlyTheNewest;

        internal InputBuffer(FighterData data)
        {
            _data = data;
            _commands = new CommandReader(data);
        }

        /// <summary>The press whose turn it is.</summary>
        public FighterButtons Button => _count > 0 ? _waiting[0].Button : FighterButtons.None;
        public FighterButtons Direction => _count > 0 ? _waiting[0].Direction : FighterButtons.None;

        /// <summary>The move whose row of presses ended with this press, or null.</summary>
        public MoveData Command => _count > 0 ? _waiting[0].Command : null;

        public void Record(in FighterInput input)
        {
            var pressed = input.Pressed & (FighterButtons.Attacks | FighterButtons.Sidesteps);
            pressed |= _flicks.Read(input);
            var strongest = pressed == FighterButtons.None ? FighterButtons.None : Strongest(pressed);
            var command = _commands.Read(input, strongest & FighterButtons.Attacks);
            // Two flicks are a dash, a plan of its own. Without this a jab, a dash and a jab would end in a special.
            if ((strongest & FighterButtons.Dashes) != 0) _commands.StartAgain(input.Held & FighterButtons.Directions);
            if (pressed == FighterButtons.None) return;

            // A special, a sidestep and a dash are a new plan, so they do not wait behind strikes.
            var goesAhead = command != null || (strongest & (FighterButtons.Sidesteps | FighterButtons.Dashes | FighterButtons.Special)) != 0;
            if (goesAhead || _keepsOnlyTheNewest) _count = 0;
            if (_count == MostPresses) _count--;
            _waiting[_count++] = new WaitingPress
            {
                Button = strongest,
                Direction = input.Held & (FighterButtons.Down | FighterButtons.Forward),
                Command = command,
            };
        }

        public void Age()
        {
            _commands.Age();
            _flicks.Age();
            // A stun can last longer than a press waits, and the victim cannot act before its end.
            if (_keepsOnlyTheNewest) return;

            for (var i = 0; i < _count; i++) _waiting[i].Age++;
            while (_count > 0 && _waiting[0].Age > BufferTicks) Clear();
        }

        /// <summary>
        /// Forgets the press whose turn it was. A row of presses goes on, because the moves its attacks start are part of it.
        /// </summary>
        public void Clear()
        {
            if (_count == 0) return;

            _count--;
            for (var i = 0; i < _count; i++) _waiting[i] = _waiting[i + 1];
        }

        public void ClearAll()
        {
            _count = 0;
            _commands.Clear();
            _flicks.Clear();
        }

        /// <summary>The press itself still counts.</summary>
        public void ForgetCommand() => _waiting[0].Command = null;

        /// <summary>What was planned before a stun is over. During it only the newest press waits, because plans change.</summary>
        internal void StartStun()
        {
            ClearAll();
            _keepsOnlyTheNewest = true;
        }

        internal void EndStun() => _keepsOnlyTheNewest = false;

        internal void SaveOrRestore(SavedMoment moment)
        {
            _count = moment.Keep(_count, nameof(_count));
            _keepsOnlyTheNewest = moment.Keep(_keepsOnlyTheNewest, nameof(_keepsOnlyTheNewest));
            for (var i = 0; i < _waiting.Length; i++)
            {
                ref var press = ref _waiting[i];
                press.Button = (FighterButtons)moment.Keep((int)press.Button, nameof(press.Button));
                press.Direction = (FighterButtons)moment.Keep((int)press.Direction, nameof(press.Direction));
                press.Command = moment.Keep(press.Command, _data, nameof(press.Command));
                press.Age = moment.Keep(press.Age, nameof(press.Age));
            }

            moment.Enter(nameof(_commands));
            _commands.SaveOrRestore(moment);
            moment.Leave();
            moment.Enter(nameof(_flicks));
            _flicks.SaveOrRestore(moment);
            moment.Leave();
        }

        /// <summary>
        /// Two buttons on the same tick: the bigger commitment wins, so the result never depends on read order.
        /// </summary>
        private static FighterButtons Strongest(FighterButtons pressed)
        {
            if ((pressed & FighterButtons.Special) != 0) return FighterButtons.Special;
            if ((pressed & FighterButtons.Heavy) != 0) return FighterButtons.Heavy;
            if ((pressed & FighterButtons.Palm) != 0) return FighterButtons.Palm;
            if ((pressed & FighterButtons.Light) != 0) return FighterButtons.Light;
            if ((pressed & FighterButtons.SidestepLeft) != 0) return FighterButtons.SidestepLeft;
            if ((pressed & FighterButtons.SidestepRight) != 0) return FighterButtons.SidestepRight;
            return (pressed & FighterButtons.DashForward) != 0 ? FighterButtons.DashForward : FighterButtons.DashBack;
        }

        private struct WaitingPress
        {
            public FighterButtons Button;
            public FighterButtons Direction;
            public MoveData Command;
            public int Age;
        }
    }
}
