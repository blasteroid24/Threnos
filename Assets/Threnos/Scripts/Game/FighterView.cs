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

        private const float FinisherRadius = 0.8f;
        private const int FinisherWindUpTicks = 7;
        private const int TurnBackTicks = 24;

        private const int CaptureFadeInTicks = 4;
        private const int CaptureFadeOutTicks = 9;
        private const float MostStepBack = 0.6f;
        private const float ReturnShare = 0.5f;

        [SerializeField] private FighterBody _body;
        [SerializeField, Tooltip("Optional.")] private PowerSeams _seams;
        [SerializeField, Tooltip("Moves with real animation. The others use poses.")] private CapturedMove[] _captured;

        private PlaceholderPose _pose = PlaceholderPoses.Stance;
        private PlaceholderPose _poseBeforeMove = PlaceholderPoses.Stance;
        private MoveData _move;
        private int _lastFrame;
        private float _stride;
        private int _breath;
        private StrikeLimb _limb;

        /// <summary>The fist, foot, elbow or knee of the current strike.</summary>
        public Vector3 StrikePoint => _body.PointOf(_limb);

        public void ResetTo(TrainingFight fight)
        {
            _pose = PlaceholderPoses.Stance;
            _move = null;
            _lastFrame = 0;
            _stride = 0f;
            Place(fight, 0f);
            _body.Apply(_pose);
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
                Place(fight, 0f);
                if (action == FighterAction.Attack) ShowMove(fight);
                else ShowStance(action, Vector3.Distance(before, transform.position));
            }

            var captured = action == FighterAction.Attack ? CapturedFor(fight.Fighter.Move.Id) : null;
            if (captured != null) _body.Apply(_pose, FrameOf(captured, fight));
            else _body.Apply(_pose);
            ShowPower(fight);
        }

        private CapturedMove CapturedFor(string moveId)
        {
            foreach (var captured in _captured)
                if (captured.MoveId == moveId) return captured;
            return null;
        }

        private static CapturedFrame FrameOf(CapturedMove captured, TrainingFight fight)
        {
            var frames = fight.Fighter.Move.Frames;
            var frame = fight.Fighter.Frame;
            var fadeIn = frame / (float)CaptureFadeInTicks;
            var fadeOut = (frames.Total - frame) / (float)CaptureFadeOutTicks;
            var weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(fadeIn, fadeOut));

            var surface = (fight.Distance - DummyState.BodyRadius) * GroundSpace.MetersPerUnit;
            var stepBack = Mathf.Clamp(captured.Reach - surface, 0f, MostStepBack);
            var gone = frame <= frames.FirstActiveFrame
                ? frame / (float)frames.FirstActiveFrame
                // Stays back until the leg is folded away, then steps in again.
                : Mathf.Min(1f, (frames.Total - frame) / (frames.Recovery * ReturnShare));
            return new CapturedFrame(
                captured.Clip, captured.TimeAt(frames, frame), weight, stepBack * Mathf.SmoothStep(0f, 1f, gone), surface);
        }

        private void ShowPower(TrainingFight fight)
        {
            if (_seams != null) _seams.Show(fight.Fighter.Power / (float)fight.Fighter.Data.MaxPower);
        }

        /// <param name="orbit">Degrees around the dummy from where combat says the fighter stands.</param>
        private void Place(TrainingFight fight, float orbit)
        {
            var position = GroundSpace.ToWorld(fight.Fighter.Position);
            var dummy = GroundSpace.ToWorld(fight.Dummy.Position);
            if (orbit != 0f)
                position = dummy + Quaternion.Euler(0f, orbit, 0f) * (position - dummy).normalized * FinisherRadius;

            transform.SetPositionAndRotation(position, Quaternion.LookRotation(dummy - position, Vector3.up));
        }

        private void ShowMove(TrainingFight fight)
        {
            var fighter = fight.Fighter;
            if (fighter.Move != _move || fighter.Frame < _lastFrame) _poseBeforeMove = _pose;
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

            if (frame <= finisher.LastStrike + finisher.StrikeGap)
            {
                // Each strike belongs to the ticks just before it, and is held until the next one winds up.
                var strike = Mathf.Clamp(
                    (frame + FinisherWindUpTicks - finisher.FirstStrike) / finisher.StrikeGap, 0, finisher.Strikes - 1);
                if (frame + FinisherWindUpTicks < finisher.FirstStrike) return;

                var poses = PlaceholderPoses.FinisherStrike(strike);
                _limb = poses.Limb;
                Place(fight, FinisherAngle(strike));
                var toStrike = finisher.FirstStrike + strike * finisher.StrikeGap - frame;
                _pose = SwingPose(
                    poses.WindUp, poses.WindUp, StopAtSurface(poses.Strike, SurfaceGap()),
                    1f - Mathf.Max(0, toStrike) / (float)FinisherWindUpTicks);
                return;
            }

            Place(fight, 0f);
            var back = PlaceholderPoses.Stance;
            back.Turn = 360f;
            var turn = Mathf.InverseLerp(finisher.Total - TurnBackTicks, finisher.Total, frame);
            _pose = PlaceholderPose.Blend(PlaceholderPoses.Listening, back, Mathf.SmoothStep(0f, 1f, turn));
        }

        private static float FinisherAngle(int strike) => strike switch
        {
            0 => 25f,
            1 => 165f,
            2 => -40f,
            3 => 140f,
            _ => -15f,
        };

        private static int SurfaceGap() =>
            Mathf.RoundToInt(FinisherRadius / GroundSpace.MetersPerUnit) - DummyState.BodyRadius;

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
