using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Everything of rock: the big ones that are shown where something holds them, and the pieces that break off, fall, lie there
    /// for a moment and crumble. All of it is one mesh and one draw. It moves on combat ticks and allocates nothing.
    /// </summary>
    internal sealed class Rubble
    {
        private const int PoolSize = 150;
        private const int ShapeCount = 6;

        /// <summary>For the big rocks: the finisher shows the most, a whole arch of nine.</summary>
        private const int BigVertices = 3400;
        private const int BigIndices = 17000;

        private const float TickSeconds = 1f / Combat.CombatClock.TicksPerSecond;

        /// <summary>More than a stone's own weight, or big pieces would seem to float at this size on a phone.</summary>
        private const float Gravity = 15f;
        private const float KeptPerBounce = 0.26f;
        private const float KeptPerSlide = 0.62f;
        private const float LeastBounce = 0.7f;
        private const float Settling = 0.2f;

        /// <summary>From this size on a piece raises dust where it lands and where it crumbles.</summary>
        private const float DustySize = 0.13f;
        private const float DustyFall = 1.6f;
        private const float CrumbleTicks = 18f;
        private const float LightTicks = 45f;

        /// <summary>How far a cut can be from where equal pieces would have it, as a share of a piece.</summary>
        private const float CrookedCut = 0.34f;

        private readonly RockShape[] _shapes = new RockShape[ShapeCount];
        private readonly Piece[] _pieces = new Piece[PoolSize];
        private readonly WorldMesh _mesh;
        private readonly StoneDust _dust;
        private readonly Dice _dice = new Dice(90210773);
        private int _next;

        public Rubble(Transform parent, Material material, StoneDust dust)
        {
            _dust = dust;
            for (var i = 0; i < ShapeCount; i++) _shapes[i] = RockShape.Chunk((uint)(7919 * (i + 1)));
            _mesh = new WorldMesh(
                parent, "Rubble", material, BigVertices + PoolSize * _shapes[0].Places.Length,
                BigIndices + PoolSize * _shapes[0].Triangles.Length, castsShadow: true);
        }

        /// <summary>How many loose pieces there are.</summary>
        internal int Count
        {
            get
            {
                var count = 0;
                foreach (var piece in _pieces)
                    if (piece.Left > 0f) count++;
                return count;
            }
        }

        /// <summary>How many big rocks were shown on this tick.</summary>
        internal int Shown { get; private set; }

        public void Clear()
        {
            for (var i = 0; i < PoolSize; i++) _pieces[i].Left = 0f;
            Shown = 0;
            _mesh.Hide();
        }

        /// <summary>Moves the loose pieces. Call first on each tick, then show the big rocks, then <see cref="Upload"/>.</summary>
        /// <param name="pace">How much of a tick passes: less in slow motion and while a hit freezes the fight.</param>
        public void Tick(float pace)
        {
            _mesh.Clear();
            Shown = 0;
            for (var i = 0; i < PoolSize; i++)
                if (_pieces[i].Left > 0f) Move(ref _pieces[i], pace);
        }

        /// <summary>Shows a rock for this tick only.</summary>
        /// <param name="light">How much light comes out of its cracks, 0 to 1.</param>
        public void Show(RockShape shape, in Pose pose, float light)
        {
            Shown++;
            Draw(shape, pose, Vector3.one, light, 1f, Vector2.zero, 1f);
        }

        /// <summary>The same for a small rock that is stretched to a size.</summary>
        public void Show(int shape, in Pose pose, Vector3 size, float light)
        {
            Shown++;
            Draw(_shapes[shape % ShapeCount], pose, size, light, 1f, new Vector2(shape * 0.37f, shape * 0.61f), Mean(size));
        }

        public void Upload()
        {
            for (var i = 0; i < PoolSize; i++)
            {
                ref var piece = ref _pieces[i];
                if (piece.Left <= 0f) continue;

                var whole = Mathf.Clamp01(piece.Left / CrumbleTicks);
                Draw(
                    _shapes[i % ShapeCount], piece.Pose, piece.Size * Mathf.Sqrt(whole),
                    piece.Light * Mathf.Clamp01(1f - (piece.Life - piece.Left) / LightTicks), piece.Brightness, piece.Uv, Mean(piece.Size));
            }

            _mesh.Upload();
        }

        /// <summary>One loose piece.</summary>
        /// <param name="velocity">Meters a second.</param>
        /// <param name="spin">Degrees a tick.</param>
        public void Throw(in Pose pose, Vector3 size, Vector3 velocity, float spin, int life, float light)
        {
            ref var piece = ref _pieces[_next];
            _next = (_next + 1) % PoolSize;
            piece.Pose = pose;
            piece.Size = size;
            piece.Velocity = velocity;
            piece.Axis = _dice.Aside().normalized;
            piece.Spin = spin;
            piece.Life = life;
            piece.Left = life;
            piece.Light = light;
            piece.Brightness = _dice.Between(0.82f, 1.08f);
            piece.Uv = new Vector2(_dice.Roll(), _dice.Roll());
            piece.HasLanded = false;
        }

        /// <summary>Breaks a block into pieces that fill the same room, so nothing jumps when it happens.</summary>
        /// <param name="pieces">How many along each of its edges.</param>
        /// <param name="velocity">Of all pieces together.</param>
        /// <param name="burst">How fast they fly apart from the middle, in meters a second.</param>
        public void Shatter(in Pose pose, Vector3 size, Vector3Int pieces, Vector3 velocity, float burst, int life, float light)
        {
            for (var x = 0; x < pieces.x; x++)
            {
                for (var y = 0; y < pieces.y; y++)
                {
                    for (var z = 0; z < pieces.z; z++)
                    {
                        // Every row is cut elsewhere, or it would look like a wall of bricks.
                        var (left, width) = Between(x, pieces.x, y * 5 + z * 3);
                        var (bottom, height) = Between(y, pieces.y, z * 5 + x * 3);
                        var (back, depth) = Between(z, pieces.z, x * 5 + y * 3);
                        var part = Vector3.Scale(size, new Vector3(width, height, depth));
                        var place = Vector3.Scale(size, new Vector3(left + width / 2f, bottom + height / 2f, back + depth / 2f));
                        var outward = pose.rotation * place;
                        var away = (outward.normalized + _dice.Aside() * 0.35f) * (burst * _dice.Between(0.6f, 1.25f));
                        Throw(
                            new Pose(pose.position + outward, pose.rotation), part * _dice.Between(0.9f, 1.05f), velocity + away,
                            _dice.Between(2f, 11f) * Mathf.Min(1f, 0.25f / Mean(part)), Mathf.RoundToInt(life * _dice.Between(0.7f, 1f)), light);
                    }
                }
            }
        }

        /// <summary>Where one of the pieces along an edge begins and how long it is, as shares of the edge.</summary>
        private static (float From, float Length) Between(int piece, int count, int row)
        {
            var from = CutAt(piece, count, row);
            return (from, CutAt(piece + 1, count, row) - from);
        }

        private static float CutAt(int cut, int count, int row)
        {
            var place = cut / (float)count - 0.5f;
            if (cut == 0 || cut == count) return place;
            return place + Mathf.Sin(row * 2.4f + cut * 1.7f) * CrookedCut / count;
        }

        /// <summary>Small splinters off a blow.</summary>
        /// <param name="way">Where most of them go.</param>
        /// <param name="spread">0 sends all of them the same way, 1 nearly everywhere.</param>
        /// <param name="size">Of the largest one, in meters.</param>
        /// <param name="speed">Of the fastest one, in meters a second.</param>
        public void Grit(Vector3 at, Vector3 way, float spread, int count, float size, float speed)
        {
            way = way.normalized;
            for (var i = 0; i < count; i++)
            {
                var aside = _dice.Aside();
                var share = _dice.Roll();
                var length = size * Mathf.Lerp(1f, 0.35f, share);
                Throw(
                    new Pose(at + aside * 0.06f, Quaternion.Euler(aside * 180f)),
                    new Vector3(length, length * _dice.Between(0.5f, 0.9f), length * _dice.Between(0.6f, 1f)),
                    (way + aside * spread).normalized * (speed * Mathf.Lerp(0.35f, 1f, share)), _dice.Between(8f, 26f),
                    Mathf.RoundToInt(_dice.Between(28f, 58f)), 0.6f);
            }
        }

        public void Dispose() => _mesh.Dispose();

        private void Move(ref Piece piece, float pace)
        {
            var before = piece.Left;
            piece.Left -= pace;
            var isDusty = Mean(piece.Size) >= DustySize;
            if (isDusty && before > CrumbleTicks && piece.Left <= CrumbleTicks)
                _dust.Blow(piece.Pose.position, Vector3.up * 0.2f, Mean(piece.Size) * 3.2f, 34, 0.4f);

            piece.Velocity.y -= Gravity * TickSeconds * pace;
            piece.Pose.position += piece.Velocity * (TickSeconds * pace);
            piece.Pose.rotation = Quaternion.AngleAxis(piece.Spin * pace, piece.Axis) * piece.Pose.rotation;

            var turn = piece.Pose.rotation;
            var tilt = new Vector3((turn * Vector3.right).y, (turn * Vector3.up).y, (turn * Vector3.forward).y);
            var lowest = (Mathf.Abs(tilt.x) * piece.Size.x + Mathf.Abs(tilt.y) * piece.Size.y + Mathf.Abs(tilt.z) * piece.Size.z) / 2f;
            if (piece.Pose.position.y > lowest) return;

            piece.Pose.position.y = lowest;
            if (piece.Velocity.y < 0f)
            {
                if (isDusty && !piece.HasLanded && piece.Velocity.y < -DustyFall)
                    _dust.Blow(
                        new Vector3(piece.Pose.position.x, 0.08f, piece.Pose.position.z), piece.Velocity * 0.15f, Mean(piece.Size) * 3.4f, 32,
                        0.42f);
                piece.HasLanded = true;
                piece.Velocity.y = piece.Velocity.y < -LeastBounce ? -piece.Velocity.y * KeptPerBounce : 0f;
                piece.Velocity.x *= KeptPerSlide;
                piece.Velocity.z *= KeptPerSlide;
                piece.Spin *= KeptPerSlide;
            }

            // Stone does not stay on an edge: it tips over to its nearest flat side.
            var flat = Mathf.Abs(tilt.x) > Mathf.Abs(tilt.y)
                ? Mathf.Abs(tilt.x) > Mathf.Abs(tilt.z) ? Vector3.right * Mathf.Sign(tilt.x) : Vector3.forward * Mathf.Sign(tilt.z)
                : Mathf.Abs(tilt.y) > Mathf.Abs(tilt.z) ? Vector3.up * Mathf.Sign(tilt.y) : Vector3.forward * Mathf.Sign(tilt.z);
            piece.Pose.rotation = Quaternion.Slerp(
                turn, Quaternion.FromToRotation(turn * flat, Vector3.up) * turn, Settling * pace);
        }

        private void Draw(
            RockShape shape, in Pose pose, Vector3 size, float light, float brightness, Vector2 uv, float uvScale)
        {
            // Rather one rock too few than an error in the middle of a fight.
            if (!_mesh.HasRoomFor(shape.Places.Length, shape.Triangles.Length)) return;

            var first = _mesh.VertexCount;
            var right = pose.rotation * Vector3.right;
            var up = pose.rotation * Vector3.up;
            var ahead = pose.rotation * Vector3.forward;
            var color = new Color32((byte)(255f * Mathf.Clamp01(light)), (byte)(200f * brightness), 0, 255);
            for (var i = 0; i < shape.Places.Length; i++)
            {
                var place = shape.Places[i];
                var normal = shape.Normals[i];
                _mesh.AddVertex(
                    pose.position + right * (place.x * size.x) + up * (place.y * size.y) + ahead * (place.z * size.z),
                    right * normal.x + up * normal.y + ahead * normal.z, color, shape.Uvs[i] * uvScale + uv);
            }

            _mesh.AddTriangles(shape.Triangles, first);
        }

        private static float Mean(Vector3 size) => (size.x + size.y + size.z) / 3f;

        private struct Piece
        {
            public Pose Pose;
            public Vector3 Size;
            public Vector3 Velocity;
            public Vector3 Axis;
            public float Spin;
            public float Life;
            public float Left;
            public float Light;
            public float Brightness;
            public Vector2 Uv;
            public bool HasLanded;
        }
    }
}
