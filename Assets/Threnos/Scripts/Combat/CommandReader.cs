using System.Linq;

namespace Threnos.Combat
{
    /// <summary>
    /// Watches one fighter's presses for the rows that start a special, like forward, Light, forward, Light. Each direction
    /// has to be pressed anew: holding it through the whole row does not count, so plain combos never turn into a special.
    /// </summary>
    internal sealed class CommandReader
    {
        /// <summary>The longest pause between two presses of a row. A held direction does not count as a pause.</summary>
        public const int LongestGap = 20;

        private readonly MoveData[] _moves;
        private readonly int[] _done;
        private readonly int[] _gap;
        private FighterButtons _held;

        public CommandReader(FighterData data)
        {
            _moves = data.Moves.Where(move => move.Command.Count > 0).ToArray();
            _done = new int[_moves.Length];
            _gap = new int[_moves.Length];
        }

        /// <param name="input">This tick's input. A direction counts as pressed before an attack on the same tick.</param>
        /// <param name="attack">The attack pressed on this tick, or none.</param>
        /// <returns>The move whose row is now complete, or null.</returns>
        public MoveData Read(in FighterInput input, FighterButtons attack)
        {
            // A stick only says where it is held, so a press is also a direction that was not held before.
            var directions = ((input.Held & ~_held) | input.Pressed) & FighterButtons.Directions;
            _held = input.Held & FighterButtons.Directions;

            MoveData complete = null;
            for (var i = 0; i < _moves.Length; i++)
            {
                if (Follow(i, directions, attack)) complete = _moves[i];
            }

            return complete;
        }

        public void Age()
        {
            for (var i = 0; i < _moves.Length; i++)
            {
                _gap[i]++;
                if (_gap[i] > LongestGap) _done[i] = 0;
            }
        }

        public void Clear()
        {
            _held = FighterButtons.None;
            for (var i = 0; i < _moves.Length; i++) _done[i] = 0;
        }

        /// <summary>Forgets the rows so far, except that a new one may begin with this direction.</summary>
        public void StartAgain(FighterButtons direction)
        {
            for (var i = 0; i < _moves.Length; i++)
            {
                _done[i] = 0;
                if ((direction & _moves[i].Command[0]) != 0) Step(i);
            }
        }

        public void SaveOrRestore(SavedMoment moment)
        {
            _held = (FighterButtons)moment.Keep((int)_held, nameof(_held));
            moment.Keep(_done, nameof(_done));
            moment.Keep(_gap, nameof(_gap));
        }

        private bool Follow(int i, FighterButtons directions, FighterButtons attack)
        {
            var row = _moves[i].Command;
            if (_done[i] > 0 && ((_held | directions) & row[_done[i] - 1]) != 0) _gap[i] = 0;
            if ((directions & row[_done[i]]) != 0) Step(i);
            if (attack == FighterButtons.None) return false;

            // Another direction on the way is only a thumb passing by, but another attack is another plan.
            if (attack != row[_done[i]])
            {
                _done[i] = 0;
                return false;
            }

            Step(i);
            if (_done[i] < row.Count) return false;

            _done[i] = 0;
            return true;
        }

        private void Step(int i)
        {
            _done[i]++;
            _gap[i] = 0;
        }
    }
}
