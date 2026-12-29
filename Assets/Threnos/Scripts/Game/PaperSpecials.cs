using System.Linq;
using Threnos.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Threnos.Game
{
    /// <summary>
    /// Oriel's paper: the bomb, the blades and the finisher. It only shows what combat did, on combat ticks: one draw for all loose
    /// paper, one for the wind, and in the finisher one for each copy and its shadow.
    /// </summary>
    internal sealed class PaperSpecials : MonoBehaviour
    {
        /// <summary>While a hit freezes the fight, what flies off it nearly hangs in the air.</summary>
        private const float FrozenPace = 0.22f;
        private const float SlowPace = 0.5f;
        private const float RehearsalDistance = 0.6f;

        /// <summary>Before the first round sheets fly into her hands, and out of them again.</summary>
        private const int UnfurlGathers = 11;
        private const int UnfurlSheetsIn = 16;
        private const int UnfurlSheetsOut = 26;

        /// <summary>From the wrist to the middle of what the hand holds, in meters.</summary>
        private const float PalmReach = 0.13f;

        [SerializeField] private PaperFigure _figurePrefab;
        [SerializeField] private Material _sheet;
        [SerializeField] private Material _air;
        [SerializeField] private Transform _leftHand;
        [SerializeField] private Transform _rightHand;
        [SerializeField, Tooltip("At her feet. Each arena gives it its own look.")] private Renderer _shadow;
        [SerializeField] private AnimationClip _stance;
        [SerializeField] private CapturedFinisher _finisher;

        private readonly PaperFigure[] _figures = new PaperFigure[PaperWrap.Groups];
        private Renderer[] _body;
        private PaperSheets _sheets;
        private WindLines _wind;
        private PaperPacket _packet;
        private BombPaper _bomb;
        private PaperBlades _blades;
        private PaperFinale _finale;
        private bool _isVisible = true;

        public bool IsVisible
        {
            set
            {
                _isVisible = value;
                if (!value) HideAll();
            }
        }

        /// <summary>Whether paper and not a limb struck on this tick.</summary>
        public bool StrikesFar => _blades.HasHit || _finale.HasHit;

        /// <summary>Where that was.</summary>
        public Vector3 Place => _finale.HasHit ? _finale.Place : _blades.Place;

        /// <summary>Where the bomb is, or was when it burst.</summary>
        public Vector3 BombPlace => _bomb.Place;

        /// <summary>Whether the target is inside of a packet, where nobody sees it.</summary>
        public bool HoldsTarget => _finale.HoldsTarget;

        internal PaperFigure[] Figures => _figures;
        internal PaperSheets Sheets => _sheets;
        internal WindLines Wind => _wind;
        internal BombPaper Bomb => _bomb;
        internal PaperFinale Finale => _finale;
        internal bool IsGone { get; private set; }

        public void ResetTo()
        {
            HideAll();
            Unfold();
        }

        /// <summary>Gives the body its full shape again. Call before it is posed: everything it measures needs that.</summary>
        public void Unfold()
        {
            transform.localScale = Vector3.one;
            Hide(false);
        }

        /// <summary>Draws everything once, so the first bomb of a fight comes without a pause.</summary>
        public void Rehearse()
        {
            var at = transform.position + transform.forward * RehearsalDistance;
            foreach (var figure in _figures) figure.Show(_stance, 0f, new Pose(at, transform.rotation), 1f, _shadow.sharedMaterial);

            _sheets.Tick(0f);
            _sheets.Show(_sheets.Blade, new Pose(at + Vector3.up, Quaternion.identity), 1f);
            _packet.Show(_sheets, at + Vector3.up, Quaternion.identity, 0.2f, 0.5f, 1f);
            _sheets.Scatter(at, Vector3.up, 1f, 3, 0.1f, 1f);
            _sheets.Upload();
            _wind.Out(at + Vector3.up, 3, 0.5f, 0.05f, 10, 0.5f);
            _wind.Tick(3f);
            _wind.Upload();
        }

        /// <summary>Call once per combat tick, when both bodies have their pose.</summary>
        /// <param name="frame">The frame to show, which in slow motion can lie between two.</param>
        /// <param name="target">The other body, or null for a dummy.</param>
        public void Tick(Fight fight, FighterState side, float frame, FighterBody target)
        {
            if (!_isVisible) return;

            // Only a body with joints can be wrapped where it is.
            if (target != null && target.JointOf(BodyJoint.Hips) == null) target = null;
            var pace = fight.HitStop > 0 ? FrozenPace : fight.IsSlow ? SlowPace : 1f;
            _sheets.Tick(pace);
            _wind.Tick(pace);
            _bomb.Tick(fight, side, frame, pace, Palm(_rightHand), target);
            _blades.Tick(fight, side, frame, (_leftHand.position + _rightHand.position) * 0.5f);
            _finale.Tick(side, frame, pace, transform.position, target, _shadow.sharedMaterial);
            FoldBody(side, frame);
            _sheets.Upload();
            _wind.Upload();
        }

        /// <summary>Call it before <see cref="Tick"/>.</summary>
        /// <param name="tick">Before 0 the sheets are on their way in.</param>
        /// <param name="bursts">Whether they fly out on this tick.</param>
        public void Unfurl(int tick, bool bursts, Vector3 ahead)
        {
            if (!_isVisible) return;

            var hands = (Palm(_leftHand) + Palm(_rightHand)) * 0.5f;
            if (tick == -UnfurlGathers) _sheets.Gather(hands, UnfurlSheetsIn, 0.55f, 0.13f, UnfurlGathers);
            if (!bursts) return;

            _sheets.Scatter(hands, ahead + Vector3.up * 1.2f, 0.9f, UnfurlSheetsOut, 0.15f, 5.2f);
            _wind.Out(hands, 5, 0.6f, 0.03f, 14, 0.6f);
        }

        private void Awake()
        {
            _body = GetComponentsInChildren<Renderer>(true);
            var clips = Enumerable.Range(0, _figures.Length).Select(index => _finisher.StrikeAt(index).Clip).Append(_stance).ToArray();
            for (var i = 0; i < _figures.Length; i++)
            {
                // At the top of the fighter's own scene: she moves on, and it must not. The active scene is the arena's.
                _figures[i] = Instantiate(_figurePrefab);
                SceneManager.MoveGameObjectToScene(_figures[i].gameObject, gameObject.scene);
                _figures[i].Prepare(clips);
            }

            _sheets = new PaperSheets(transform, _sheet);
            _wind = new WindLines(transform, _air);
            _packet = new PaperPacket();
            _bomb = new BombPaper(_sheets, _wind, _packet);
            _blades = new PaperBlades(_sheets);
            _finale = new PaperFinale(_figures, _sheets, _wind, _packet, _finisher, _stance);
        }

        private void OnDisable()
        {
            if (_sheets != null) HideAll();
        }

        private void OnDestroy()
        {
            _sheets?.Dispose();
            _wind?.Dispose();
            foreach (var figure in _figures)
            {
                if (figure == null) continue;
                if (Application.isPlaying) Destroy(figure.gameObject);
                else DestroyImmediate(figure.gameObject);
            }
        }

        private static Vector3 Palm(Transform hand) =>
            hand.position + (hand.position - hand.parent.position).normalized * PalmReach;

        /// <summary>Folds her own body to a line, or away.</summary>
        private void FoldBody(FighterState side, float frame)
        {
            if (side.Action != FighterAction.Finisher) return;

            var open = PaperPath.OpenInFinisher(side.Data.Finisher, frame);
            Hide(PaperPath.IsGone(side.Data.Finisher, frame));
            if (open < 1f)
                transform.localScale = new Vector3(Mathf.Lerp(0.35f, 1f, open), 1f, Mathf.Max(PaperFigure.Thinnest, open));
        }

        private void Hide(bool isGone)
        {
            if (isGone == IsGone) return;

            IsGone = isGone;
            foreach (var part in _body) part.forceRenderingOff = isGone;
        }

        private void HideAll()
        {
            _sheets.Clear();
            _wind.Clear();
            _bomb.Forget();
            _blades.Forget();
            _finale.Forget();
            foreach (var figure in _figures)
                if (figure != null) figure.Hide();
        }
    }
}
