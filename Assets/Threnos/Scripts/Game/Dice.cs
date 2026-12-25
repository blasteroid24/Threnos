using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A small generator for effects only, so they look the same in every run and disturb no other dice.</summary>
    internal sealed class Dice
    {
        private uint _state;

        public Dice(uint seed) => _state = seed;

        /// <summary>From 0 up to 1.</summary>
        public float Roll()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (_state & 0xFFFF) / 65536f;
        }

        public float Between(float least, float most) => Mathf.Lerp(least, most, Roll());

        /// <summary>Somewhere in a cube that reaches 1 to each side.</summary>
        public Vector3 Aside() => new Vector3(Roll() * 2f - 1f, Roll() * 2f - 1f, Roll() * 2f - 1f);
    }
}
