using UnityEngine;

namespace Threnos.Game
{
    /// <summary>One side's health. The bar drops at once; the paler part behind it waits, then follows.</summary>
    internal sealed class HealthBar
    {
        private const float TrailPerTick = 0.6f;
        private const int TrailDelayTicks = 25;

        private readonly FightBar _bar;
        private readonly int _most;
        private int _health;
        private float _trail;
        private int _trailDelay;

        public HealthBar(FightBar bar, int most)
        {
            _bar = bar;
            _most = most;
            Reset();
        }

        public void Reset()
        {
            _health = _most;
            _trail = _most;
            _trailDelay = 0;
            Draw();
        }

        public void Tick()
        {
            if (_trail <= _health) return;
            if (_trailDelay > 0)
            {
                _trailDelay--;
                return;
            }

            _trail = Mathf.Max(_health, _trail - TrailPerTick);
            Draw();
        }

        public void Show(int health)
        {
            if (health == _health) return;

            if (health < _health) _trailDelay = TrailDelayTicks;
            else _trail = health;
            _health = health;
            Draw();
        }

        private void Draw()
        {
            _bar.Value = _health / (float)_most;
            _bar.TrailValue = _trail / _most;
        }
    }
}
