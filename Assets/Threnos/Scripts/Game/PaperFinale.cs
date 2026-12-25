using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// A Thousand Folds: five paper copies strike one after another from all sides, each crumples as the next unfolds, the crumpled
    /// sheets lift off the floor and become one last figure, and out of that one she steps herself.
    /// </summary>
    internal sealed class PaperFinale
    {
        private const int WindUpTicks = 7;
        private const float BallPush = 0.02f;
        private const float OpensApart = 0.75f;
        private const float RustlesBeforeBurst = 20f;
        private const float Tremble = 0.01f;
        private const int FoldScraps = 12;
        private const int StrikeScraps = 8;
        private const int BurstScraps = 34;

        private readonly PaperFigure[] _figures;
        private readonly PaperSheets _sheets;
        private readonly CapturedFinisher _clips;
        private readonly PaperBall[] _balls;
        private Vector3 _target;
        private Vector3 _front;
        private float _radius;
        private int _lastFrame;

        /// <param name="figures">Two that take turns: while one strikes, the other crumples.</param>
        public PaperFinale(PaperFigure[] figures, PaperSheets sheets, CapturedFinisher clips, int strikes)
        {
            _figures = figures;
            _sheets = sheets;
            _clips = clips;
            _balls = new PaperBall[strikes];
            Forget();
        }

        /// <summary>Whether a copy struck on this tick.</summary>
        public bool HasHit { get; private set; }

        public Vector3 Place { get; private set; }

        public void Forget()
        {
            _lastFrame = 0;
            HasHit = false;
            for (var i = 0; i < _balls.Length; i++) _balls[i].Forget();
        }

        /// <param name="chest">Where her own body is.</param>
        public void Tick(FighterState side, float frame, float pace, Vector3 chest, Material shadow)
        {
            HasHit = false;
            if (side.Action != FighterAction.Finisher)
            {
                if (_lastFrame > 0) End();
                return;
            }

            var finisher = side.Data.Finisher;
            if (side.Frame < _lastFrame || _lastFrame == 0) Begin(side);
            if (Passes(side.Frame, PaperPath.GoneFrame - 5)) _sheets.Scatter(chest, Vector3.up, 1f, FoldScraps, 0.15f, 2.2f);
            for (var i = 0; i < finisher.Strikes; i++) ShowCopy(side, i, frame, pace, shadow);
            ShowLast(side, frame, shadow);
            _lastFrame = Mathf.Max(1, side.Frame);
        }

        private void Begin(FighterState side)
        {
            Forget();
            foreach (var figure in _figures)
            {
                // A decoy that still stood there goes with the first touch.
                if (figure.IsShown) _sheets.Scatter(figure.Middle, Vector3.up, 1f, FoldScraps, 0.15f, 2.2f);
                figure.Hide();
            }

            _target = GroundSpace.ToWorld(side.Opponent.Position);
            _front = (GroundSpace.ToWorld(side.Position) - _target).normalized;
            _radius = side.Opponent.Data.Movement.HurtRadius * GroundSpace.MetersPerUnit;
        }

        private void End()
        {
            Forget();
            foreach (var figure in _figures) figure.Hide();
        }

        private void ShowCopy(FighterState side, int index, float frame, float pace, Material shadow)
        {
            var finisher = side.Data.Finisher;
            var hitFrame = finisher.FirstStrike + index * finisher.StrikeGap;
            var since = frame - hitFrame;
            var toBurst = finisher.BurstFrame - frame;
            if (since < -PaperPath.CopyLead || toBurst < PaperPath.GatherBeforeBurst) return;

            var figure = _figures[index % _figures.Length];
            var way = Quaternion.Euler(0f, PaperPath.SideOf(index), 0f) * _front;
            if (since <= PaperPath.CopyStays)
            {
                var strike = _clips.StrikeAt(index);
                var step = Mathf.Floor(since / PaperPath.StrikingStep) * PaperPath.StrikingStep;
                var time = strike.TimeAroundHit(step, WindUpTicks, finisher.StrikeGap);
                var place = new Pose(_target + way * (strike.Reach + _radius), Quaternion.LookRotation(-way, Vector3.up));
                figure.Crumple(figure.Middle, 0f);
                figure.Rip(Vector3.zero);
                figure.Rustle(0f, 0f);
                figure.Show(
                    strike.Clip, time, place,
                    Mathf.SmoothStep(0f, 1f, (since + PaperPath.CopyLead) / PaperPath.OpenTicks), 0f, shadow);
                figure.Upload();
                if (!Passes(side.Frame, hitFrame)) return;

                HasHit = true;
                var box = side.Data.FindMove(strike.MoveId).Hit.Box;
                Place = _target + way * _radius + Vector3.up * ((box.Bottom + box.Top) * 0.5f * GroundSpace.MetersPerUnit);
                _sheets.Scatter(Place, way + Vector3.up * 0.5f, 0.8f, StrikeScraps, 0.13f, 3.4f);
                return;
            }

            if (toBurst > PaperPath.LiftBeforeBurst)
            {
                if (!_balls[index].IsThere) _balls[index].Start(figure.Middle, way * BallPush);
                else _balls[index].Tick(pace);
                _balls[index].Show(figure, _sheets);
                return;
            }

            var spin = Quaternion.Euler(0f, (PaperPath.LiftBeforeBurst - toBurst) * 11f, 0f);
            var to = GroundSpace.ToWorld(side.Position);
            _sheets.Show(
                _sheets.Ball,
                new Pose(
                    PaperPath.Gathering(_balls[index].Place, to, index, finisher.Strikes, toBurst), spin * _balls[index].Turn),
                PaperBall.Size);
        }

        /// <summary>The last figure unfolds out of the ball, stands folded over like she does inside it, trembles, and opens.</summary>
        private void ShowLast(FighterState side, float frame, Material shadow)
        {
            var finisher = side.Data.Finisher;
            var toBurst = finisher.BurstFrame - frame;
            var figure = _figures[0];
            if (toBurst > PaperPath.GatherBeforeBurst) return;

            if (Passes(side.Frame, finisher.BurstFrame))
            {
                var ahead = (_target - GroundSpace.ToWorld(side.Position)).normalized;
                _sheets.Scatter(
                    GroundSpace.ToWorld(side.Position) + Vector3.up * 1.2f, Vector3.up * 1.4f + ahead, 1f, BurstScraps, 0.2f, 5f, 110);
                figure.Hide();
            }

            if (toBurst <= 0f) return;

            var opens = Mathf.Clamp01(1f - toBurst / PaperPath.OutBeforeBurst);
            var place = new Pose(
                GroundSpace.ToWorld(side.Position),
                Quaternion.LookRotation(_target - GroundSpace.ToWorld(side.Position), Vector3.up));
            var shaking = toBurst < RustlesBeforeBurst && opens == 0f;
            figure.Rustle(shaking ? Tremble : 0f, Mathf.Floor(toBurst / PaperPath.WarningStep) * 2.4f);
            figure.Show(_clips.Whole, frame / CombatClock.TicksPerSecond, place, 1f, 0f, shadow);
            figure.Crumple(
                figure.Middle, Mathf.InverseLerp(PaperPath.GatherBeforeBurst - PaperPath.CrumpleTicks, PaperPath.GatherBeforeBurst, toBurst));
            figure.Rip((place.rotation * new Vector3(0.75f, 0.35f, -0.55f)).normalized * (OpensApart * opens * opens));
            figure.Upload();
        }

        /// <summary>Whether this tick is the one that gets there. In slow motion combat waits on some ticks.</summary>
        private bool Passes(int frame, int at) => _lastFrame < at && frame >= at;
    }
}
