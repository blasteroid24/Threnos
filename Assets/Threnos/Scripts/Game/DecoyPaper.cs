using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Shows the decoy: it unfolds where she stood, stands still, trembles and leans before it moves, repeats her strike in stiff steps,
    /// and crumples or is torn. When and where is combat's.
    /// </summary>
    internal sealed class DecoyPaper
    {
        private const float WarningLean = 7f;
        private const float Tremble = 0.012f;
        private const float TornApart = 0.3f;
        private const float BallLife = 52f;
        private const float BallShrinks = 14f;
        private const int CrumpleScraps = 5;
        private const int TearScraps = 14;
        private const float TickSeconds = 1f / CombatClock.TicksPerSecond;

        private readonly PaperFigure _figure;
        private readonly PaperSheets _sheets;
        private readonly CapturedMove[] _strikes;
        private readonly AnimationClip _stance;
        private PaperBall _ball;

        public DecoyPaper(PaperFigure figure, PaperSheets sheets, CapturedMove[] strikes, AnimationClip stance)
        {
            _figure = figure;
            _sheets = sheets;
            _strikes = strikes;
            _stance = stance;
            _ball.Forget();
        }

        /// <summary>Where its strike lands, in the world.</summary>
        public Vector3 StrikePlace { get; private set; }

        internal PaperFigure Figure => _figure;

        public void Forget()
        {
            _ball.Forget();
            _figure.Hide();
        }

        /// <param name="frame">Her own frame, for the swap.</param>
        public void Tick(Fight fight, FighterState side, float frame, float pace, Material shadow)
        {
            var decoy = side.Decoy;
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var what = fight.Events[i];
                if (what.By != side) continue;

                switch (what.Kind)
                {
                    case CombatEventKind.DecoyFolded:
                        Forget();
                        break;
                    case CombatEventKind.DecoyCrumpled when _figure.IsShown:
                        _ball.Start(_figure.Middle, Vector3.zero);
                        _sheets.Scatter(_figure.Middle, Vector3.up, 1f, CrumpleScraps, 0.12f, 1.4f);
                        break;
                    case CombatEventKind.DecoyTorn when _figure.IsShown:
                        var push = GroundSpace.ToWorld(decoy.Place) - GroundSpace.ToWorld(side.Opponent.Position);
                        push = push.sqrMagnitude > 0f ? push.normalized : _figure.transform.forward;
                        var across = Vector3.Cross(Vector3.up, push) * 0.4f + Vector3.up * 0.25f + push;
                        _ball.Start(_figure.Middle, push * 0.03f, across.normalized * TornApart);
                        _sheets.Scatter(_figure.Middle + Vector3.up * 0.2f, push, 0.8f, TearScraps, 0.17f, 4.2f);
                        break;
                }
            }

            if (decoy.Stands)
            {
                Stand(side, decoy, frame, shadow);
                return;
            }

            if (!_ball.IsThere) return;

            _ball.Tick(pace);
            if (_ball.Age >= BallLife) Forget();
            else _ball.Show(_figure, _sheets, Mathf.Clamp01((BallLife - _ball.Age) / BallShrinks));
        }

        private void Stand(FighterState side, PaperDecoy decoy, float frame, Material shadow)
        {
            var open = Mathf.SmoothStep(0f, 1f, decoy.Clock / (float)PaperPath.OpenTicks);
            if (side.Action == FighterAction.Attack && side.Move.Effect == MoveEffect.Swap)
                open = Mathf.Min(open, PaperPath.OpenInSwap(frame, side.Move.Frames.FirstActiveFrame));

            var way = GroundSpace.ToWorld(decoy.Aim);
            var place = new Pose(GroundSpace.ToWorld(decoy.Place), Quaternion.LookRotation(way, Vector3.up));
            var strike = decoy.IsStriking ? StrikeOf(decoy.Copies) : null;
            if (strike != null)
            {
                var step = PaperPath.StrikeStep(decoy.StrikeFrame, decoy.Copies.Frames.FirstActiveFrame);
                place.position -= way.normalized * StepBack(side, decoy, strike, step);
                Remember(side, decoy, way.normalized);
                _figure.Rustle(0f, 0f);
                _figure.Show(strike.Clip, strike.TimeAt(decoy.Copies.Frames, step), place, open, 0f, shadow);
            }
            else if (decoy.Warns)
            {
                var step = decoy.Clock / PaperPath.WarningStep;
                var warned = 1f - (side.Data.Decoy.Wait - decoy.Clock) / (float)side.Data.Decoy.Warning;
                _figure.Rustle(Tremble, step * 2.4f);
                _figure.Show(_stance, 0f, place, open, WarningLean * (warned + (step % 2 == 0 ? 0.35f : 0f)), shadow);
            }
            else
            {
                var step = decoy.Clock / PaperPath.StandingStep * PaperPath.StandingStep;
                _figure.Rustle(0f, 0f);
                _figure.Show(_stance, step * TickSeconds, place, open, 0f, shadow);
            }

            _figure.Crumple(_figure.Middle, 0f);
            _figure.Rip(Vector3.zero);
            _figure.Upload();
        }

        /// <summary>Like a fighter, it gives way when the target is closer than its limb is long.</summary>
        private static float StepBack(FighterState side, PaperDecoy decoy, CapturedMove strike, int step)
        {
            var body = side.Opponent.Data.Movement;
            var (ahead, aside) = decoy.Place.Locate(side.Opponent.Position, decoy.Aim);
            if (ahead <= 0 || aside > body.HurtRadius + decoy.Copies.Hit.Box.Width) return 0f;

            var frames = decoy.Copies.Frames;
            var gone = step <= frames.FirstActiveFrame ? step / (float)frames.FirstActiveFrame : 1f;
            var past = strike.Reach - (ahead - body.HurtRadius) * GroundSpace.MetersPerUnit;
            return Mathf.Clamp(past, 0f, strike.MostStepBack) * Mathf.SmoothStep(0f, 1f, gone);
        }

        private void Remember(FighterState side, PaperDecoy decoy, Vector3 way)
        {
            var box = decoy.Copies.Hit.Box;
            var target = GroundSpace.ToWorld(side.Opponent.Position) -
                way * (side.Opponent.Data.Movement.HurtRadius * GroundSpace.MetersPerUnit);
            StrikePlace = target + Vector3.up * ((box.Bottom + box.Top) * 0.5f * GroundSpace.MetersPerUnit);
        }

        private CapturedMove StrikeOf(MoveData move)
        {
            foreach (var strike in _strikes)
                if (strike.MoveId == move.Id) return strike;
            return null;
        }
    }
}
