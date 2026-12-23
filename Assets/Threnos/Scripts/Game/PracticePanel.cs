using Threnos.Combat;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>What the player's hits did, in one quiet place at the edge of the screen. Only in practice.</summary>
    internal sealed class PracticePanel
    {
        private readonly Label _last;
        private readonly Label _combo;
        private readonly Label _best;
        private int _shownLast = -1;
        private int _shownCombo = -1;
        private int _shownBest = -1;
        private int _comboDamage;
        private int _bestDamage;

        public PracticePanel(VisualElement root)
        {
            _last = root.Q<Label>("practice-last");
            _combo = root.Q<Label>("practice-combo");
            _best = root.Q<Label>("practice-best");
        }

        public void Reset()
        {
            _comboDamage = 0;
            _bestDamage = 0;
            Show(_last, ref _shownLast, 0);
            Show(_combo, ref _shownCombo, 0);
            Show(_best, ref _shownBest, 0);
        }

        public void Tick(Fight fight)
        {
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var hit = fight.Events[i];
                if (hit.By == fight.Fighter && hit.Damage > 0) Show(_last, ref _shownLast, hit.Damage);
            }

            // The last combo stays until the next one starts.
            var damage = fight.Opponent.ComboDamage;
            if (damage > 0) _comboDamage = damage;
            if (_comboDamage > _bestDamage) _bestDamage = _comboDamage;
            Show(_combo, ref _shownCombo, _comboDamage);
            Show(_best, ref _shownBest, _bestDamage);
        }

        private static void Show(Label label, ref int shown, int number)
        {
            if (shown == number) return;

            shown = number;
            label.text = NumberText.For(number);
        }
    }
}
