using System;

namespace Threnos.Game
{
    /// <summary>
    /// How a strip of pictures runs under a finger, rolls on and stops on a picture. Places are counted in pictures. A ring has
    /// no end: after the last one comes the first.
    /// </summary>
    internal sealed class StripMotion
    {
        /// <summary>How far a push carries on: the way it would make in this time.</summary>
        private const float RollSeconds = 0.22f;
        private const float MostRoll = 5f;

        /// <summary>In this time about two thirds of the way that is left are gone.</summary>
        private const float SettleSeconds = 0.09f;
        private const float Close = 0.004f;

        /// <summary>How much of the speed of the finger is taken from the last frame alone.</summary>
        private const float Freshness = 0.5f;

        private readonly int _count;
        private readonly bool _isRing;
        private float _target;
        private float _last;
        private float _speed;
        private float _end;

        public StripMotion(int count, bool isRing)
        {
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), "A strip needs a picture.");

            _count = count;
            _isRing = isRing;
            _end = count - 1;
        }

        /// <summary>The picture in its place, with parts of a picture. In a ring it can be any number.</summary>
        public float Position { get; private set; }

        public bool IsHeld { get; private set; }

        public bool IsStill => !IsHeld && Position == _target;

        /// <summary>The picture it stops on.</summary>
        public int Goal => IndexAt(IsHeld ? Position : _target);

        /// <summary>The last place of a strip that is no ring. Nothing moves when everything fits.</summary>
        public float End
        {
            set
            {
                _end = Math.Max(0f, value);
                Position = Limit(Position);
                _target = Limit(_target);
            }
        }

        public void Grab()
        {
            IsHeld = true;
            _last = Position;
            _speed = 0f;
        }

        /// <param name="pictures">How far the finger went, forwards along the strip.</param>
        public void Drag(float pictures)
        {
            if (IsHeld) Position = Limit(Position + pictures);
        }

        public void LetGo()
        {
            if (!IsHeld) return;

            IsHeld = false;
            var roll = Math.Clamp(_speed * RollSeconds, -MostRoll, MostRoll);
            var goal = Limit(Position + roll);
            _target = (float)Math.Round(goal);

            // The end of a row lies between two places, or the last picture would never be whole.
            if (!_isRing && Math.Abs(_end - goal) < Math.Abs(_target - goal)) _target = _end;
            _target = Limit(_target);
        }

        /// <summary>Rolls to a picture, the short way round.</summary>
        public void RollTo(int index)
        {
            IsHeld = false;
            _target = _isRing ? Position + FromMiddle(index) : Limit(index);

            // Whole numbers, or it would never arrive.
            if (_isRing) _target = (float)Math.Round(_target);
        }

        public void Step(int pictures) => RollTo(IndexAt(Goal + pictures));

        public void Jump(int index)
        {
            IsHeld = false;
            Position = _target = Limit(index);
        }

        /// <summary>How far a picture is from the middle of a ring, on the side where it is nearer.</summary>
        public float FromMiddle(int index)
        {
            var away = (index - Position) % _count;
            if (away < -_count * 0.5f) away += _count;
            if (away >= _count * 0.5f) away -= _count;
            return away;
        }

        /// <summary>Call once per rendered frame.</summary>
        public void Advance(float seconds)
        {
            if (seconds <= 0f) return;

            if (IsHeld)
            {
                _speed += ((Position - _last) / seconds - _speed) * Freshness;
                _last = Position;
                return;
            }

            Position += (_target - Position) * (1f - (float)Math.Exp(-seconds / SettleSeconds));
            if (Math.Abs(_target - Position) > Close) return;

            // A ring would count up for ever.
            Position = _target = _isRing ? IndexAt(_target) : _target;
        }

        private int IndexAt(float place)
        {
            var index = (int)Math.Round(place) % _count;
            return index < 0 ? index + _count : index;
        }

        private float Limit(float place) => _isRing ? place : Math.Clamp(place, 0f, _end);
    }
}
