using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>A sheet of paper beside the power bar, for a fighter with a bomb. Three shapes: a folded packet when a bomb can be
    /// thrown, a packet with open folds while one is out, and an open sheet that folds up slowly until the next one.</summary>
    [UxmlElement]
    internal sealed partial class FoldedSheet : VisualElement, IFighterSign
    {
        private const float EdgeWidth = 3f;

        // Everything is drawn in shares of the element's size, from its upper left corner.
        private static readonly Vector2[] Sheet = { new(0.08f, 0.12f), new(0.92f, 0.12f), new(0.92f, 0.88f), new(0.08f, 0.88f) };
        private static readonly Vector2[] Packet = { new(0.5f, 0.06f), new(0.94f, 0.5f), new(0.5f, 0.94f), new(0.06f, 0.5f) };
        private static readonly Vector2[] PacketFlap = { new(0.06f, 0.5f), new(0.94f, 0.5f), new(0.5f, 0.72f) };
        private static readonly Vector2[] Burst =
        {
            new(0.5f, 0f), new(0.62f, 0.28f), new(0.93f, 0.12f), new(0.76f, 0.44f), new(1f, 0.64f), new(0.7f, 0.68f), new(0.66f, 1f),
            new(0.46f, 0.74f), new(0.14f, 0.92f), new(0.24f, 0.6f), new(0f, 0.4f), new(0.3f, 0.34f), new(0.24f, 0.06f), new(0.42f, 0.24f),
        };
        private static readonly Vector2[] Core = { new(0.5f, 0.3f), new(0.7f, 0.5f), new(0.5f, 0.7f), new(0.3f, 0.5f) };

        private static readonly CustomStyleProperty<Color> PaperColor = new("--sheet-paper");
        private static readonly CustomStyleProperty<Color> InsideColor = new("--sheet-inside");
        private static readonly CustomStyleProperty<Color> DarkColor = new("--sheet-dark");
        private static readonly CustomStyleProperty<Color> EdgeColor = new("--sheet-edge");

        private readonly Vector2[] _flap = new Vector2[3];
        private Color _paper;
        private Color _inside;
        private Color _dark;
        private Color _edge;
        private float _share = 1f;
        private bool _isOut;

        public FoldedSheet()
        {
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ => ReadColors());
        }

        /// <summary>How far the next sheet is folded, from 0 to 1. With 1 a bomb can be thrown.</summary>
        [UxmlAttribute]
        public float Share
        {
            get => _share;
            set
            {
                if (value == _share) return;

                _share = value;
                MarkDirtyRepaint();
            }
        }

        /// <summary>Whether a bomb is out.</summary>
        [UxmlAttribute]
        public bool IsOut
        {
            get => _isOut;
            set
            {
                if (value == _isOut) return;

                _isOut = value;
                MarkDirtyRepaint();
            }
        }

        public void Reset(FighterState side) => Tick(side);

        public void Tick(FighterState side)
        {
            IsOut = side.Bomb.IsOut;
            Share = IsOut ? 0f : 1f - side.Bomb.RestLeft / (float)side.Data.Bomb.Rest;
        }

        private void ReadColors()
        {
            customStyle.TryGetValue(PaperColor, out _paper);
            customStyle.TryGetValue(InsideColor, out _inside);
            customStyle.TryGetValue(DarkColor, out _dark);
            customStyle.TryGetValue(EdgeColor, out _edge);
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            painter.lineWidth = EdgeWidth;
            painter.lineJoin = LineJoin.Round;
            if (_isOut) DrawBurst(painter);
            else if (_share >= 1f) DrawPacket(painter);
            else DrawFolding(painter);
        }

        private void DrawPacket(Painter2D painter)
        {
            Fill(painter, Packet, _paper);
            Fill(painter, PacketFlap, _inside);
            Trace(painter, Packet);
            painter.strokeColor = _paper;
            painter.Stroke();
        }

        private void DrawBurst(Painter2D painter)
        {
            Fill(painter, Burst, _inside);
            Fill(painter, Core, _paper);
        }

        /// <summary>One corner comes over and covers more and more of the sheet.</summary>
        private void DrawFolding(Painter2D painter)
        {
            Fill(painter, Sheet, _dark);
            _flap[0] = Sheet[3];
            _flap[1] = Vector2.Lerp(Sheet[3], Sheet[0], _share);
            _flap[2] = Vector2.Lerp(Sheet[3], Sheet[2], _share);
            Fill(painter, _flap, _paper);
            Trace(painter, Sheet);
            painter.strokeColor = _edge;
            painter.Stroke();
        }

        private void Fill(Painter2D painter, Vector2[] corners, Color color)
        {
            Trace(painter, corners);
            painter.fillColor = color;
            painter.Fill();
        }

        private void Trace(Painter2D painter, Vector2[] corners)
        {
            painter.BeginPath();
            painter.MoveTo(At(corners[0]));
            for (var i = 1; i < corners.Length; i++) painter.LineTo(At(corners[i]));
            painter.ClosePath();
        }

        private Vector2 At(Vector2 share) => new(share.x * layout.width, share.y * layout.height);
    }
}
