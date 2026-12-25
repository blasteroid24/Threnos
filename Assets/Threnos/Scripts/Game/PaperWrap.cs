using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The sheets that a copy turns into. They fly onto one part of the target after each strike, lie close to the body and move with it,
    /// and are drawn together at the end. It needs only the joints every fighter has. A dummy has none, and is wrapped as if it had.
    /// </summary>
    internal sealed class PaperWrap
    {
        /// <summary>The most corners it can show.</summary>
        public const int MostCorners = 6 * MostSheets;

        /// <summary>One for each strike of the finisher.</summary>
        public const int Groups = 5;

        private const int MostSheets = 80;
        private const float FlightTicks = 9f;
        private const float MostLate = 9f;
        private const float Overlap = 1.3f;
        private const float FoldHeight = 0.03f;
        private const float RisesOnTheWay = 0.35f;

        private static readonly Part[] Parts =
        {
            new Part(0, BodyJoint.Chest, BodyJoint.Neck, 0.17f, 7, 1),
            new Part(0, BodyJoint.Hips, BodyJoint.Chest, 0.155f, 7, 1),
            new Part(1, BodyJoint.LeftUpperLeg, BodyJoint.LeftLowerLeg, 0.1f, 4, 2),
            new Part(1, BodyJoint.RightUpperLeg, BodyJoint.RightLowerLeg, 0.1f, 4, 2),
            new Part(2, BodyJoint.LeftUpperArm, BodyJoint.LeftLowerArm, 0.07f, 3, 1),
            new Part(2, BodyJoint.RightUpperArm, BodyJoint.RightLowerArm, 0.07f, 3, 1),
            new Part(2, BodyJoint.LeftLowerArm, BodyJoint.LeftHand, 0.062f, 3, 1, 0.45f),
            new Part(2, BodyJoint.RightLowerArm, BodyJoint.RightHand, 0.062f, 3, 1, 0.45f),
            new Part(3, BodyJoint.LeftLowerLeg, BodyJoint.LeftFoot, 0.085f, 4, 2, 0.2f),
            new Part(3, BodyJoint.RightLowerLeg, BodyJoint.RightFoot, 0.085f, 4, 2, 0.2f),
            new Part(4, BodyJoint.Neck, BodyJoint.Head, 0.125f, 6, 1, 2f),
        };

        /// <summary>Where the joints of somebody without joints are: to the left, up and ahead, in meters.</summary>
        private static readonly Vector3[] Standing =
        {
            new Vector3(0f, 0.95f, 0f), new Vector3(0f, 1.25f, 0f), new Vector3(0f, 1.5f, 0f), new Vector3(0f, 1.6f, 0f),
            new Vector3(0.2f, 1.42f, 0f), new Vector3(0.28f, 1.14f, 0f), new Vector3(0.3f, 0.88f, 0.05f),
            new Vector3(-0.2f, 1.42f, 0f), new Vector3(-0.28f, 1.14f, 0f), new Vector3(-0.3f, 0.88f, 0.05f),
            new Vector3(0.1f, 0.92f, 0f), new Vector3(0.12f, 0.5f, 0f), new Vector3(0.12f, 0.09f, 0f),
            new Vector3(-0.1f, 0.92f, 0f), new Vector3(-0.12f, 0.5f, 0f), new Vector3(-0.12f, 0.09f, 0f),
        };

        private readonly Sheet[] _sheets;
        private readonly Dice _dice = new Dice(60253);

        public PaperWrap()
        {
            var count = 0;
            foreach (var part in Parts) count += part.Around * part.Along;
            _sheets = new Sheet[count];
            var next = 0;
            for (var part = 0; part < Parts.Length; part++)
                for (var ring = 0; ring < Parts[part].Along; ring++)
                    for (var side = 0; side < Parts[part].Around; side++)
                        _sheets[next++] = new Sheet
                        {
                            Part = part,
                            Along = (ring + 0.5f) / Parts[part].Along,
                            Around = (side + 0.5f * (ring % 2) + _dice.Between(-0.12f, 0.12f)) * 360f / Parts[part].Around,
                            Off = _dice.Between(0.012f, 0.04f),
                            Askew = _dice.Between(-14f, 14f),
                            Late = _dice.Between(0f, MostLate),
                            Color = PaperShape.WithCoralBack(ColorFor(_dice.Roll())),
                        };
            Forget();
        }

        /// <summary>How many of them are on their way or on the body.</summary>
        internal int Count
        {
            get
            {
                var count = 0;
                foreach (var sheet in _sheets)
                    if (sheet.Age > 0f) count++;
                return count;
            }
        }

        public void Forget()
        {
            for (var i = 0; i < _sheets.Length; i++) _sheets[i].Age = float.NegativeInfinity;
        }

        /// <summary>One copy comes apart, and its sheets set out for their part of the body.</summary>
        /// <param name="middle">Of the copy.</param>
        public void Send(int group, Vector3 middle)
        {
            for (var i = 0; i < _sheets.Length; i++)
            {
                if (Parts[_sheets[i].Part].Group != group) continue;

                _sheets[i].Age = -_sheets[i].Late;
                _sheets[i].From = middle + Vector3.Scale(_dice.Aside(), new Vector3(0.25f, 0.75f, 0.25f));
            }
        }

        /// <param name="body">Whom they wrap, or null for a dummy.</param>
        /// <param name="place">Where the target stands, and which way it looks.</param>
        /// <param name="middle">Where they are drawn to.</param>
        /// <param name="radius">Nothing stays farther from there than this once they are drawn in.</param>
        /// <param name="drawnIn">From 0 to 1.</param>
        public void Show(PaperSheets paper, FighterBody body, in Pose place, float pace, Vector3 middle, float radius, float drawnIn)
        {
            for (var i = 0; i < _sheets.Length; i++)
            {
                ref var sheet = ref _sheets[i];
                sheet.Age += pace;
                if (sheet.Age <= 0f) continue;

                ref readonly var part = ref Parts[sheet.Part];
                Vector3 from = PlaceOf(part.From, body, place), to = PlaceOf(part.To, body, place);
                var along = to - from;
                var length = along.magnitude * (1f + part.Beyond);
                if (length < 0.001f) continue;

                along = along.normalized;
                var ahead = body == null ? place.forward : body.JointOf(part.From).forward;
                // A bone can point along its own bone's way ahead.
                if (Mathf.Abs(Vector3.Dot(ahead, along)) > 0.9f)
                    ahead = body == null ? place.right : body.JointOf(part.From).right;
                var away = Quaternion.AngleAxis(sheet.Around, along) * Vector3.ProjectOnPlane(ahead, along).normalized;
                var at = from + along * (length * sheet.Along) + away * (part.Radius + sheet.Off);
                var turn = Quaternion.AngleAxis(sheet.Askew, away) * Quaternion.LookRotation(along, away);
                var half = new Vector2(
                    Mathf.PI * part.Radius / part.Around * Overlap, length / part.Along * 0.5f * Overlap);

                var arrived = Mathf.SmoothStep(0f, 1f, sheet.Age / FlightTicks);
                if (arrived < 1f)
                {
                    at = Vector3.Lerp(sheet.From, at, arrived) + Vector3.up * (RisesOnTheWay * Mathf.Sin(Mathf.PI * arrived));
                    turn = Quaternion.AngleAxis((1f - arrived) * 400f, new Vector3(sheet.Off - 0.03f, 0.02f, 0.03f).normalized) * turn;
                }

                Vector3 a = Corner(-1f, 1f, 0f), b = Corner(1f, 1f, 1f), c = Corner(1f, -1f, 0f), d = Corner(-1f, -1f, 1f);
                paper.Add(a, b, c, sheet.Color);
                paper.Add(a, c, d, sheet.Color);

                Vector3 Corner(float right, float up, float lifted)
                {
                    var corner = at + turn * new Vector3(right * half.x, lifted * FoldHeight, up * half.y);
                    if (drawnIn <= 0f) return corner;

                    return Vector3.Lerp(corner, middle + Vector3.ClampMagnitude(corner - middle, radius), drawnIn);
                }
            }
        }

        private static Vector3 PlaceOf(BodyJoint joint, FighterBody body, in Pose place)
        {
            if (body != null) return body.JointOf(joint).position;

            var standing = Standing[(int)joint];
            return place.position + place.rotation * new Vector3(-standing.x, standing.y, standing.z);
        }

        private static Color32 ColorFor(float roll) =>
            roll < 0.66f ? PaperShape.Paper : roll < 0.86f ? PaperShape.Shade : roll < 0.95f ? PaperShape.Coral : PaperShape.Ink;

        /// <summary>From one joint to another, a round piece of the body.</summary>
        private readonly struct Part
        {
            public readonly int Group;
            public readonly BodyJoint From;
            public readonly BodyJoint To;
            public readonly float Radius;
            public readonly int Around;
            public readonly int Along;

            /// <summary>How much longer it is than the way between the joints: a hand, a foot, the head.</summary>
            public readonly float Beyond;

            public Part(int group, BodyJoint from, BodyJoint to, float radius, int around, int along, float beyond = 0f)
            {
                Group = group;
                From = from;
                To = to;
                Radius = radius;
                Around = around;
                Along = along;
                Beyond = beyond;
            }
        }

        private struct Sheet
        {
            public int Part;
            public float Along;
            public float Around;
            public float Off;
            public float Askew;
            public float Late;
            public float Age;
            public Vector3 From;
            public Color32 Color;
        }
    }
}
