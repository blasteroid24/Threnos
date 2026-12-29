using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The sound of a stored hit, seen on the body. A caught blow winds up the left arm into the collar, and before a stored
    /// hit goes back the right hand draws it out of there again. One thin line that allocates nothing.
    /// </summary>
    internal sealed class ArmSound : MonoBehaviour
    {
        private const int Points = 40;

        /// <summary>From the palm to the collar in this time. The freeze of the catch is a little shorter.</summary>
        private const float CatchTicks = 11f;

        /// <summary>The part of the way that is lit at once.</summary>
        private const float WaveLength = 0.55f;
        private const float CatchTurns = 4.5f;

        /// <summary>The way is short here. With more turns it would be a knot and not a string.</summary>
        private const float DrawnTurns = 1f;

        /// <summary>Meters around the middle of the arm. Inside of it nobody would see the line.</summary>
        private const float Radius = 0.078f;
        private const float TurnPerTick = 0.45f;

        /// <summary>The hand is at the collar on this frame of the move, and the line grows with the hand from there on.</summary>
        private const int DrawFrom = 4;
        private const int FadeInTicks = 3;

        /// <summary>Before the first round the hand draws one out as well, and it fades.</summary>
        private const int GestureTicks = 34;
        private const int GestureFades = 16;
        private const float GestureWidth = 0.06f;
        private const float DrawnRadius = 0.035f;
        private const float CatchWidth = 0.055f;
        private const float FaintWidth = 0.028f;
        private const float HeavyWidth = 0.085f;

        [SerializeField] private LineRenderer _line;
        [SerializeField] private Color _color = new Color(0.62f, 0.72f, 1f);

        private readonly Vector3[] _places = new Vector3[Points];
        private readonly Vector3[] _way = new Vector3[4];
        private MaterialPropertyBlock _properties;
        private int _colorId;
        private float _turn;

        /// <summary>The player's own choice: 0 leaves only a faint light, 1 is all of it.</summary>
        public float FlashShare { private get; set; } = 1f;

        public bool IsVisible
        {
            set => _line.forceRenderingOff = !value;
        }

        /// <summary>Whether anything of it shows now.</summary>
        public bool IsLit => _line.enabled;

        public void Forget() => _line.enabled = false;

        /// <param name="frame">Of the fighter's move, also between two frames.</param>
        /// <param name="gestureTick">Since the hand of the opening scene left the collar.</param>
        public void Tick(Fight fight, FighterState side, float frame, CatchPlayer caught, FighterBody body, int gestureTick)
        {
            _turn += TurnPerTick;
            if (caught.IsOn && caught.Ticks < CatchTicks) ShowCatch(caught.Ticks / CatchTicks, body);
            else if (side.Action == FighterAction.Attack && side.Move.Effect == MoveEffect.Return && side.Returned > 0 &&
                frame >= DrawFrom && frame < side.Move.Frames.FirstActiveFrame) ShowDrawn(side, frame, body);
            else if (gestureTick >= 0 && gestureTick < GestureTicks)
            {
                LayFromCollar(body);
                Light(GestureWidth, Mathf.Min((gestureTick + 1f) / FadeInTicks, (GestureTicks - gestureTick) / (float)GestureFades, 1f));
            }
            else _line.enabled = false;
        }

        private void ShowCatch(float passed, FighterBody body)
        {
            _way[0] = body.PointOf(StrikeLimb.LeftHand);
            _way[1] = body.JointOf(BodyJoint.LeftLowerArm).position;
            _way[2] = body.JointOf(BodyJoint.LeftUpperArm).position;
            _way[3] = body.JointOf(BodyJoint.Neck).position;
            var head = passed * (1f + WaveLength);
            Wind(Mathf.Clamp01(head - WaveLength), Mathf.Clamp01(head), Radius, CatchTurns);
            Light(CatchWidth, 1f);
        }

        private void ShowDrawn(FighterState side, float frame, FighterBody body)
        {
            var share = side.Returned / (float)side.Data.Store.Most;
            LayFromCollar(body);
            Light(Mathf.Lerp(FaintWidth, HeavyWidth, share), Mathf.Min(1f, (frame - DrawFrom + 1f) / FadeInTicks));
        }

        private void LayFromCollar(FighterBody body)
        {
            var collar = body.JointOf(BodyJoint.Neck).position;
            var hand = body.JointOf(BodyJoint.RightHand).position;
            // It hangs through a little, like a string that is pulled slowly.
            var middle = (collar + hand) / 2f + Vector3.down * (0.12f * Vector3.Distance(collar, hand));
            _way[0] = collar;
            _way[1] = Vector3.Lerp(collar, middle, 0.75f);
            _way[2] = Vector3.Lerp(hand, middle, 0.75f);
            _way[3] = hand;
            Wind(0f, 1f, DrawnRadius, DrawnTurns);
        }

        /// <summary>Lays the line around the way, from one part of it to another.</summary>
        private void Wind(float from, float to, float radius, float turns)
        {
            for (var i = 0; i < Points; i++)
            {
                var share = i / (Points - 1f);
                var at = Mathf.Lerp(from, to, share);
                var leg = Mathf.Min(2, (int)(at * 3f));
                var place = Vector3.Lerp(_way[leg], _way[leg + 1], at * 3f - leg);
                var along = (_way[leg + 1] - _way[leg]).normalized;
                var across = Vector3.Cross(along, Vector3.up).normalized;
                var angle = at * turns * 2f * Mathf.PI - _turn;
                // Thin at both ends, so it neither starts nor stops with a cut.
                var swell = radius * Mathf.Sin(share * Mathf.PI);
                _places[i] = place + (across * Mathf.Cos(angle) + Vector3.Cross(across, along) * Mathf.Sin(angle)) * swell;
            }

            _line.SetPositions(_places);
        }

        private void Light(float width, float strength)
        {
            var color = _color;
            color.a = strength * HitEffects.LightLeft(FlashShare);
            _properties.SetColor(_colorId, color);
            _line.SetPropertyBlock(_properties);
            _line.widthMultiplier = width;
            _line.enabled = true;
        }

        private void Awake()
        {
            if (_line == null) throw new MissingReferenceException($"'{name}' has no line for the sound on the arms.");

            _properties = new MaterialPropertyBlock();
            _colorId = Shader.PropertyToID("_BaseColor");
            _line.positionCount = Points;
            _line.enabled = false;
        }
    }
}
