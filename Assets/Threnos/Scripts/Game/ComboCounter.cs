using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// The combo of one side: a number that slams in with each hit and heats up like metal as the combo grows, and the damage
    /// running up under it.
    /// </summary>
    internal sealed class ComboCounter
    {
        private const string ShownClass = "combo--shown";
        private const string WarmClass = "combo--warm";
        private const string HotClass = "combo--hot";
        private const int FewestHits = 2;
        private const int WarmHits = 3;
        private const int HotHits = 6;
        private const int StayTicks = 70;
        private const int SlamTicks = 9;
        private const float SlamSize = 0.45f;
        private const float SlamTurn = -7f;
        private const float ShortestLine = 0.25f;

        /// <summary>The damage covers this part of what is missing on each tick.</summary>
        private const int RunUpShare = 5;

        private readonly VisualElement _root;
        private readonly Label _hits;
        private readonly Label _word;
        private readonly Label _damage;
        private readonly VisualElement _line;
        private readonly Label _best;
        private readonly Label _bestWord;
        private readonly string _oneHit;
        private readonly string _manyHits;
        private readonly string _bestSoFar;
        private readonly string _newBest;
        private int _shownHits;
        private int _shownDamage;
        private int _fullDamage;
        private int _bestDamage;
        private int _bestBefore;
        private int _ticksLeft;
        private int _slamTicksLeft;

        public ComboCounter(VisualElement root, Texts texts)
        {
            _oneHit = texts["fight.hit"];
            _manyHits = texts["fight.hits"];
            _bestSoFar = texts["fight.best"];
            _newBest = texts["fight.new-best"];
            _root = root;
            _hits = root.Q<Label>(className: "combo__hits");
            _word = root.Q<Label>(className: "combo__word");
            _damage = root.Q<Label>(className: "combo__damage");
            _line = root.Q(className: "combo__line");
            // Only the player's side has them, and the style shows them only in practice.
            _best = root.Q<Label>(className: "combo__best-value");
            _bestWord = root.Q<Label>(className: "combo__best-word");
        }

        public void Reset()
        {
            _bestDamage = 0;
            Hide();
        }

        /// <summary>Shows every letter once, for the loading screen. <see cref="Reset"/> takes it away.</summary>
        public void Rehearse()
        {
            _hits.text = "0123456789 " + _newBest;
            _damage.text = "0123456789";
            _root.EnableInClassList(ShownClass, true);
        }

        /// <param name="target">The one who takes the combo.</param>
        /// <param name="countsSingleHits">In practice each hit is worth reading, also one alone.</param>
        public void Tick(FighterState target, bool countsSingleHits)
        {
            if (_slamTicksLeft > 0) _slamTicksLeft--;
            var hits = target.ComboHits;
            if (hits >= (countsSingleHits ? 1 : FewestHits))
            {
                if (hits != _shownHits) ShowHit(hits, target.ComboDamage);
                RunUp();
                _ticksLeft = StayTicks;
                return;
            }

            if (_ticksLeft == 0) return;

            RunUp();
            _ticksLeft--;
            if (_ticksLeft == 0) Hide();
        }

        public void Show()
        {
            if (_ticksLeft == 0) return;

            var slam = _slamTicksLeft / (float)SlamTicks;
            slam *= slam;
            var size = 1f + SlamSize * slam;
            _hits.style.scale = new Scale(new Vector3(size, size, 1f));
            _hits.style.rotate = new Rotate(SlamTurn * slam);
            _line.style.scale = new Scale(new Vector3(Mathf.Lerp(1f, ShortestLine, slam), 1f, 1f));
        }

        private void ShowHit(int hits, int damage)
        {
            // Fewer hits than before: a new combo came while the last one was still on the screen.
            if (hits < _shownHits || _shownHits == 0)
            {
                _shownDamage = 0;
                _bestBefore = _bestDamage;
            }

            _shownHits = hits;
            _fullDamage = damage;
            _slamTicksLeft = SlamTicks;
            _hits.text = NumberText.For(hits);
            _word.text = hits == 1 ? _oneHit : _manyHits;
            _root.EnableInClassList(WarmClass, hits >= WarmHits && hits < HotHits);
            _root.EnableInClassList(HotClass, hits >= HotHits);
            _root.EnableInClassList(ShownClass, true);
            if (_best == null) return;

            _bestDamage = Mathf.Max(_bestDamage, damage);
            _best.text = NumberText.For(_bestDamage);
            _bestWord.text = _bestBefore > 0 && _bestDamage > _bestBefore ? _newBest : _bestSoFar;
        }

        private void RunUp()
        {
            var missing = _fullDamage - _shownDamage;
            if (missing <= 0) return;

            _shownDamage += (missing + RunUpShare - 1) / RunUpShare;
            _damage.text = NumberText.For(_shownDamage);
        }

        private void Hide()
        {
            _shownHits = 0;
            _ticksLeft = 0;
            _slamTicksLeft = 0;
            _root.EnableInClassList(ShownClass, false);
        }
    }
}
