using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The shapes that electricity takes in all of Isolde's specials. On the floor it is flat: rings, lines and cracks.</summary>
    internal sealed class Current
    {
        public const float FloorHeight = 0.035f;

        private const float FloorJag = 0.2f;

        /// <summary>Lines on the floor lie flat. Whatever stands up from it looks like a spike.</summary>
        private const float FloorTop = 0.07f;
        private const float BodyJag = 0.22f;
        private const float BoltJag = 0.07f;

        /// <summary>A long line bends as far to the side as a short one, in meters, or it would run in big loops.</summary>
        private const float MostBend = 0.22f;

        private const int LightningParts = 7;
        private const float LightningZigzag = 0.24f;
        private const float LightningJag = 0.12f;
        private const float BranchShare = 0.35f;
        private const float BranchLength = 0.9f;
        private const float ShortestShare = 0.6f;
        private const int CrackleTicks = 6;

        /// <summary>Beside the joints and not inside the limbs, where nobody would see it.</summary>
        private const float BesideTheJoint = 0.1f;
        private const float BodyWidth = 0.28f;
        private const float BodyHeight = 0.55f;

        private readonly MagnetPlates _plates;
        private readonly Arcs _arcs;
        private readonly ArcRings _rings;
        private readonly FloorCracks _cracks;
        private readonly Color _color;

        public Current(MagnetPlates plates, Arcs arcs, ArcRings rings, FloorCracks cracks, Color color)
        {
            _plates = plates;
            _arcs = arcs;
            _rings = rings;
            _cracks = cracks;
            _color = color;
        }

        public void Clear() => _arcs.Clear();

        /// <summary>Between places on her own body.</summary>
        public void Crackle(int count, float width)
        {
            for (var i = 0; i < count; i++)
                _arcs.Reach(
                    _plates.JointAt(_arcs.Roll()) + Aside() * BesideTheJoint, _plates.JointAt(_arcs.Roll()) + Aside() * BesideTheJoint,
                    width, CrackleTicks, _color, BodyJag);
        }

        /// <summary>All over somebody who was hit.</summary>
        /// <param name="body">The middle of that body.</param>
        public void CrackleOn(Vector3 body, int count, float width)
        {
            for (var i = 0; i < count; i++) _arcs.Reach(OnBody(body), OnBody(body), width, CrackleTicks, _color, BodyJag, lowest: 0f);
        }

        /// <summary>Lines that run off along the floor to all sides.</summary>
        public void AlongTheFloor(Vector3 from, int count, float length, float width, int life)
        {
            from.y = FloorHeight;
            var turned = _arcs.Roll() * 360f;
            for (var i = 0; i < count; i++)
            {
                var way = Quaternion.Euler(0f, turned + 360f * i / count, 0f) * Vector3.forward;
                _arcs.Reach(
                    from, from + way * (length * Mathf.Lerp(ShortestShare, 1f, _arcs.Roll())), width, life, _color, FloorJag,
                    lowest: FloorHeight / 2f, highest: FloorTop);
            }
        }

        public void Ring(Vector3 middle, float from, float to, float width, int life) =>
            _rings.Spread(middle, from, to, width, life);

        public void Crack(Vector3 at, float size, int life) => _cracks.Open(at, size, life);

        /// <summary>To all sides from one place.</summary>
        public void Burst(Vector3 at, int count, float length, float width, int life)
        {
            for (var i = 0; i < count; i++)
                _arcs.Reach(at, at + Aside().normalized * (length * Mathf.Lerp(ShortestShare, 1f, _arcs.Roll())), width, life, _color, BodyJag, lowest: 0f);
        }

        /// <summary>One line, nearly straight, that keeps its width to the end.</summary>
        public void Bolt(Vector3 from, Vector3 to, float width, int life) =>
            _arcs.Reach(from, to, width, life, _color, BoltJag, isPart: true, lowest: FloorHeight / 2f);

        /// <summary>One line that gets thinner toward its end.</summary>
        public void Line(Vector3 from, Vector3 to, float width, int life) =>
            _arcs.Reach(from, to, width, life, _color, Mathf.Min(BodyJag, MostBend / Vector3.Distance(from, to)), lowest: 0f);

        /// <summary>From high up down to the floor, in a zigzag with branches. It is bright once and then only fades.</summary>
        /// <param name="aside">The way it bends, which has to be seen from the camera.</param>
        public void Lightning(Vector3 floor, float top, Vector3 aside, float width, int life)
        {
            floor.y = FloorHeight;
            var from = floor + Vector3.up * top;
            for (var part = 1; part <= LightningParts; part++)
            {
                var to = floor + Vector3.up * (top * (1f - part / (float)LightningParts));
                if (part < LightningParts)
                {
                    var way = (part & 1) == 0 ? aside : -aside;
                    to += way * (LightningZigzag * Mathf.Lerp(ShortestShare, 1f, _arcs.Roll()));
                    _arcs.Reach(
                        to, to + (way + Vector3.down) * (BranchLength * _arcs.Roll()), width * BranchShare, life * 2 / 3, _color, BodyJag,
                        lowest: FloorHeight);
                }

                _arcs.Reach(from, to, width, life, _color, LightningJag, isPart: true, lowest: FloorHeight / 2f);
                from = to;
            }
        }

        private Vector3 OnBody(Vector3 body) => body + Vector3.Scale(Aside(), new Vector3(BodyWidth, BodyHeight, BodyWidth));

        private Vector3 Aside() => new(_arcs.Roll() * 2f - 1f, _arcs.Roll() * 2f - 1f, _arcs.Roll() * 2f - 1f);
    }
}
