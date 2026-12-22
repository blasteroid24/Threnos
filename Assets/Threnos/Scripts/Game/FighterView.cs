using System.Linq;
using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Shows a fighter's combat state on its body. It moves on combat ticks, never on time,
    /// so slow motion and single steps show exactly what the fight is doing.</summary>
    internal sealed class FighterView : MonoBehaviour
    {
        private const float SettlePerTick = 0.3f;
        private const float WindUpShare = 0.68f;
        private const float FollowThrough = 0.1f;
        private const float HoldShare = 0.22f;
        private const float StrideLength = 0.42f;
        private const float StrideSwing = 0.17f;
        private const float StrideLift = 0.09f;
        private const float BreathTicks = 110f;

        private const float MostDashLean = 20f;
        private const int TicksPerAfterimage = 2;
        private const int PassAfterimages = 4;
        private const int TurnBackTicks = 24;

        private const int CaptureEaseShare = 2;
        private const int CaptureFadeOutTicks = 9;
        private const float ReturnShare = 0.5f;

        [SerializeField] private FighterBody _body;
        [SerializeField, Tooltip("Optional.")] private PowerSeams _seams;
        [SerializeField, Tooltip("Moves with real animation. The others use poses.")] private CapturedMove[] _captured;
        [SerializeField, Tooltip("Optional. Without it, standing and walking use poses.")] private Footwork _footwork;
        [SerializeField, Tooltip("Optional. Without it, the finisher uses poses.")]
        private CapturedFinisher _finisher;
        [SerializeField, Tooltip("Optional.")] private Afterimages _afterimages;

        private PlaceholderPose _pose = PlaceholderPoses.Stance;
        private PlaceholderPose _poseBeforeMove = PlaceholderPoses.Stance;
        private MoveData _move;
        private int _lastFrame;
        private bool _moveStarts;
        private float _stride;
        private int _breath;
        private StrikeLimb _limb;
        private FootworkPlayer _feet;
        private FinisherPlayer _finale;

        /// <summary>The fist, foot, elbow or knee of the current strike.</summary>
        public Vector3 StrikePoint => _body.PointOf(_limb);

        public void ResetTo(TrainingFight fight)
        {
            _pose = PlaceholderPoses.Stance;
            _move = null;
            _lastFrame = 0;
            _stride = 0f;
            Place(fight);
            if (_afterimages != null) _afterimages.Clear();
            if (_feet != null) _body.Apply(_pose, _feet.Settle(), SurfaceOf(fight));
            else _body.Apply(_pose);
            ShowPower(fight);
        }

        public void ShowTick(TrainingFight fight)
        {
            var before = transform.position;
            var action = fight.Fighter.Action;

            if (action == FighterAction.Finisher)
            {
                ShowFinisher(fight);
            }
            else
            {
                Place(fight);
                if (action == FighterAction.Attack) ShowMove(fight);
                else ShowStance(action, Vector3.Distance(before, transform.position));
            }

            ShowBody(fight, Vector3.Distance(before, transform.position));
            ShowAfterimages(fight, before);
            ShowPower(fight);
        }

        private void Awake()
        {
            if (_footwork != null) _feet = new FootworkPlayer(_footwork);
            if (_finisher != null) _finale = new FinisherPlayer(_finisher);

            var clips = _captured.Select(captured => captured.Clip);
            if (_footwork != null) clips = clips.Concat(_footwork.Clips);
            if (_finisher != null) clips = clips.Concat(_finisher.Clips);
            _body.Prepare(clips);
        }

        private void ShowBody(TrainingFight fight, float moved)
        {
            var action = fight.Fighter.Action;
            var attacks = action == FighterAction.Attack || action == FighterAction.Finisher;
            if (!attacks && _feet != null)
            {
                _body.Apply(_pose, _feet.Tick(fight.Fighter, moved), SurfaceOf(fight));
                return;
            }

            var rest = _feet != null ? _feet.Settle() : default;
            var captured = CapturedFor(fight.Fighter.Move.Id);
            if (action == FighterAction.Finisher)
            {
                if (captured != null && _finale != null)
                    _body.Apply(_pose, _finale.Tick(
                        captured, fight.Fighter.Data.Finisher, fight.Fighter.Frame, rest, SurfaceOnScreen(fight)));
                else _body.Apply(_pose);
                return;
            }

            _finale?.Stop();
            if (captured != null) _body.Apply(_pose, FrameOf(captured, rest, fight));
            else _body.Apply(_pose);
        }

        private CapturedMove CapturedFor(string moveId)
        {
            foreach (var captured in _captured)
                if (captured.MoveId == moveId) return captured;
            return null;
        }

        private CapturedFrame FrameOf(CapturedMove captured, in ClipMoment rest, TrainingFight fight)
        {
            var frames = fight.Fighter.Move.Frames;
            var frame = fight.Fighter.Frame;
            var time = captured.TimeAt(frames, frame);
            var step = frame > 1 ? time - captured.TimeAt(frames, frame - 1) : time;
            var fadeOut = Mathf.SmoothStep(0f, 1f, (frames.Total - frame) / (float)CaptureFadeOutTicks);

            var surface = SurfaceOf(fight);
            // Setting off marks works from anywhere, so nothing has to touch the target.
            var stepIn = fight.Fighter.Move.Effect == MoveEffect.Detonate
                ? 0f
                : Mathf.Max(0f, fight.Fighter.Move.Hit.Box.Reach * GroundSpace.MetersPerUnit - captured.Reach);
            var stepBack = Mathf.Clamp(captured.Reach - surface, -stepIn, captured.MostStepBack);
            var gone = frame <= frames.FirstActiveFrame
                ? frame / (float)frames.FirstActiveFrame
                // Stays there until the limb is folded away, then returns.
                : Mathf.Min(1f, (frames.Total - frame) / (frames.Recovery * ReturnShare));
            return new CapturedFrame(
                new ClipMoment(captured.Clip, time, step, frames.FirstActiveFrame / CaptureEaseShare),
                rest, _moveStarts, fadeOut,
                stepBack * Mathf.SmoothStep(0f, 1f, gone), surface);
        }

        private static float SurfaceOf(TrainingFight fight) =>
            (fight.Distance - DummyState.BodyRadius) * GroundSpace.MetersPerUnit;

        /// <summary>Like <see cref="SurfaceOf"/>, but from where the finisher shows the fighter.</summary>
        private float SurfaceOnScreen(TrainingFight fight) =>
            Vector3.Distance(transform.position, GroundSpace.ToWorld(fight.Dummy.Position))
            - DummyState.BodyRadius * GroundSpace.MetersPerUnit;

        private void ShowPower(TrainingFight fight)
        {
            if (_seams != null) _seams.Show(fight.Fighter.Power / (float)fight.Fighter.Data.MaxPower);
        }

        private void Place(TrainingFight fight)
        {
            var position = GroundSpace.ToWorld(fight.Fighter.Position);
            var dummy = GroundSpace.ToWorld(fight.Dummy.Position);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(dummy - position, Vector3.up));
        }

        private void ShowMove(TrainingFight fight)
        {
            var fighter = fight.Fighter;
            _moveStarts = fighter.Move != _move || fighter.Frame < _lastFrame;
            if (_moveStarts) _poseBeforeMove = _pose;
            _move = fighter.Move;
            _lastFrame = fighter.Frame;

            var poses = PlaceholderPoses.StrikeFor(_move.Id);
            _limb = poses.Limb;
            var strike = StopAtSurface(poses.Strike, fight.Distance - DummyState.BodyRadius);
            var frames = _move.Frames;

            switch (frames.PhaseAt(fighter.Frame))
            {
                case MovePhase.Startup:
                    _pose = SwingPose(
                        _poseBeforeMove, poses.WindUp, strike, fighter.Frame / (float)frames.FirstActiveFrame);
                    break;
                case MovePhase.Active:
                    _pose = strike;
                    break;
                default:
                    // The body carries on a little past the hit and hangs there before it returns. That pause is
                    // what makes a strike look heavy.
                    var recovery = (fighter.Frame - frames.Startup - frames.Active) / (float)frames.Recovery;
                    var past = StopAtSurface(
                        PlaceholderPose.Blend(poses.WindUp, strike, 1f + FollowThrough),
                        fight.Distance - DummyState.BodyRadius);
                    var rest = PlaceholderPoses.Stance;
                    rest.Turn = poses.EndTurn;
                    _pose = recovery < HoldShare
                        ? PlaceholderPose.Blend(strike, past, recovery / HoldShare)
                        : PlaceholderPose.Blend(
                            past, rest, Mathf.SmoothStep(0f, 1f, (recovery - HoldShare) / (1f - HoldShare)));
                    break;
            }
        }

        /// <summary>A slow gather, then a snap that covers most of its distance in the last frames.</summary>
        private static PlaceholderPose SwingPose(
            in PlaceholderPose from, in PlaceholderPose windUp, in PlaceholderPose strike, float progress)
        {
            if (progress < WindUpShare)
                return PlaceholderPose.Blend(from, windUp, Mathf.SmoothStep(0f, 1f, progress / WindUpShare));

            var snap = (progress - WindUpShare) / (1f - WindUpShare);
            return PlaceholderPose.Blend(windUp, strike, snap * snap * snap);
        }

        private void ShowFinisher(TrainingFight fight)
        {
            _move = null;
            _lastFrame = 0;
            var frame = fight.Fighter.Frame;
            var finisher = fight.Fighter.Data.Finisher;

            PlaceForFinisher(fight, frame);

            if (frame <= finisher.LastStrike + finisher.StrikeGap)
            {
                // Each strike belongs to the ticks just before it, and is held until the next dash.
                var toFirst = frame + FinisherPath.DashLeadTicks - finisher.FirstStrike;
                if (toFirst < 0) return;

                var strike = Mathf.Min(toFirst / finisher.StrikeGap, finisher.Strikes - 1);
                var poses = PlaceholderPoses.FinisherStrike(strike);
                _limb = poses.Limb;
                var toStrike = finisher.FirstStrike + strike * finisher.StrikeGap - frame;
                var gap = Mathf.RoundToInt(SurfaceOnScreen(fight) / GroundSpace.MetersPerUnit);
                _pose = SwingPose(
                    poses.WindUp, poses.WindUp, StopAtSurface(poses.Strike, gap),
                    1f - Mathf.Clamp01(toStrike / (float)FinisherPlayer.WindUpTicks));
                return;
            }

            var back = PlaceholderPoses.Stance;
            back.Turn = 360f;
            var turn = Mathf.InverseLerp(finisher.Total - TurnBackTicks, finisher.Total, frame);
            _pose = PlaceholderPose.Blend(PlaceholderPoses.Listening, back, Mathf.SmoothStep(0f, 1f, turn));
        }

        /// <summary>Moves the fighter around the target, leaning into each dash.</summary>
        private void PlaceForFinisher(TrainingFight fight, int frame)
        {
            var finisher = fight.Fighter.Data.Finisher;
            var target = GroundSpace.ToWorld(fight.Dummy.Position);
            var away = GroundSpace.ToWorld(fight.Fighter.Position) - target;
            var (angle, radius) = FinisherPath.At(finisher, frame, away.magnitude);
            var position = target + Quaternion.Euler(0f, angle, 0f) * away.normalized * radius;

            var facing = Quaternion.LookRotation(target - position, Vector3.up);
            var progress = FinisherPath.DashProgress(finisher, frame);
            if (progress > 0f)
            {
                var tilt = MostDashLean * Mathf.Sin(progress * Mathf.PI);
                var across = Vector3.Cross(Vector3.up, position - transform.position);
                facing = Quaternion.AngleAxis(tilt, across) * facing;
            }

            transform.SetPositionAndRotation(position, facing);
        }

        /// <summary>Leaves copies of the body in a finisher's dashes and in a move that passes the target.</summary>
        private void ShowAfterimages(TrainingFight fight, Vector3 before)
        {
            if (_afterimages == null) return;

            _afterimages.Tick();
            var fighter = fight.Fighter;
            if (fighter.Action == FighterAction.Finisher)
            {
                var progress = FinisherPath.DashProgress(fighter.Data.Finisher, fighter.Frame);
                if (progress > 0f && progress < 1f && fighter.Frame % TicksPerAfterimage == 0) _afterimages.Leave();
                return;
            }

            for (var i = 0; i < fight.Events.Count; i++)
            {
                var hit = fight.Events[i];
                if (hit.Kind == CombatEventKind.HitLanded && hit.Move.Effect == MoveEffect.PassThrough)
                    _afterimages.LeaveAlong(before, transform.position, PassAfterimages);
            }
        }

        private void ShowStance(FighterAction action, float moved)
        {
            _move = null;
            _lastFrame = 0;
            _pose.Turn = 0f;

            var target = action == FighterAction.Guard ? PlaceholderPoses.Guard : PlaceholderPoses.Stance;
            if (moved > 0f)
            {
                var direction = action == FighterAction.WalkBack ? -1f : 1f;
                _stride += direction * moved / StrideLength * Mathf.PI;
                Swing(ref target.LeftFoot, _stride);
                Swing(ref target.RightFoot, _stride + Mathf.PI);
            }

            _breath++;
            target.Hips.y += 0.008f * Mathf.Sin(_breath / BreathTicks * 2f * Mathf.PI);
            _pose = PlaceholderPose.Blend(_pose, target, SettlePerTick);
        }

        private static void Swing(ref Vector3 foot, float phase)
        {
            foot.z += StrideSwing * Mathf.Sin(phase);
            foot.y += StrideLift * Mathf.Max(0f, Mathf.Cos(phase));
        }

        /// <summary>Keeps fists and feet from going through the dummy when the fighter stands close.</summary>
        private static PlaceholderPose StopAtSurface(PlaceholderPose pose, int gap)
        {
            var surface = Mathf.Max(0.3f, gap * GroundSpace.MetersPerUnit);
            var facingAway = pose.Turn > 90f;
            pose.LeftHand = Stop(pose.LeftHand, surface, facingAway);
            pose.RightHand = Stop(pose.RightHand, surface, facingAway);
            pose.RightFoot = Stop(pose.RightFoot, surface, facingAway);
            return pose;
        }

        private static Vector3 Stop(Vector3 point, float surface, bool facingAway)
        {
            point.z = facingAway ? Mathf.Max(point.z, -surface) : Mathf.Min(point.z, surface);
            return point;
        }
    }
}
