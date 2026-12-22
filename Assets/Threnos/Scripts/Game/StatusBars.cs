using System;
using System.Collections.Generic;
using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The health and power bars at the top center.</summary>
    internal sealed class StatusBars
    {
        private const string ReadyClass = "special--ready";
        private const string RefusedClass = "bar--refused";
        private const int RefusedTicks = 14;
        private const float TrailPerTick = 0.6f;
        private const int TrailDelayTicks = 25;

        private readonly VisualElement _healthFill;
        private readonly VisualElement _healthTrail;
        private readonly VisualElement _powerFill;
        private readonly VisualElement _powerBar;
        private readonly Label _healthValue;
        private readonly Label _powerValue;
        private readonly List<(int Cost, VisualElement Marker)> _specials = new List<(int, VisualElement)>();
        private readonly FighterData _data;

        private int _health = -1;
        private int _power = -1;
        private float _trail;
        private int _trailDelay;
        private int _refusedTicksLeft;

        public StatusBars(VisualElement root, FighterData data, Func<FighterButtons, string> keyFor)
        {
            _data = data;
            _healthFill = root.Q("health-fill");
            _healthTrail = root.Q("health-trail");
            _powerFill = root.Q("power-fill");
            _healthValue = root.Q<Label>("health-value");
            _powerValue = root.Q<Label>("power-value");
            root.Q<Label>("fighter-name").text = data.Name;

            _powerBar = root.Q("power-bar");
            var specials = root.Q("specials");
            foreach (var move in data.Moves)
            {
                if (move.IsSpecial) AddSpecial(specials, move, keyFor(move.Button));
            }
        }

        public void Reset()
        {
            _trail = _data.Health;
            _trailDelay = 0;
            SetWidth(_healthTrail, _trail / _data.Health);
            _refusedTicksLeft = 0;
            _powerBar.RemoveFromClassList(RefusedClass);
        }

        /// <summary>The bar itself drops at once; the paler part behind it waits, then follows.</summary>
        public void Tick(TrainingFight fight)
        {
            ShowRefusals(fight);

            var health = fight.Fighter.Health;
            if (_trail <= health) return;
            if (_trailDelay > 0)
            {
                _trailDelay--;
                return;
            }

            _trail = Mathf.Max(health, _trail - TrailPerTick);
            SetWidth(_healthTrail, _trail / _data.Health);
        }

        public void Show(FighterState fighter)
        {
            if (fighter.Health != _health)
            {
                if (fighter.Health < _health) _trailDelay = TrailDelayTicks;
                _health = fighter.Health;
                _healthValue.text = NumberText.For(_health);
                SetWidth(_healthFill, _health / (float)_data.Health);
            }

            if (fighter.Power == _power) return;

            _power = fighter.Power;
            _powerValue.text = NumberText.For(_power);
            SetWidth(_powerFill, _power / (float)_data.MaxPower);
            foreach (var (cost, marker) in _specials) marker.EnableInClassList(ReadyClass, _power >= cost);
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

        private void AddSpecial(VisualElement specials, MoveData special, string key)
        {
            var position = Length.Percent(100f * special.Cost / _data.MaxPower);

            if (special.Cost < _data.MaxPower)
            {
                var notch = new VisualElement();
                notch.AddToClassList("notch");
                notch.style.left = position;
                _powerBar.Add(notch);
            }

            var marker = new VisualElement();
            marker.AddToClassList("special");
            marker.style.left = position;
            var icon = new VisualElement();
            icon.AddToClassList("special__icon");
            marker.Add(icon);
            var label = new VisualElement();
            label.AddToClassList("special__label");
            var keyName = new Label(key);
            keyName.AddToClassList("special__name");
            keyName.AddToClassList("special__key");
            label.Add(keyName);
            var name = new Label(special.Name);
            name.AddToClassList("special__name");
            label.Add(name);
            marker.Add(label);
            specials.Add(marker);
            _specials.Add((special.Cost, marker));
        }

        private static void SetWidth(VisualElement element, float share) =>
            element.style.width = Length.Percent(share * 100f);
    }
}
