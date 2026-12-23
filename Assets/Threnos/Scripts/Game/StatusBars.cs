using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The top of the screen: the fighter's health and power on the left, the dummy's health on the right.</summary>
    internal sealed class StatusBars
    {
        private const string RefusedClass = "bar--refused";
        private const int RefusedTicks = 14;
        private const float PowerEasePerTick = 0.2f;
        private const float PowerSnap = 0.05f;

        private readonly HealthBar _fighterHealth;
        private readonly HealthBar _dummyHealth;
        private readonly FightBar _powerBar;
        private readonly int _mostPower;

        private float _shownPower;
        private int _refusedTicksLeft;

        public StatusBars(VisualElement root, FighterData data)
        {
            _fighterHealth = new HealthBar(root.Q<FightBar>("fighter-health"), data.Health);
            _dummyHealth = new HealthBar(root.Q<FightBar>("dummy-health"), DummyState.MostHealth);
            _powerBar = root.Q<FightBar>("power-bar");
            _mostPower = data.MaxPower;
            root.Q<Label>("fighter-name").text = data.Name.ToUpperInvariant();
        }

        public void Reset(TrainingFight fight)
        {
            _fighterHealth.Reset();
            _dummyHealth.Reset();
            _refusedTicksLeft = 0;
            _powerBar.RemoveFromClassList(RefusedClass);
            ShowPower(fight.Fighter.Power);
        }

        public void Tick(TrainingFight fight)
        {
            ShowRefusals(fight);
            _fighterHealth.Tick();
            _dummyHealth.Tick();

            // Glides to its new length, so charging looks like a flow and a hit like a surge.
            var power = fight.Fighter.Power;
            if (_shownPower == power) return;
            var next = Mathf.Lerp(_shownPower, power, PowerEasePerTick);
            ShowPower(Mathf.Abs(power - next) < PowerSnap ? power : next);
        }

        public void Show(TrainingFight fight)
        {
            _fighterHealth.Show(fight.Fighter.Health);
            _dummyHealth.Show(fight.Dummy.Health);
        }

        private void ShowPower(float power)
        {
            _shownPower = power;
            _powerBar.Value = power / _mostPower;
        }

        /// <summary>Outlines the power bar for a moment when there was not enough power.</summary>
        private void ShowRefusals(TrainingFight fight)
        {
            if (_refusedTicksLeft > 0)
            {
                _refusedTicksLeft--;
                if (_refusedTicksLeft == 0) _powerBar.RemoveFromClassList(RefusedClass);
            }

            for (var i = 0; i < fight.Events.Count; i++)
            {
                if (fight.Events[i].Kind != CombatEventKind.SpecialRefused) continue;

                _refusedTicksLeft = RefusedTicks;
                _powerBar.AddToClassList(RefusedClass);
            }
        }
    }
}
