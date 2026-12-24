using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>A small lantern beside the power bar. Its flame grows with the power, as in the lantern on the body, and with
    /// all of it the light breaks out at the sides: the finisher is ready. It is read by its shape, not only by its color.</summary>
    [UxmlElement]
    internal sealed partial class PowerLantern : VisualElement
    {
        private const float GlidePerTick = 0.05f;
        private const float IronWidth = 3f;

        // Everything is drawn in shares of the element's size, from its upper left corner.
        private const float Middle = 0.5f;
        private const float RingTop = 0.1f;
        private const float RingRadius = 0.08f;
        private const float FlameFoot = 0.82f;
        private const float LowestFlame = 0.1f;
        private const float HighestFlame = 0.48f;
        private const float ThinnestFlame = 0.06f;
        private const float WidestFlame = 0.2f;
        private const float CoreShare = 0.5f;
        private const float RayFrom = 0.42f;
        private const float RayTo = 0.56f;
        private const float RayRise = 0.13f;
        private const float RayHeight = 0.57f;
        private const int RaysAside = 3;

        private static readonly Vector2[] Cap = { new(0.38f, 0.18f), new(0.62f, 0.18f), new(0.76f, 0.3f), new(0.24f, 0.3f) };
        private static readonly Vector2[] Glass =
        {
            new(0.28f, 0.3f), new(0.72f, 0.3f), new(0.8f, 0.58f), new(0.68f, 0.86f), new(0.32f, 0.86f), new(0.2f, 0.58f)
        };
        private static readonly Vector2[] Foot = { new(0.28f, 0.86f), new(0.72f, 0.86f), new(0.78f, 0.97f), new(0.22f, 0.97f) };

        private static readonly CustomStyleProperty<Color> GlassColor = new("--lantern-glass");
        private static readonly CustomStyleProperty<Color> IronColor = new("--lantern-iron");
        private static readonly CustomStyleProperty<Color> FlameColor = new("--lantern-flame");
        private static readonly CustomStyleProperty<Color> CoreColor = new("--lantern-core");

        private Color _glass;
        private Color _iron;
        private Color _flame;
        private Color _core;
        private float _share;

        public PowerLantern()
        {
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ => ReadColors());
        }

        /// <summary>How much power it shows, from 0 to 1.</summary>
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

        /// <summary>Whether the light breaks out.</summary>
        public bool IsFull => _share >= 1f;

        public void Reset(FighterState side) => Share = ShareOf(side);

        /// <summary>Call once per combat tick.</summary>
        public void Tick(FighterState side) => Share = Mathf.MoveTowards(_share, ShareOf(side), GlidePerTick);

        private static float ShareOf(FighterState side) => side.Power / (float)side.Data.MaxPower;

        private void ReadColors()
        {
            customStyle.TryGetValue(GlassColor, out _glass);
            customStyle.TryGetValue(IronColor, out _iron);
            customStyle.TryGetValue(FlameColor, out _flame);
            customStyle.TryGetValue(CoreColor, out _core);
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            painter.lineWidth = IronWidth;
            painter.lineJoin = LineJoin.Round;
            painter.lineCap = LineCap.Round;
            painter.strokeColor = _iron;

            painter.BeginPath();
            painter.Arc(At(Middle, RingTop), RingRadius * layout.width, 0f, 360f);
            painter.Stroke();

            Trace(painter, Glass);
            painter.fillColor = _glass;
            painter.Fill();
            FillFlame(painter, 1f, _flame);
            FillFlame(painter, CoreShare, _core);
            Trace(painter, Glass);
            painter.Stroke();
            painter.fillColor = _iron;
            Trace(painter, Cap);
            painter.Fill();
            Trace(painter, Foot);
            painter.Fill();
            if (IsFull) DrawRays(painter);
        }

        /// <summary>A drop: round at the foot, with one tip.</summary>
        private void FillFlame(Painter2D painter, float size, Color color)
        {
            var height = Mathf.Lerp(LowestFlame, HighestFlame, _share) * size;
            var width = Mathf.Lerp(ThinnestFlame, WidestFlame, _share) * size;
            var tip = At(Middle, FlameFoot - height);
            painter.BeginPath();
            painter.MoveTo(tip);
            painter.BezierCurveTo(
                At(Middle + width * 0.3f, FlameFoot - height * 0.6f), At(Middle + width * 1.6f, FlameFoot), At(Middle, FlameFoot));
            painter.BezierCurveTo(
                At(Middle - width * 1.6f, FlameFoot), At(Middle - width * 0.3f, FlameFoot - height * 0.6f), tip);
            painter.ClosePath();
            painter.fillColor = color;
            painter.Fill();
        }

        private void DrawRays(Painter2D painter)
        {
            painter.strokeColor = _flame;
            for (var side = -1; side <= 1; side += 2)
            {
                for (var i = 0; i < RaysAside; i++)
                {
                    var slope = i - (RaysAside - 1) / 2f;
                    painter.BeginPath();
                    painter.MoveTo(At(Middle + side * RayFrom, RayHeight + slope * RayRise));
                    painter.LineTo(At(Middle + side * RayTo, RayHeight + slope * RayRise * (RayTo / RayFrom)));
                    painter.Stroke();
                }
            }
        }

        private void Trace(Painter2D painter, Vector2[] corners)
        {
            painter.BeginPath();
            painter.MoveTo(At(corners[0].x, corners[0].y));
            for (var i = 1; i < corners.Length; i++) painter.LineTo(At(corners[i].x, corners[i].y));
            painter.ClosePath();
        }

        private Vector2 At(float right, float down) => new(right * layout.width, down * layout.height);
    }
}
