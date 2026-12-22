using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Shows the dummy: always the same pose, with a short flash when it is hit.</summary>
    internal sealed class DummyView : MonoBehaviour
    {
        private const int FlashTicks = 5;

        [SerializeField] private PlaceholderBody _body;
        [SerializeField] private Renderer[] _renderers;
        [SerializeField] private Material _normal;
        [SerializeField] private Material _flash;

        private int _flashLeft;

        public void ResetTo(TrainingFight fight)
        {
            transform.position = GroundSpace.ToWorld(fight.Dummy.Position);
            _body.Apply(PlaceholderPoses.DummyStand);
            _flashLeft = 0;
            Use(_normal);
        }

        public void ShowTick(TrainingFight fight)
        {
            if (_flashLeft > 0)
            {
                _flashLeft--;
                if (_flashLeft == 0) Use(_normal);
            }

            for (var i = 0; i < fight.Events.Count; i++)
            {
                var combatEvent = fight.Events[i];
                if (combatEvent.Damage == 0) continue;

                _flashLeft = FlashTicks;
                Use(_flash);
            }
        }

        private void Use(Material material)
        {
            foreach (var part in _renderers) part.sharedMaterial = material;
        }
    }
}
