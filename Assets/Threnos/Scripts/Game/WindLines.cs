using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Air that Oriel's paper pushes away: thin pale lines that run along their way and fade, and rings on the floor. One mesh, one
    /// draw, see-through but small and short. It moves on combat ticks and allocates nothing.</summary>
    internal sealed class WindLines
    {
        private const int MostLines = 44;
        private const int MostRings = 4;
        private const int Points = 12;
        private const int RingSides = 40;
        private const int Corners = MostLines * Points * 2 + MostRings * (RingSides + 1) * 2;
        private const int Indices = (MostLines * (Points - 1) + MostRings * RingSides) * 6;

        private readonly ushort[] _strip = { 0, 1, 2, 1, 3, 2 };
        private readonly Vector3[] _places = new Vector3[MostLines * Points];
        private readonly Stroke[] _lines = new Stroke[MostLines];
        private readonly Stroke[] _rings = new Stroke[MostRings];
        private readonly WorldMesh _mesh;
        private readonly Dice _dice = new Dice(77345119);
        private int _nextLine;
        private int _nextRing;

        public WindLines(Transform parent, Material material) =>
            _mesh = new WorldMesh(parent, "Wind", material, Corners, Indices);

        /// <summary>How many lines and rings there are, with those that begin a little later.</summary>
        internal int Count
        {
            get
            {
                var count = 0;
                foreach (var line in _lines)
                    if (line.IsThere) count++;
                foreach (var ring in _rings)
                    if (ring.IsThere) count++;
                return count;
            }
        }

        public void Clear()
        {
            for (var i = 0; i < MostLines; i++) _lines[i] = default;
            for (var i = 0; i < MostRings; i++) _rings[i] = default;
            _mesh.Hide();
        }

        /// <param name="pace">How much of a tick passes: less in slow motion and while a hit freezes the fight.</param>
        public void Tick(float pace)
        {
            for (var i = 0; i < MostLines; i++) _lines[i].Age += pace;
            for (var i = 0; i < MostRings; i++) _rings[i].Age += pace;
        }

        /// <summary>Away from a place to all sides, each a little bent.</summary>
        /// <param name="first">Where on their way they begin, from 0 to 1.</param>
        /// <param name="wait">Ticks until they begin.</param>
        public void Out(
            Vector3 middle, int count, float length, float width, int life, float strength, float first = 0.25f, int wait = 0)
        {
            for (var i = 0; i < count; i++)
            {
                var around = 2f * Mathf.PI * (i + _dice.Roll()) / count;
                var rise = _dice.Between(-0.4f, 0.8f);
                var way = new Vector3(Mathf.Cos(around) * Mathf.Cos(rise), Mathf.Sin(rise), Mathf.Sin(around) * Mathf.Cos(rise));
                var bend = new Vector3(-way.z, 0f, way.x) * _dice.Between(-0.5f, 0.5f);
                var far = length * _dice.Between(0.6f, 1.2f);
                var line = Begin(width, life, strength, wait);
                for (var k = 0; k < Points; k++)
                {
                    var share = k / (Points - 1f);
                    _places[line + k] = middle + (way * (first + (1f - first) * share) + bend * (share * share)) * far;
                }
            }
        }

        /// <summary>Around something that stands or hangs there.</summary>
        public void Around(Vector3 middle, float radius, float height, float width, int life, float strength, float turns, int wait = 0)
        {
            var from = _dice.Between(0f, 2f * Mathf.PI);
            var line = Begin(width, life, strength, wait);
            for (var k = 0; k < Points; k++)
            {
                var share = k / (Points - 1f);
                var around = from + turns * 2f * Mathf.PI * share;
                _places[line + k] = middle +
                    new Vector3(radius * Mathf.Cos(around), height * (share - 0.5f), radius * Mathf.Sin(around));
            }
        }

        /// <summary>From one place to another.</summary>
        /// <param name="rise">How many meters it bends up on its way.</param>
        public void Along(Vector3 from, Vector3 to, float rise, float width, int life, float strength, int wait = 0)
        {
            var line = Begin(width, life, strength, wait);
            for (var k = 0; k < Points; k++)
            {
                var share = k / (Points - 1f);
                _places[line + k] = Vector3.Lerp(from, to, share) + Vector3.up * (rise * 4f * share * (1f - share));
            }
        }

        /// <summary>A ring that grows over the floor.</summary>
        public void Ring(Vector3 middle, float from, float to, float width, int life, float strength, int wait = 0)
        {
            ref var ring = ref _rings[_nextRing];
            _nextRing = (_nextRing + 1) % MostRings;
            ring = new Stroke { Middle = middle, From = from, To = to, Width = width, Life = life, Strength = strength, Age = -wait };
        }

        public void Upload()
        {
            _mesh.Clear();
            for (var i = 0; i < MostLines; i++)
                if (_lines[i].IsSeen) DrawLine(i);
            for (var i = 0; i < MostRings; i++)
                if (_rings[i].IsSeen) DrawRing(_rings[i]);
            _mesh.Upload();
        }

        public void Dispose() => _mesh.Dispose();

        /// <returns>Where its places begin.</returns>
        private int Begin(float width, int life, float strength, int wait)
        {
            var line = _nextLine;
            _nextLine = (_nextLine + 1) % MostLines;
            _lines[line] = new Stroke { Width = width, Life = life, Strength = strength, Age = -wait };
            return line * Points;
        }

        private void DrawLine(int index)
        {
            var line = _lines[index];
            var age = line.Age / line.Life;
            // Its front runs ahead, and the end follows it out.
            var head = 1f - Mathf.Pow(1f - Mathf.Min(1f, age * 1.6f), 2f);
            var tail = Mathf.Max(0f, age * 1.5f - 0.5f);
            var first = index * Points;
            var corner = _mesh.VertexCount;
            for (var k = 0; k < Points; k++)
            {
                // Always all points, drawn together to the part that is seen, so a line runs smoothly.
                var share = Mathf.Lerp(tail, head, k / (Points - 1f));
                var at = share * (Points - 1);
                var before = Mathf.Min((int)at, Points - 2);
                var from = _places[first + before];
                var way = _places[first + before + 1] - from;
                var strength = line.Strength * (1f - age) * Mathf.Sin(Mathf.PI * k / (Points - 1f));
                AddPair(from + way * (at - before), way, line.Width * 0.5f, strength);
                if (k > 0) _mesh.AddTriangles(_strip, corner + (k - 1) * 2);
            }
        }

        private void AddPair(Vector3 place, Vector3 way, float aside, float strength)
        {
            var color = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(strength)));
            _mesh.AddVertex(place, way, color, new Vector2(-aside, -1f));
            _mesh.AddVertex(place, way, color, new Vector2(aside, 1f));
        }

        private void DrawRing(in Stroke ring)
        {
            var age = ring.Age / ring.Life;
            var radius = Mathf.Lerp(ring.From, ring.To, 1f - Mathf.Pow(1f - age, 2.2f));
            var strength = ring.Strength * Mathf.Pow(1f - age, 1.3f);
            var edge = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(strength)));
            var gone = new Color32(255, 255, 255, 0);
            var corner = _mesh.VertexCount;
            for (var i = 0; i <= RingSides; i++)
            {
                var around = 2f * Mathf.PI * i / RingSides;
                var way = new Vector3(Mathf.Cos(around), 0f, Mathf.Sin(around));
                _mesh.AddVertex(ring.Middle + way * Mathf.Max(0f, radius - ring.Width), way, gone, Vector2.zero);
                _mesh.AddVertex(ring.Middle + way * radius, way, edge, Vector2.zero);
                if (i > 0) _mesh.AddTriangles(_strip, corner + (i - 1) * 2);
            }
        }

        private struct Stroke
        {
            public Vector3 Middle;
            public float From;
            public float To;
            public float Width;
            public float Strength;
            public float Life;
            public float Age;

            public readonly bool IsThere => Age < Life;
            public readonly bool IsSeen => Age >= 0f && Age < Life;
        }
    }
}
