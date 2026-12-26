using System;
using System.Collections.Generic;

namespace Threnos.Combat
{
    /// <summary>
    /// Everything that can change in a match, at one tick, as a row of whole numbers. Make a few and use them again and again: saving
    /// and restoring allocate nothing. Every class of the fight writes and reads itself with the same line of code, so the two
    /// can never disagree. Moves are kept as their place in the fighter's list, so the row is the same on every device.
    /// </summary>
    public sealed class SavedMoment
    {
        /// <summary>A match between two people needs about 220 numbers, one against the computer a bit over 500.</summary>
        private const int FirstRoom = 1024;

        // 64-bit FNV-1a, but over whole numbers instead of bytes.
        private const ulong ChecksumStart = 14695981039346656037;
        private const ulong ChecksumPrime = 1099511628211;

        private int[] _values = new int[FirstRoom];
        private string[] _names;
        private string _path = string.Empty;
        private int _count;
        private int _next;

        /// <param name="withNames">Remembers what each number is, for <see cref="FirstDifference"/>. It allocates memory, so only for tests
        /// and for looking into a fault.</param>
        public SavedMoment(bool withNames = false)
        {
            if (withNames) _names = new string[FirstRoom];
        }

        /// <summary>How many numbers it holds.</summary>
        public int Count => _count;

        internal bool IsRestoring { get; private set; }

        /// <summary>One number for all of it. Any single difference changes it.</summary>
        public ulong ComputeChecksum()
        {
            var checksum = ChecksumStart;
            for (var i = 0; i < _count; i++) checksum = unchecked((checksum ^ (uint)_values[i]) * ChecksumPrime);
            return checksum;
        }

        /// <summary>What differs first between two moments, in words, or null. This one has to be made with names.</summary>
        public string FirstDifference(SavedMoment other)
        {
            if (_names == null) throw new InvalidOperationException("Only a moment made with names can say what differs.");

            for (var i = 0; i < Math.Min(_count, other._count); i++)
            {
                if (_values[i] != other._values[i]) return $"{_names[i]}: {_values[i]} and {other._values[i]}";
            }

            return _count == other._count ? null : $"{_count} and {other._count} numbers";
        }

        internal void BeginSaving()
        {
            IsRestoring = false;
            _count = 0;
        }

        internal void BeginRestoring()
        {
            if (_count == 0) throw new InvalidOperationException("Nothing was saved here yet.");

            IsRestoring = true;
            _next = 0;
        }

        internal void End()
        {
            if (IsRestoring && _next != _count)
                throw new InvalidOperationException("This moment is from a match of another kind.");
        }

        /// <summary>From here on the names start with this part, until <see cref="Leave"/>.</summary>
        internal void Enter(string part)
        {
            if (_names != null) _path += part + ".";
        }

        internal void Leave()
        {
            if (_names != null) _path = _path.Substring(0, _path.LastIndexOf('.', _path.Length - 2) + 1);
        }

        /// <returns>While saving the same value again, while restoring the saved one. So the caller always assigns it.</returns>
        internal int Keep(int value, string name)
        {
            if (IsRestoring)
            {
                if (_next == _count) throw new InvalidOperationException("This moment is from a match of another kind.");
                return _values[_next++];
            }

            if (_count == _values.Length) Array.Resize(ref _values, 2 * _count);
            if (_names != null)
            {
                if (_names.Length < _values.Length) Array.Resize(ref _names, _values.Length);
                _names[_count] = _path + name;
            }

            _values[_count++] = value;
            return value;
        }

        internal bool Keep(bool value, string name) => Keep(value ? 1 : 0, name) != 0;

        internal GroundPosition Keep(GroundPosition value, string name) =>
            new GroundPosition(Keep(value.X, name), Keep(value.Z, name));

        internal void Keep(int[] values, string name)
        {
            for (var i = 0; i < values.Length; i++) values[i] = Keep(values[i], name);
        }

        /// <param name="owner">The fighter who has this move.</param>
        internal MoveData Keep(MoveData move, FighterData owner, string name)
        {
            var number = Keep(IsRestoring ? 0 : owner.NumberOf(move), name);
            return IsRestoring ? owner.MoveNumbered(number) : move;
        }

        internal void Keep(List<MoveData> moves, FighterData owner, string name)
        {
            var count = Keep(moves.Count, name);
            if (IsRestoring) moves.Clear();
            for (var i = 0; i < count; i++)
            {
                var move = Keep(IsRestoring ? null : moves[i], owner, name);
                if (IsRestoring) moves.Add(move);
            }
        }
    }
}
