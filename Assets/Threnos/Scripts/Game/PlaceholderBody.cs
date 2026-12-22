using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A simple figure built from capsules, bent to reach whatever pose it is given.</summary>
    internal sealed class PlaceholderBody : MonoBehaviour
    {
        private const float SpineLength = 0.54f;
        private const float ShoulderWidth = 0.19f;
        private const float HipWidth = 0.1f;
        private const float ArmBone = 0.29f;
        private const float LegBone = 0.45f;

        [SerializeField] private Transform _hips;
        [SerializeField] private Transform _chest;
        [SerializeField] private Transform _head;
        [SerializeField, Tooltip("Optional.")] private Transform _braid;
        [SerializeField] private Transform _leftUpperArm;
        [SerializeField] private Transform _leftForearm;
        [SerializeField] private Transform _leftHand;
        [SerializeField] private Transform _rightUpperArm;
        [SerializeField] private Transform _rightForearm;
        [SerializeField] private Transform _rightHand;
        [SerializeField] private Transform _leftThigh;
        [SerializeField] private Transform _leftShin;
        [SerializeField] private Transform _leftFoot;
        [SerializeField] private Transform _rightThigh;
        [SerializeField] private Transform _rightShin;
        [SerializeField] private Transform _rightFoot;

        private Vector3 _leftElbowJoint;
        private Vector3 _rightKneeJoint;

        /// <summary>Where a limb is now, in the world.</summary>
        public Vector3 PointOf(StrikeLimb limb) => limb switch
        {
            StrikeLimb.LeftHand => _leftHand.position,
            StrikeLimb.RightHand => _rightHand.position,
            StrikeLimb.LeftElbow => transform.TransformPoint(_leftElbowJoint),
            StrikeLimb.RightKnee => transform.TransformPoint(_rightKneeJoint),
            _ => _rightFoot.position,
        };

        public void Apply(in PlaceholderPose pose)
        {
            var turn = Quaternion.Euler(0f, pose.Turn, 0f);
            var hipTurn = turn * Quaternion.Euler(0f, pose.HipTwist, 0f);
            var shoulderTurn = turn * Quaternion.Euler(0f, pose.ShoulderTwist, 0f);

            var hips = turn * pose.Hips;
            var spine = turn * pose.Spine.normalized;
            var neck = hips + spine * SpineLength;
            var lean = Quaternion.FromToRotation(Vector3.up, spine);

            _hips.SetLocalPositionAndRotation(hips, hipTurn);
            _chest.SetLocalPositionAndRotation(hips + spine * (SpineLength * 0.6f), lean * shoulderTurn);

            // The head stays more upright than the back, so it keeps looking at the opponent.
            var head = neck + Vector3.Slerp(spine, Vector3.up, 0.5f) * 0.2f;
            _head.SetLocalPositionAndRotation(head, turn);
            if (_braid != null) PlaceBetween(_braid, head + turn * new Vector3(0f, 0.02f, -0.12f),
                head + turn * new Vector3(0f, -0.52f, -0.2f));

            var shoulder = lean * shoulderTurn * new Vector3(ShoulderWidth, 0f, 0f);
            _leftElbowJoint = PlaceLimb(neck - shoulder, turn * pose.LeftHand, turn * pose.LeftElbow, ArmBone,
                _leftUpperArm, _leftForearm, _leftHand, turn);
            PlaceLimb(neck + shoulder, turn * pose.RightHand, turn * pose.RightElbow, ArmBone,
                _rightUpperArm, _rightForearm, _rightHand, turn);

            var hip = hipTurn * new Vector3(HipWidth, -0.04f, 0f);
            var otherHip = hipTurn * new Vector3(-HipWidth, -0.04f, 0f);
            PlaceLimb(hips + otherHip, turn * pose.LeftFoot, turn * pose.LeftKnee, LegBone,
                _leftThigh, _leftShin, _leftFoot, turn);
            _rightKneeJoint = PlaceLimb(hips + hip, turn * pose.RightFoot, turn * pose.RightKnee, LegBone,
                _rightThigh, _rightShin, _rightFoot, turn);
        }

        /// <returns>The elbow or knee.</returns>
        private static Vector3 PlaceLimb(
            Vector3 start, Vector3 target, Vector3 bendToward, float bone,
            Transform upper, Transform lower, Transform end, Quaternion endRotation)
        {
            var line = target - start;
            var length = Mathf.Clamp(line.magnitude, 0.02f, bone * 2f - 0.001f);
            var direction = line.sqrMagnitude > 0f ? line.normalized : Vector3.down;
            target = start + direction * length;

            // Two equal bones make an isosceles triangle, so the joint sits above the middle of the line.
            var side = Vector3.ProjectOnPlane(bendToward, direction).normalized;
            var height = Mathf.Sqrt(bone * bone - length * length * 0.25f);
            var joint = start + direction * (length * 0.5f) + side * height;

            PlaceBetween(upper, start, joint);
            PlaceBetween(lower, joint, target);
            end.SetLocalPositionAndRotation(target, endRotation);
            return joint;
        }

        private static void PlaceBetween(Transform part, Vector3 from, Vector3 to) =>
            part.SetLocalPositionAndRotation(
                (from + to) * 0.5f, Quaternion.FromToRotation(Vector3.up, to - from));
    }
}
