using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Counts the hits of one side's combo, larger with each one.</summary>
    internal sealed class ComboCounter
    {
        private const string ShownClass = "combo--shown";
        private const int FewestHits = 2;
        private const int StayTicks = 50;
        private const int PopTicks = 8;
        private const float PopSize = 0.45f;
        private const float SizePerHit = 0.07f;
        private const float MostSize = 1.5f;

        private readonly VisualElement _root;
        private readonly Label _hits;
        private readonly Label _damage;
        private int _shownHits;
        private int _ticksLeft;
        private int _popTicksLeft;

        public ComboCounter(VisualElement root)
        {
            _root = root;
            _hits = root.Q<Label>(className: "combo__hits");
            _damage = root.Q<Label>(className: "combo__damage");
        }

        public void Reset()
        {
            _shownHits = 0;
            _ticksLeft = 0;
            _popTicksLeft = 0;
            _root.EnableInClassList(ShownClass, false);
        }

        /// <summary>Shows a long combo once, for the loading screen. <see cref="Reset"/> takes it away.</summary>
        public void Rehearse()
        {
            _hits.text = "0123456789";
            _damage.text = "0123456789";
            _root.EnableInClassList(ShownClass, true);
        }

        /// <param name="target">The one who takes the combo.</param>
        public void Tick(FighterState target)
        {
            if (_popTicksLeft > 0) _popTicksLeft--;
            if (target.ComboHits >= FewestHits)
            {
                if (target.ComboHits != _shownHits)
                {
                    _hits.text = NumberText.For(target.ComboHits);
                    _damage.text = NumberText.For(target.ComboDamage);
                    _popTicksLeft = PopTicks;
                    _root.EnableInClassList(ShownClass, true);
                }

                _shownHits = target.ComboHits;
                _ticksLeft = StayTicks;
                return;
            }

            if (_ticksLeft == 0) return;

            _ticksLeft--;
            if (_ticksLeft == 0) Reset();
        }

        public void Show()
        {
            if (_ticksLeft == 0) return;

            var pop = _popTicksLeft / (float)PopTicks;
            var size = Mathf.Min(MostSize, 1f + SizePerHit * (_shownHits - FewestHits)) * (1f + PopSize * pop * pop);
            _hits.style.scale = new Scale(new Vector3(size, size, 1f));
        }
    }
}
