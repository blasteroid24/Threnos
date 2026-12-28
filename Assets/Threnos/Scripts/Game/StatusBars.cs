using Threnos.Combat;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The top of the screen: health and power, the player's on the left and the opponent's on the right.</summary>
    internal sealed class StatusBars
    {
        private readonly HealthBar _fighterHealth;
        private readonly HealthBar _opponentHealth;
        private readonly PowerBar _fighterPower;

        /// <summary>Null in practice, because the dummy has no power.</summary>
        private readonly PowerBar _opponentPower;

        public StatusBars(VisualElement root, Fight fight, Texts texts)
        {
            _fighterHealth = new HealthBar(root.Q<FightBar>("fighter-health"), fight.Fighter.Data.Health);
            _opponentHealth = new HealthBar(root.Q<FightBar>("opponent-health"), fight.Opponent.Data.Health);
            _fighterPower = new PowerBar(root.Q<FightBar>("fighter-power"));
            if (!fight.Opponent.IsDummy) _opponentPower = new PowerBar(root.Q<FightBar>("opponent-power"));
            root.Q<Label>("fighter-name").text = texts.NameOf(fight.Fighter.Data).ToUpperInvariant();
            root.Q<Label>("opponent-name").text = texts.NameOf(fight.Opponent.Data).ToUpperInvariant();
        }

        public void Reset(Fight fight)
        {
            _fighterHealth.Reset();
            _opponentHealth.Reset();
            _fighterPower.Reset(fight.Fighter);
            _opponentPower?.Reset(fight.Opponent);
        }

        public void Tick(Fight fight)
        {
            _fighterHealth.Tick();
            _opponentHealth.Tick();
            _fighterPower.Tick(fight, fight.Fighter);
            _opponentPower?.Tick(fight, fight.Opponent);
        }

        public void Show(Fight fight)
        {
            _fighterHealth.Show(fight.Fighter.Health);
            _opponentHealth.Show(fight.Opponent.Health);
        }
    }
}
