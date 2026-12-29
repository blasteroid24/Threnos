using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The electricity on Isolde: small arcs between the plates, now and then while standing, all the time during a special,
    /// and the specials themselves (<see cref="ElectricSpecials"/>). Lines, rings and cracks are one draw each. It only shows
    /// what combat did, on combat ticks. What a hit throws off is in <see cref="HitEffects"/>.
    /// </summary>
    internal sealed class PlateArcs : MonoBehaviour
    {
        private const int TicksBetween = 34;
        private const int TicksBetweenInAttack = 12;
        private const int TicksBetweenInSpecial = 4;
        private const int Life = 12;
        private const float Width = 0.02f;
        private const float SpecialWidth = 0.032f;

        /// <summary>In meters. Plates that are farther apart are not on the leg now, and a line between them would cross the picture.</summary>
        private const float LongestJump = 0.6f;

        /// <summary>What goes off when she tears her arms apart before the first round.</summary>
        private const int DischargeLife = 22;
        private const int DischargeArcs = 3;
        private const float DischargeWidth = 0.034f;
        private const float DischargeRing = 1.25f;
        private const float FarthestArc = 1.1f;

        /// <summary>The lightning of the finisher with everything around it.</summary>
        private const int Lines = 64;

        [SerializeField] private MagnetPlates _plates;
        [SerializeField] private Material _arc;
        [SerializeField, Tooltip("Cracks in the floor, with light in them.")] private Material _crack;
        [SerializeField] private Color _color = new Color(0.1f, 0.32f, 1f);

        private Arcs _arcs;
        private ArcRings _rings;
        private FloorCracks _cracks;
        private ElectricSpecials _specials;
        private int _wait;
        private bool _isVisible = true;

        /// <summary>The player's own choice: 0 leaves only a faint light, 1 is all of it.</summary>
        public float FlashShare { private get; set; } = 1f;

        public bool IsVisible
        {
            set
            {
                _isVisible = value;
                if (!value) HideAll();
            }
        }

        /// <summary>Whether the current move strikes where the magnets are, and not with a fist or foot.</summary>
        public bool StrikesFar => _specials.StrikesFar;

        /// <summary>Where that is.</summary>
        public Vector3 Place => _specials.Place;

        internal int Count => _arcs.Count;

        /// <summary>How far the farthest plate is on its way out, 0 to 1.</summary>
        internal float MostOut => _specials.MostOut;

        public void Forget()
        {
            HideAll();
            _specials.Forget();
            _wait = TicksBetween;
        }

        /// <summary>Strikes once, so the first arc of a fight comes without a pause.</summary>
        public void Rehearse()
        {
            Jump(true, Width);
            _rings.Spread(transform.position, Width, 1f, Width, Life);
            _cracks.Open(transform.position, 1f, Life);
            Upload(1f);
        }

        /// <summary>From both fists into the plates, and away over the floor.</summary>
        public void Discharge(Vector3 leftHand, Vector3 rightHand)
        {
            if (!_isVisible) return;

            for (var i = 0; i < DischargeArcs; i++)
            {
                StrikeInto(leftHand, true, i);
                StrikeInto(rightHand, false, i);
            }

            var floor = transform.position;
            _rings.Spread(floor, 0.2f, DischargeRing, DischargeWidth, DischargeLife);
            _wait = 1;
        }

        private void StrikeInto(Vector3 hand, bool left, int index)
        {
            var plate = _plates.EdgeOf(left, index % _plates.PerLeg, _arcs.Roll());
            if (Vector3.Distance(hand, plate) < FarthestArc) _arcs.Strike(hand, plate, DischargeWidth, DischargeLife, _color);
        }

        /// <summary>Call once per combat tick, after the plates have their places.</summary>
        /// <param name="frame">The frame to show, which in slow motion can lie between two.</param>
        /// <param name="body">The middle of the opponent's body, if it is known.</param>
        public void Tick(Fight fight, FighterState side, float frame, Vector3? body)
        {
            if (!_isVisible) return;

            var pace = fight.IsSlow ? 0.5f : 1f;
            _arcs.Tick();
            _rings.Tick();
            _cracks.Tick(pace);
            _specials.Tick(fight, side, frame, body);
            var isSpecial = side.Action == FighterAction.Finisher ||
                side.Action == FighterAction.Attack && side.Move.IsSpecial;
            var most = isSpecial ? TicksBetweenInSpecial
                : side.Action == FighterAction.Attack ? TicksBetweenInAttack : TicksBetween;
            _wait = Mathf.Min(_wait, most) - 1;
            if (_wait <= 0 && !_specials.IsSilent)
            {
                Jump(_arcs.Roll() < 0.5f, isSpecial ? SpecialWidth : Width);
                _wait = most;
            }

            Upload(HitEffects.LightLeft(FlashShare));
        }

        private void Upload(float strength)
        {
            _arcs.Upload(strength);
            _rings.Upload(strength);
            _cracks.Upload(strength);
        }

        private void HideAll()
        {
            _arcs.Clear();
            _rings.Clear();
            _cracks.Clear();
        }

        private void Awake()
        {
            _arcs = new Arcs(transform, _arc, Lines);
            _rings = new ArcRings(transform, _arc, _color);
            _cracks = new FloorCracks(transform, _crack);
            _specials = new ElectricSpecials(_plates, _arcs, _rings, _cracks, _color);
        }

        private void OnDestroy()
        {
            _arcs?.Dispose();
            _rings?.Dispose();
            _cracks?.Dispose();
        }

        /// <summary>From one plate to the next around the shin.</summary>
        private void Jump(bool left, float width)
        {
            var from = (int)(_arcs.Roll() * _plates.PerLeg);
            var to = (from + 1) % _plates.PerLeg;
            var start = _plates.EdgeOf(left, from, _arcs.Roll());
            var end = _plates.EdgeOf(left, to, _arcs.Roll());
            if (Vector3.Distance(start, end) < LongestJump) _arcs.Strike(start, end, width, Life, _color);
        }
    }
}
