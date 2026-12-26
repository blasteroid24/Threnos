using System.Collections.Generic;
using System.Linq;
using Threnos.Combat;

namespace Threnos.Tests
{
    /// <summary>Somebody who presses at random, but like a hand on a pad: holds directions for a while, strikes, dashes, steps aside and
    /// presses the rows of specials. So matches get into states that the computer opponent never plays.</summary>
    internal sealed class RandomPresses
    {
        private const int LongestHold = 40;
        private const int TicksPerPress = 3;

        private static readonly FighterButtons[] Holds =
        {
            FighterButtons.None, FighterButtons.Forward, FighterButtons.Forward, FighterButtons.Forward, FighterButtons.Back,
            FighterButtons.Back, FighterButtons.Down, FighterButtons.Down | FighterButtons.Back,
        };

        private readonly SeededRandom _random;
        private readonly MoveData[] _starters;
        private readonly MoveData[] _rows;
        private readonly Queue<FighterInput> _planned = new Queue<FighterInput>();

        public RandomPresses(FighterData fighter, int seed)
        {
            _random = new SeededRandom(seed);
            _starters = fighter.Moves.Where(move => move.Direction is not (MoveDirection.Command or MoveDirection.ChainOnly)).ToArray();
            _rows = fighter.Moves.Where(move => move.Command.Count > 0).ToArray();
        }

        public FighterInput Next()
        {
            while (_planned.Count == 0) Plan();
            return _planned.Dequeue();
        }

        private void Plan()
        {
            var roll = _random.Next(100);
            if (roll < 30) Hold(Holds[_random.Next(Holds.Length)], 1 + _random.Next(LongestHold));
            else if (roll < 75) Strike(_starters[_random.Next(_starters.Length)]);
            else if (roll < 85 && _rows.Length > 0) PressRow(_rows[_random.Next(_rows.Length)]);
            else if (roll < 90) Press(_random.Chance(50) ? FighterButtons.SidestepLeft : FighterButtons.SidestepRight, FighterButtons.None);
            else if (roll < 96) Dash(_random.Chance(70) ? FighterButtons.Forward : FighterButtons.Back);
            else _planned.Enqueue(new FighterInput((FighterButtons)_random.Next(512), (FighterButtons)_random.Next(512)));
        }

        private void Strike(MoveData move)
        {
            if (move.Direction == MoveDirection.Dash) Dash(FighterButtons.Forward);
            Press(move.Button, move.Direction switch
            {
                MoveDirection.Down => FighterButtons.Down,
                MoveDirection.Forward => FighterButtons.Forward,
                _ => FighterButtons.None,
            });
            Hold(FighterButtons.None, _random.Next(12));
        }

        private void PressRow(MoveData special)
        {
            foreach (var press in special.Command) Press(press, FighterButtons.None);
        }

        private void Dash(FighterButtons way)
        {
            Press(way, FighterButtons.None);
            Press(way, FighterButtons.None);
        }

        private void Press(FighterButtons button, FighterButtons with)
        {
            _planned.Enqueue(new FighterInput(button | with, button));
            Hold(with, TicksPerPress - 1);
        }

        private void Hold(FighterButtons held, int ticks)
        {
            for (var i = 0; i < ticks; i++) _planned.Enqueue(new FighterInput(held, FighterButtons.None));
        }
    }
}
