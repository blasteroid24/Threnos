using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The clips of a flight lie on their back, close to the floor. High up that would hold only the soles out to the next
    /// strike. So the body slowly comes up around its hips after it left the floor, and lies flat again when it is back there.
    /// </summary>
    internal sealed class FlightLean
    {
        private const float Angle = 62f;

        /// <summary>Where the hips are in the clips: this far above the floor and behind the fighter's place. In meters.</summary>
        private const float HipHeight = 0.45f;
        private const float HipsBehind = 0.3f;

        /// <summary>The legs hang down now, so the hips go up a little. More would lift them over her strikes.</summary>
        private const float Raise = 0.16f;

        private const float UpPerTick = 1f / 14f;
        private const float FlatTicks = 22f;

        /// <summary>0 is as in the clip, 1 is as upright as it gets.</summary>
        public float Share { get; private set; }

        public void Forget() => Share = 0f;

        /// <param name="frame">The frame to show, which in slow motion can lie between two.</param>
        /// <param name="pace">How much of a combat tick this is. 0 in a freeze.</param>
        public void Tick(FighterState side, float frame, float pace)
        {
            if (side.Action != FighterAction.Airborne)
            {
                Share = 0f;
                return;
            }

            var ticksLeft = Mathf.Max(0f, side.StunTicks - frame);
            var goal = Mathf.SmoothStep(0f, 1f, ticksLeft / FlatTicks);
            // Whoever is slammed has less time than that, and still has to be flat on the floor.
            Share = goal >= Share
                ? Mathf.MoveTowards(Share, goal, UpPerTick * pace)
                : Mathf.Max(goal, Share * (1f - Mathf.Min(1f, pace / Mathf.Max(1f, ticksLeft))));
        }

        /// <summary>Turns the body around its hips and brings them to where the strikes go.</summary>
        public void Apply(ref Vector3 position, ref Quaternion facing)
        {
            if (Share == 0f) return;

            var hips = position + Vector3.up * (HipHeight + Raise * Share) - facing * Vector3.forward * (HipsBehind * (1f - Share));
            facing *= Quaternion.Euler(Angle * Share, 0f, 0f);
            position = hips - facing * new Vector3(0f, HipHeight, -HipsBehind);
        }
    }
}
