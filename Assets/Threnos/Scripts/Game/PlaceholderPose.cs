using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Where a placeholder body puts its hips, hands and feet, in meters from the point it stands on: X is its
    /// right, Y is up, Z is toward the opponent.
    /// </summary>
    internal struct PlaceholderPose
    {
        public float Turn;
        public Vector3 Hips;
        public Vector3 Spine;
        public float HipTwist;
        public float ShoulderTwist;
        public Vector3 LeftHand;
        public Vector3 RightHand;
        public Vector3 LeftElbow;
        public Vector3 RightElbow;
        public Vector3 LeftFoot;
        public Vector3 RightFoot;
        public Vector3 LeftKnee;
        public Vector3 RightKnee;

        /// <summary>Degrees the head is thrown back. Below 0 it hangs forward.</summary>
        public float HeadBack;

        /// <summary>0 is a fist, 1 an open hand.</summary>
        public float OpenHands;

        /// <param name="amount">
        /// 0 gives the first pose, 1 the second. A little over 1 carries the movement past the second.
        /// </param>
        public static PlaceholderPose Blend(in PlaceholderPose from, in PlaceholderPose to, float amount) =>
            new PlaceholderPose
            {
                Turn = Mathf.LerpUnclamped(from.Turn, to.Turn, amount),
                Hips = Vector3.LerpUnclamped(from.Hips, to.Hips, amount),
                Spine = Vector3.LerpUnclamped(from.Spine, to.Spine, amount),
                HipTwist = Mathf.LerpUnclamped(from.HipTwist, to.HipTwist, amount),
                ShoulderTwist = Mathf.LerpUnclamped(from.ShoulderTwist, to.ShoulderTwist, amount),
                LeftHand = Vector3.LerpUnclamped(from.LeftHand, to.LeftHand, amount),
                RightHand = Vector3.LerpUnclamped(from.RightHand, to.RightHand, amount),
                LeftElbow = Vector3.LerpUnclamped(from.LeftElbow, to.LeftElbow, amount),
                RightElbow = Vector3.LerpUnclamped(from.RightElbow, to.RightElbow, amount),
                LeftFoot = Vector3.LerpUnclamped(from.LeftFoot, to.LeftFoot, amount),
                RightFoot = Vector3.LerpUnclamped(from.RightFoot, to.RightFoot, amount),
                LeftKnee = Vector3.LerpUnclamped(from.LeftKnee, to.LeftKnee, amount),
                RightKnee = Vector3.LerpUnclamped(from.RightKnee, to.RightKnee, amount),
                HeadBack = Mathf.LerpUnclamped(from.HeadBack, to.HeadBack, amount),
                OpenHands = Mathf.LerpUnclamped(from.OpenHands, to.OpenHands, amount),
            };
    }
}
