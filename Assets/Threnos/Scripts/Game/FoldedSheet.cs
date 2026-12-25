using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>A sheet of paper beside the power bar, for a fighter with a decoy. Three shapes: a folded packet when the decoy can be
    /// folded, a small standing figure while it is out, and an open sheet that folds up slowly until the next one.</summary>
    [UxmlElement]
    internal sealed partial class FoldedSheet : VisualElement
    {
        private const float EdgeWidth = 3f;

        // Everything is drawn in shares of the element's size, from its upper left corner.
        private static readonly Vector2[] Sheet = { new(0.08f, 0.12f), new(0.92f, 0.12f), new(0.92f, 0.88f), new(0.08f, 0.88f) };
        private static readonly Vector2[] Packet = { new(0.5f, 0.06f), new(0.94f, 0.5f), new(0.5f, 0.94f), new(0.06f, 0.5f) };
        private static readonly Vector2[] PacketFlap = { new(0.06f, 0.5f), new(0.94f, 0.5f), new(0.5f, 0.72f) };
        private static readonly Vector2[] FigureHead = { new(0.5f, 0.02f), new(0.62f, 0.14f), new(0.5f, 0.28f), new(0.38f, 0.14f) };
        private static readonly Vector2[] FigureBody = { new(0.22f, 0.3f), new(0.78f, 0.3f), new(0.64f, 0.62f), new(0.36f, 0.62f) };
        private static readonly Vector2[] FigureLeft = { new(0.36f, 0.62f), new(0.5f, 0.62f), new(0.34f, 0.98f), new(0.22f, 0.98f) };
        private static readonly Vector2[] FigureRight = { new(0.5f, 0.62f), new(0.64f, 0.62f), new(0.78f, 0.98f), new(0.66f, 0.98f) };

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

        /// <summary>How far the next sheet is folded, from 0 to 1. With 1 the decoy can be folded.</summary>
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

        /// <summary>Whether the decoy stands in the arena.</summary>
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

        /// <summary>Call once per combat tick.</summary>
        public void Tick(FighterState side)
        {
            IsOut = side.Decoy.Stands;
            Share = IsOut ? 0f : 1f - side.Decoy.RestLeft / (float)side.Data.Decoy.Rest;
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
            if (_isOut) DrawFigure(painter);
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

        private void DrawFigure(Painter2D painter)
        {
            Fill(painter, FigureHead, _paper);
            Fill(painter, FigureBody, _paper);
            Fill(painter, FigureLeft, _paper);
            Fill(painter, FigureRight, _paper);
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
