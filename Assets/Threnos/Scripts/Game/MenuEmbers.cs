using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A few sparks that drift around the fighter in the menu. The fight has none, so hits stay easy to read.</summary>
    internal sealed class MenuEmbers : MonoBehaviour
    {
        [SerializeField] private ParticleSystem _particles;

        private bool _areWanted;

        public Color Color
        {
            set
            {
                var main = _particles.main;
                main.startColor = value;
            }
        }

        /// <summary>The last ones fade out by themselves.</summary>
        public bool AreWanted
        {
            set
            {
                if (value == _areWanted) return;

                _areWanted = value;
                if (value) _particles.Play();
                else _particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }
}
