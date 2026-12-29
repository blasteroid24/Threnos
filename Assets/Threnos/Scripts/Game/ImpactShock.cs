using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// What a blow does to a body on top of the reaction clip. The place that is struck gives way first, the shock runs on from there from
    /// joint to joint, and whatever hangs on a joint stays behind for a moment. Then everything springs back into the clip. Only for the
    /// eye: combat never knows. Counts in ticks.
    /// </summary>
    internal sealed class ImpactShock
    {
        /// <summary>Parents come first.</summary>
        public enum Part
        {
            Spine,
            Chest,
            Neck,
            Head,
            LeftUpperArm,
            LeftLowerArm,
            RightUpperArm,
            RightLowerArm,
        }

        public const int Parts = 8;

        /// <summary>Meters the shock runs in one tick.</summary>
        private const float Pace = 0.18f;

        /// <summary>Meters after which only about a third of the shock is left.</summary>
        private const float Reach = 0.32f;

        /// <summary>Radians in one tick, for a blow of force 1 a meter from a joint. A head is struck at about 15 cm.</summary>
        private const float Turn = 1.9f;

        /// <summary>Meters in one tick that a blow of force 1 gives the hips.</summary>
        private const float Push = 0.02f;
        private const float PushSpring = 0.24f;
        private const float PushDamping = 0.4f;
        private const float MostPush = 0.045f;

        /// <summary>In the freeze of the greatest hits a body goes on shaking: it loses only this share of what it would.</summary>
        private const float RingingShare = 0.25f;

        /// <summary>Below this nobody sees anything, in radians and meters.</summary>
        private const float Still = 0.0004f;

        /// <summary>How a joint gives way.</summary>
        private readonly struct Joint
        {
            public Joint(int parent, float lag, float spring, float damping, float give, float mostDegrees)
            {
                Parent = parent;
                Lag = lag;
                Spring = spring;
                Damping = damping;
                Give = give;
                Most = mostDegrees * Mathf.Deg2Rad;
            }

            public int Parent { get; }

            /// <summary>How much it stays behind when its parent is thrown around.</summary>
            public float Lag { get; }
            public float Spring { get; }
            public float Damping { get; }

            /// <summary>A stiff trunk gives way less than a neck.</summary>
            public float Give { get; }
            public float Most { get; }
        }

        private struct State
        {
            public Vector3 Turn;
            public Vector3 Speed;
            public Vector3 Comes;
            public float ComesIn;
        }

        private static readonly Joint[] Joints =
        {
            new Joint(-1, 0f, 0.20f, 0.30f, 0.5f, 7f),
            new Joint((int)Part.Spine, 0.25f, 0.24f, 0.32f, 0.6f, 9f),
            new Joint((int)Part.Chest, 0.45f, 0.34f, 0.38f, 0.8f, 9f),
            new Joint((int)Part.Neck, 0.45f, 0.34f, 0.36f, 1.2f, 16f),
            new Joint((int)Part.Chest, 0.9f, 0.20f, 0.26f, 0.7f, 15f),
            new Joint((int)Part.LeftUpperArm, 0.5f, 0.24f, 0.30f, 0.6f, 12f),
            new Joint((int)Part.Chest, 0.9f, 0.20f, 0.26f, 0.7f, 15f),
            new Joint((int)Part.RightUpperArm, 0.5f, 0.24f, 0.30f, 0.6f, 12f),
        };

        private readonly State[] _parts = new State[Parts];

        /// <summary>What every joint gained in speed on this tick.</summary>
        private readonly Vector3[] _gained = new Vector3[Parts];
        private Vector3 _pushSpeed;

        /// <summary>Whether there is anything to show.</summary>
        public bool IsOn { get; private set; }

        /// <summary>Meters in the world to add to the hips.</summary>
        public Vector3 Shift { get; private set; }

        /// <summary>How far to turn a joint in the world, as an arrow. See <see cref="Turning"/>.</summary>
        public Vector3 TurnOf(Part part) => _parts[(int)part].Turn;

        public void Forget()
        {
            for (var i = 0; i < Parts; i++) _parts[i] = default;
            Shift = Vector3.zero;
            _pushSpeed = Vector3.zero;
            IsOn = false;
        }

        /// <summary>A blow meets the body. It shows from the next tick on, so the strike is seen to land first.</summary>
        /// <param name="point">In the world, where it lands.</param>
        /// <param name="direction">Where it drives the body, one meter long.</param>
        /// <param name="force">About 1 for the heaviest strike against a body of usual weight.</param>
        /// <param name="joints">Where each <see cref="Part"/> is now, in the world.</param>
        public void Strike(Vector3 point, Vector3 direction, float force, Vector3[] joints)
        {
            for (var i = 0; i < Parts; i++)
            {
                // Above the joint it bends the body back, below it folds the body over the blow, and beside it turns the body away.
                var arm = point - joints[i];
                var distance = arm.magnitude;
                ref var part = ref _parts[i];
                part.Speed += part.ComesIn > 0f ? part.Comes : Vector3.zero;
                part.Comes = Vector3.Cross(arm, direction) * (Turn * Joints[i].Give * force * Mathf.Exp(-distance / Reach));
                part.ComesIn = Mathf.Max(1f, distance / Pace);
            }

            _pushSpeed += direction * (Push * force);
            IsOn = true;
        }

        /// <param name="pace">1, or less in slow motion.</param>
        /// <param name="rings">Whether it is held in the freeze of one of the greatest hits.</param>
        public void Tick(float pace, bool rings)
        {
            if (!IsOn) return;

            var loss = rings ? RingingShare : 1f;
            var isStill = true;
            for (var i = 0; i < Parts; i++)
            {
                ref var part = ref _parts[i];
                var joint = Joints[i];
                var before = part.Speed;
                if (part.ComesIn > 0f)
                {
                    part.ComesIn -= pace;
                    isStill = false;
                    if (part.ComesIn <= 0f) part.Speed += part.Comes;
                }

                part.Speed -= (joint.Spring * part.Turn + joint.Damping * loss * part.Speed) * pace;
                // The parents have moved on this tick already.
                if (joint.Parent >= 0) part.Speed -= joint.Lag * _gained[joint.Parent];
                _gained[i] = part.Speed - before;
                part.Turn = Vector3.ClampMagnitude(part.Turn + part.Speed * pace, joint.Most);
                isStill &= part.Turn.sqrMagnitude < Still * Still && part.Speed.sqrMagnitude < Still * Still;
            }

            _pushSpeed -= (PushSpring * Shift + PushDamping * loss * _pushSpeed) * pace;
            Shift = Vector3.ClampMagnitude(Shift + _pushSpeed * pace, MostPush);
            isStill &= Shift.sqrMagnitude < Still * Still && _pushSpeed.sqrMagnitude < Still * Still;
            if (isStill) Forget();
        }
    }
}
