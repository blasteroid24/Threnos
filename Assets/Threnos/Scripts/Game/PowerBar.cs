using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>One side's power.</summary>
    internal sealed class PowerBar
    {
        private const string RefusedClass = "bar--refused";
        private const int RefusedTicks = 14;
        private const float EasePerTick = 0.2f;
        private const float Snap = 0.05f;

        private readonly FightBar _bar;
        private float _shown;
        private int _refusedTicksLeft;

        public PowerBar(FightBar bar)
        {
            _bar = bar;
        }

        public void Reset(FighterState side)
        {
            _refusedTicksLeft = 0;
            _bar.RemoveFromClassList(RefusedClass);
            Show(side, side.Power);
        }

        public void Tick(Fight fight, FighterState side)
        {
            ShowRefusals(fight, side);

            // Glides to its new length, so charging looks like a flow and a hit like a surge.
            if (_shown == side.Power) return;
            var next = Mathf.Lerp(_shown, side.Power, EasePerTick);
            Show(side, Mathf.Abs(side.Power - next) < Snap ? side.Power : next);
        }

        private void Show(FighterState side, float power)
        {
            _shown = power;
            _bar.Value = power / side.Data.MaxPower;
        }

        /// <summary>Outlines the bar for a moment when there was not enough power.</summary>
        private void ShowRefusals(Fight fight, FighterState side)
        {
            if (_refusedTicksLeft > 0)
            {
                _refusedTicksLeft--;
                if (_refusedTicksLeft == 0) _bar.RemoveFromClassList(RefusedClass);
            }

            for (var i = 0; i < fight.Events.Count; i++)
            {
                var combatEvent = fight.Events[i];
                if (combatEvent.Kind != CombatEventKind.SpecialRefused || combatEvent.By != side) continue;

                _refusedTicksLeft = RefusedTicks;
                _bar.AddToClassList(RefusedClass);
            }
        }
    }
}
