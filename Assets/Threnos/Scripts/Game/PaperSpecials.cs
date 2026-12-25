using System.Linq;
using Threnos.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Threnos.Game
{
    /// <summary>
    /// Oriel's paper: the decoy, trading places with it, the blades and the finisher. It only shows what combat did, on combat ticks:
    /// two draws, and one more for each figure's shadow. At most two figures are there at once.
    /// </summary>
    internal sealed class PaperSpecials : MonoBehaviour
    {
        /// <summary>While a hit freezes the fight, what flies off it nearly hangs in the air.</summary>
        private const float FrozenPace = 0.22f;
        private const float SlowPace = 0.5f;
        private const int FigureCount = 2;
        private const int MostCopies = 5;
        private const float RehearsalDistance = 0.6f;

        [SerializeField] private PaperFigure _figurePrefab;
        [SerializeField] private Material _sheet;
        [SerializeField] private Transform _hips;
        [SerializeField] private Transform _leftHand;
        [SerializeField] private Transform _rightHand;
        [SerializeField, Tooltip("At her feet. Each arena gives it its own look.")] private Renderer _shadow;
        [SerializeField] private AnimationClip _stance;
        [SerializeField, Tooltip("Every strike the decoy can repeat.")] private CapturedMove[] _strikes;
        [SerializeField] private CapturedFinisher _finisher;

        private readonly PaperFigure[] _figures = new PaperFigure[FigureCount];
        private Renderer[] _body;
        private PaperSheets _sheets;
        private DecoyPaper _decoy;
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

        /// <summary>Where the decoy's own strike lands.</summary>
        public Vector3 DecoyPlace => _decoy.StrikePlace;

        internal PaperFigure[] Figures => _figures;
        internal PaperSheets Sheets => _sheets;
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

        /// <summary>Draws everything once, so the first decoy of a fight comes without a pause.</summary>
        public void Rehearse()
        {
            var at = transform.position + transform.forward * RehearsalDistance;
            foreach (var figure in _figures)
            {
                figure.Show(_stance, 0f, new Pose(at, transform.rotation), 1f, 0f, _shadow.sharedMaterial);
                figure.Upload();
            }

            _sheets.Tick(0f);
            _sheets.Show(_sheets.Blade, new Pose(at + Vector3.up, Quaternion.identity), 1f);
            _sheets.Scatter(at, Vector3.up, 1f, 3, 0.1f, 1f);
            _sheets.Upload();
        }

        /// <summary>Call once per combat tick, when the body has its pose.</summary>
        /// <param name="frame">The frame to show, which in slow motion can lie between two.</param>
        public void Tick(Fight fight, FighterState side, float frame)
        {
            if (!_isVisible) return;

            var pace = fight.HitStop > 0 ? FrozenPace : fight.IsSlow ? SlowPace : 1f;
            var shadow = _shadow.sharedMaterial;
            _sheets.Tick(pace);
            if (side.Action != FighterAction.Finisher) _decoy.Tick(fight, side, frame, pace, shadow);
            _blades.Tick(fight, side, frame, (_leftHand.position + _rightHand.position) * 0.5f);
            _finale.Tick(side, frame, pace, _hips.position, shadow);
            FoldBody(side, frame);
            _sheets.Upload();
        }

        private void Awake()
        {
            _body = GetComponentsInChildren<Renderer>(true);
            var clips = _strikes.Select(strike => strike.Clip).Append(_stance).Append(_finisher.Whole)
                .Concat(Enumerable.Range(0, _strikes.Length).Select(index => _finisher.StrikeAt(index).Clip)).ToArray();
            for (var i = 0; i < FigureCount; i++)
            {
                // At the top of the fighter's own scene: she moves on, and it must not. The active scene is the arena's.
                _figures[i] = Instantiate(_figurePrefab);
                SceneManager.MoveGameObjectToScene(_figures[i].gameObject, gameObject.scene);
                _figures[i].Prepare(clips);
            }

            _sheets = new PaperSheets(transform, _sheet);
            _decoy = new DecoyPaper(_figures[0], _sheets, _strikes, _stance);
            _blades = new PaperBlades(_sheets);
            _finale = new PaperFinale(_figures, _sheets, _finisher, MostCopies);
        }

        private void OnDisable()
        {
            if (_sheets != null) HideAll();
        }

        private void OnDestroy()
        {
            _sheets?.Dispose();
            foreach (var figure in _figures)
            {
                if (figure == null) continue;
                if (Application.isPlaying) Destroy(figure.gameObject);
                else DestroyImmediate(figure.gameObject);
            }
        }

        /// <summary>Folds her own body to a line, or away.</summary>
        private void FoldBody(FighterState side, float frame)
        {
            var open = 1f;
            if (side.Action == FighterAction.Finisher)
            {
                open = PaperPath.OpenInFinisher(side.Data.Finisher, frame);
                Hide(PaperPath.IsGone(side.Data.Finisher, frame));
            }
            else if (side.Action == FighterAction.Attack && side.Move.Effect == MoveEffect.Swap)
            {
                open = PaperPath.OpenInSwap(frame, side.Move.Frames.FirstActiveFrame);
            }

            if (open < 1f) transform.localScale = new Vector3(1f, 1f, Mathf.Max(PaperFigure.Thinnest, open));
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
            _decoy.Forget();
            _blades.Forget();
            _finale.Forget();
            foreach (var figure in _figures)
                if (figure != null) figure.Hide();
        }
    }
}
