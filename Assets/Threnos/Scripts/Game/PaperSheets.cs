using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Everything of loose paper: the blades, packets and wrapping that something else moves, and the scraps that flutter down and lie there
    /// for a moment. One mesh, one draw, solid. It moves on combat ticks and allocates nothing.
    /// </summary>
    internal sealed class PaperSheets
    {
        private const int PoolSize = 190;

        /// <summary>Blades that are shown on one tick, at the most.</summary>
        private const int MostBlades = 3;

        private const float TickSeconds = 1f / Combat.CombatClock.TicksPerSecond;

        /// <summary>Paper is light, so the air soon stops it, and then it sinks slowly.</summary>
        private const float Weight = 3.4f;
        private const float KeptPerTick = 0.93f;
        private const float Flutter = 0.55f;
        private const float FlutterPerTick = 0.13f;
        private const float FloorHeight = 0.012f;
        private const float ShrinkTicks = 16f;

        private static readonly Vector2[] Corners = { new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f) };

        /// <summary>Far from every edge, so no fold is drawn.</summary>
        private static readonly Vector2 NoCorner = new Vector2(1f / 3f, 1f / 3f);

        private readonly PaperShape[] _scraps =
        {
            PaperShape.Sheet(PaperShape.Paper), PaperShape.Scrap(PaperShape.Paper), PaperShape.Sheet(PaperShape.Shade),
            PaperShape.Scrap(PaperShape.Coral), PaperShape.Sheet(PaperShape.Paper), PaperShape.Scrap(PaperShape.Shade),
            PaperShape.Sheet(PaperShape.Paper), PaperShape.Sheet(PaperShape.Ink), PaperShape.Scrap(PaperShape.Paper),
        };
        private readonly Piece[] _pieces = new Piece[PoolSize];
        private readonly ushort[] _one = { 0, 1, 2 };
        private readonly ushort[] _two = { 0, 1, 2, 0, 2, 3 };
        private readonly WorldMesh _mesh;
        private readonly Dice _dice = new Dice(40961447);
        private int _next;

        public PaperSheets(Transform parent, Material material)
        {
            Blade = PaperShape.Blade();
            var most = PoolSize * _scraps[0].Places.Length + MostBlades * Blade.Places.Length + PaperPacket.MostCorners +
                PaperWrap.MostCorners;
            _mesh = new WorldMesh(parent, "Loose paper", material, most, most, castsShadow: true);
        }

        public PaperShape Blade { get; }

        /// <summary>How many scraps there are.</summary>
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

        /// <summary>How many blades and folds were shown on this tick.</summary>
        internal int Shown { get; private set; }

        public void Clear()
        {
            for (var i = 0; i < PoolSize; i++) _pieces[i].Left = 0f;
            Shown = 0;
            _mesh.Hide();
        }

        /// <summary>Moves the scraps. Call first on each tick, then show the rest, then <see cref="Upload"/>.</summary>
        /// <param name="pace">How much of a tick passes: less in slow motion and while a hit freezes the fight.</param>
        public void Tick(float pace)
        {
            _mesh.Clear();
            Shown = 0;
            for (var i = 0; i < PoolSize; i++)
                if (_pieces[i].Left > 0f) Move(ref _pieces[i], pace);
        }

        /// <summary>Shows a blade for this tick only.</summary>
        public void Show(PaperShape shape, in Pose pose, float size)
        {
            Shown++;
            Draw(shape, pose, size);
        }

        /// <summary>One fold for this tick only, with its edges a little lighter. Clockwise as seen from its front.</summary>
        public void Add(Vector3 a, Vector3 b, Vector3 c, Color32 color)
        {
            if (!_mesh.HasRoomFor(3, 3)) return;

            Shown++;
            _mesh.AddTriangles(_one, _mesh.VertexCount);
            _mesh.AddVertex(a, Vector3.up, color, Corners[0]);
            _mesh.AddVertex(b, Vector3.up, color, Corners[1]);
            _mesh.AddVertex(c, Vector3.up, color, Corners[2]);
        }

        /// <summary>Four corners of one color for this tick only, without edges: something painted on a fold.</summary>
        public void AddFlat(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color)
        {
            if (!_mesh.HasRoomFor(4, 6)) return;

            _mesh.AddTriangles(_two, _mesh.VertexCount);
            _mesh.AddVertex(a, Vector3.up, color, NoCorner);
            _mesh.AddVertex(b, Vector3.up, color, NoCorner);
            _mesh.AddVertex(c, Vector3.up, color, NoCorner);
            _mesh.AddVertex(d, Vector3.up, color, NoCorner);
        }

        /// <summary>Scraps off a blow or a burst.</summary>
        /// <param name="way">Where most of them go.</param>
        /// <param name="spread">0 sends all of them the same way, 1 nearly everywhere.</param>
        /// <param name="size">Of the largest one, in meters.</param>
        /// <param name="speed">Of the fastest one, in meters a second.</param>
        /// <param name="apart">Meters around the place in which they start.</param>
        public void Scatter(Vector3 at, Vector3 way, float spread, int count, float size, float speed, int life = 70,
            float apart = 0.09f)
        {
            way = way.normalized;
            for (var i = 0; i < count; i++)
            {
                ref var piece = ref _pieces[_next];
                var aside = _dice.Aside();
                piece.Shape = _next % _scraps.Length;
                _next = (_next + 1) % PoolSize;
                piece.Pose = new Pose(at + aside * apart, Quaternion.Euler(aside * 180f));
                piece.Velocity = (way + aside * spread).normalized * (speed * _dice.Between(0.35f, 1f));
                piece.Axis = _dice.Aside().normalized;
                piece.Spin = _dice.Between(4f, 17f);
                piece.Size = size * _dice.Between(0.45f, 1f);
                piece.Phase = _dice.Between(0f, 6.28f);
                piece.Left = life * _dice.Between(0.7f, 1f);
            }
        }

        /// <summary>A few sheets fly in from all sides and meet in one place.</summary>
        /// <param name="ticks">Until they are there.</param>
        public void Gather(Vector3 at, int count, float from, float size, float ticks)
        {
            for (var i = 0; i < count; i++)
            {
                ref var piece = ref _pieces[_next];
                var aside = _dice.Aside() * from;
                piece.Shape = _next % _scraps.Length;
                _next = (_next + 1) % PoolSize;
                piece.Pose = new Pose(at + aside, Quaternion.Euler(aside * 360f));
                // The air stops them on the way, so they set out faster.
                var way = (1f - Mathf.Pow(KeptPerTick, ticks)) / (1f - KeptPerTick) * TickSeconds;
                piece.Velocity = -aside / way;
                piece.Axis = _dice.Aside().normalized;
                piece.Spin = _dice.Between(8f, 20f);
                piece.Size = size * _dice.Between(0.6f, 1f);
                piece.Phase = 0f;
                piece.Left = ticks;
            }
        }

        public void Upload()
        {
            for (var i = 0; i < PoolSize; i++)
            {
                ref var piece = ref _pieces[i];
                if (piece.Left > 0f) Draw(_scraps[piece.Shape], piece.Pose, piece.Size * Mathf.Clamp01(piece.Left / ShrinkTicks));
            }

            _mesh.Upload();
        }

        public void Dispose() => _mesh.Dispose();

        private static void Move(ref Piece piece, float pace)
        {
            piece.Left -= pace;
            if (piece.Pose.position.y <= FloorHeight) return;

            piece.Phase += FlutterPerTick * pace;
            piece.Velocity *= Mathf.Pow(KeptPerTick, pace);
            piece.Velocity.y -= Weight * TickSeconds * pace;
            var sway = new Vector3(Mathf.Cos(piece.Phase), 0f, Mathf.Sin(piece.Phase * 0.8f)) * Flutter;
            piece.Pose.position += (piece.Velocity + sway) * (TickSeconds * pace);
            piece.Pose.rotation = Quaternion.AngleAxis(piece.Spin * pace, piece.Axis) * piece.Pose.rotation;
            if (piece.Pose.position.y > FloorHeight) return;

            // It lies flat, whichever way it looked.
            piece.Pose.position.y = FloorHeight;
            piece.Pose.rotation = Quaternion.Euler(0f, piece.Pose.rotation.eulerAngles.y, 0f);
        }

        private void Draw(PaperShape shape, in Pose pose, float size)
        {
            // Rather one sheet too few than an error in the middle of a fight.
            if (size <= 0f || !_mesh.HasRoomFor(shape.Places.Length, shape.Places.Length)) return;

            for (var i = 0; i < shape.Places.Length; i++)
            {
                if (i % 3 == 0) _mesh.AddTriangles(_one, _mesh.VertexCount);
                _mesh.AddVertex(pose.position + pose.rotation * (shape.Places[i] * size), Vector3.up, shape.Colors[i], Corners[i % 3]);
            }
        }

        private struct Piece
        {
            public Pose Pose;
            public Vector3 Velocity;
            public Vector3 Axis;
            public float Spin;
            public float Size;
            public float Phase;
            public float Left;
            public int Shape;
        }
    }
}
