using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// A folded packet: six sides in three belts that are turned against each other, a brush stroke around it and pointed folds at the top.
    /// Its folds can still be on their way, and they can stand open so that the coral inside shows. Small it is the bomb in her hand, large
    /// it holds the whole opponent.
    /// </summary>
    internal sealed class PaperPacket
    {
        /// <summary>The most corners one can have.</summary>
        public const int MostCorners = 3 * (2 * FaceCount + 2 * StrokePieces + 2 * TipFolds);

        private const int Sides = 6;
        private const int FaceCount = 6 * Sides;
        private const int StrokePieces = 44;
        private const int TipFolds = 5;

        /// <summary>The coral inside is a little smaller than the paper around it.</summary>
        private const float InsideSize = 0.93f;
        private const float StrokeWidth = 0.115f;
        private const float StrokeLift = 0.012f;

        /// <summary>Height, width and turn of each belt. The middle is 0, and 1 is the size.</summary>
        private static readonly Vector3[] Belts =
        {
            new Vector3(-1f, 0f, 0f), new Vector3(-0.52f, 0.6f, 0f), new Vector3(0.02f, 0.8f, 0.5f), new Vector3(0.55f, 0.56f, 0f),
            new Vector3(1f, 0f, 0f),
        };

        private readonly Face[] _faces;
        private readonly Mark[] _marks;

        public PaperPacket()
        {
            _faces = MakeFaces();
            _marks = MakeStroke(_faces);
        }

        /// <param name="turn">Its tip is up.</param>
        /// <param name="size">In meters, from the middle to the tip without its folds.</param>
        /// <param name="gap">How far the folds stand open, from 0 to about 1.</param>
        /// <param name="closed">Below 1 the folds are still on their way.</param>
        /// <param name="stretch">How much taller it is than wide.</param>
        public void Show(PaperSheets sheets, Vector3 middle, Quaternion turn, float size, float gap, float closed, float stretch = 1f)
        {
            var frame = new Frame(middle, turn, size, stretch);
            if (closed > 0.6f)
                foreach (var face in _faces)
                    sheets.Add(
                        frame.At(face.A * InsideSize), frame.At(face.B * InsideSize), frame.At(face.C * InsideSize), PaperShape.Coral);

            for (var i = 0; i < _faces.Length; i++)
            {
                // They do not all arrive at once.
                var arrived = Mathf.SmoothStep(0f, 1f, closed * 1.6f - 0.6f * (i * 7 % FaceCount) / FaceCount);
                if (arrived <= 0.01f) continue;

                ref readonly var face = ref _faces[i];
                var tilt = Quaternion.AngleAxis(gap * (i % 2 == 0 ? 31f : 51f), face.Edge);
                var fold = new Fold(face, tilt, gap, arrived);
                sheets.Add(frame.At(fold.Of(face.A)), frame.At(fold.Of(face.B)), frame.At(fold.Of(face.C)), face.Color);
                for (var k = face.FirstMark; k < face.MarksEnd; k++)
                {
                    ref readonly var mark = ref _marks[k];
                    sheets.AddFlat(
                        frame.At(fold.Of(mark.A)), frame.At(fold.Of(mark.B)), frame.At(fold.Of(mark.C)), frame.At(fold.Of(mark.D)),
                        PaperShape.Ink);
                }
            }

            ShowTip(sheets, frame, gap, Mathf.SmoothStep(0f, 1f, (closed - 0.75f) / 0.25f));
        }

        /// <summary>Pointed folds that stand up, like her shoulders. They tell it from an egg.</summary>
        private static void ShowTip(PaperSheets sheets, in Frame frame, float gap, float up)
        {
            if (up <= 0f) return;

            for (var i = 0; i < TipFolds; i++)
            {
                var around = 2f * Mathf.PI * i / TipFolds + 0.3f;
                var way = new Vector3(Mathf.Cos(around), 0f, Mathf.Sin(around));
                var side = new Vector3(-way.z, 0f, way.x) * 0.13f;
                var foot = Vector3.up * 0.8f + way * 0.1f;
                var point = Vector3.up * (0.8f + 0.42f * up + 0.05f * (i % 2)) + way * (0.3f + 0.25f * gap);
                var middle = frame.At(Vector3.up * 0.88f + way * 0.2f);
                sheets.Add(frame.At(foot + side), middle, frame.At(point), PaperShape.WithCoralBack(PaperShape.Paper));
                sheets.Add(middle, frame.At(foot - side), frame.At(point), PaperShape.WithCoralBack(PaperShape.Shade));
            }
        }

        private static Face[] MakeFaces()
        {
            var faces = new List<Face>(FaceCount);
            for (var belt = 0; belt < Belts.Length - 1; belt++)
            {
                for (var side = 0; side < Sides; side++)
                {
                    Vector3 low = CornerOf(belt, side), lowNext = CornerOf(belt, side + 1);
                    Vector3 high = CornerOf(belt + 1, side), highNext = CornerOf(belt + 1, side + 1);
                    if (belt == 0) Add(low, highNext, high);
                    else if (belt == Belts.Length - 2) Add(low, lowNext, high);
                    else if (Belts[belt + 1].z > Belts[belt].z)
                    {
                        Add(low, lowNext, high);
                        Add(high, lowNext, highNext);
                    }
                    else
                    {
                        Add(low, lowNext, highNext);
                        Add(low, highNext, high);
                    }

                    void Add(Vector3 a, Vector3 b, Vector3 c) =>
                        faces.Add(new Face(a, b, c, (side + belt) % 2 == 0 ? PaperShape.Paper : PaperShape.Shade));
                }
            }

            return faces.ToArray();
        }

        private static Vector3 CornerOf(int belt, int side)
        {
            var around = 2f * Mathf.PI * (side + Belts[belt].z) / Sides;
            return new Vector3(Belts[belt].y * Mathf.Cos(around), Belts[belt].x, Belts[belt].y * Mathf.Sin(around));
        }

        /// <summary>One brush stroke across the folds, cut into the pieces that lie on each of them.</summary>
        private static Mark[] MakeStroke(Face[] faces)
        {
            var marks = new List<Mark>();
            for (var face = 0; face < faces.Length; face++)
            {
                faces[face].FirstMark = marks.Count;
                for (var piece = 0; piece < StrokePieces; piece++)
                {
                    float from = piece / (float)StrokePieces, to = (piece + 1) / (float)StrokePieces;
                    Vector3 a = StrokeAt(from, -1f), b = StrokeAt(to, -1f), c = StrokeAt(to, 1f), d = StrokeAt(from, 1f);
                    // A piece belongs to the fold its middle is on.
                    if (faces[face].Meets(a + b + c + d, out _))
                        marks.Add(new Mark(faces[face].Onto(a), faces[face].Onto(b), faces[face].Onto(c), faces[face].Onto(d)));
                }

                faces[face].MarksEnd = marks.Count;
            }

            return marks.ToArray();
        }

        /// <summary>The way from the middle to a point of the stroke, which starts thick and runs out thin.</summary>
        private static Vector3 StrokeAt(float share, float edge)
        {
            var thick = StrokeWidth * Mathf.Min(1f, share * 9f) *
                (1f - 0.8f * Mathf.Pow(Mathf.Max(0f, (share - 0.55f) / 0.45f), 0.8f));
            var around = (95f + 165f * share) * Mathf.Deg2Rad;
            var height = -0.1f + 0.42f * share + 0.05f * Mathf.Sin(share * 9f) + edge * thick;
            return new Vector3(Mathf.Cos(around), height, Mathf.Sin(around));
        }

        /// <summary>Where the packet is.</summary>
        private readonly struct Frame
        {
            private readonly Vector3 _middle;
            private readonly Quaternion _turn;
            private readonly Vector3 _size;

            public Frame(Vector3 middle, Quaternion turn, float size, float stretch)
            {
                _middle = middle;
                _turn = turn;
                _size = new Vector3(size, size * stretch, size);
            }

            public Vector3 At(Vector3 place) => _middle + _turn * Vector3.Scale(place, _size);
        }

        /// <summary>Where a face is while it stands open or is still on its way.</summary>
        private readonly struct Fold
        {
            private readonly Vector3 _hinge;
            private readonly Vector3 _middle;
            private readonly Vector3 _aside;
            private readonly Quaternion _tilt;
            private readonly float _shrunk;
            private readonly float _size;

            public Fold(in Face face, Quaternion tilt, float gap, float arrived)
            {
                _hinge = face.Hinge;
                _middle = face.Middle;
                _tilt = tilt;
                _shrunk = 1f - 0.1f * gap;
                _aside = face.Normal * (0.1f * gap + (1f - arrived) * 0.9f) + Vector3.up * ((1f - arrived) * 0.3f);
                _size = 0.55f + 0.45f * arrived;
            }

            public Vector3 Of(Vector3 place) =>
                (_middle + (_hinge + _tilt * (place - _hinge) - _middle) * _shrunk + _aside) * _size;
        }

        private struct Face
        {
            public readonly Vector3 A;
            public readonly Vector3 B;
            public readonly Vector3 C;
            public readonly Vector3 Hinge;
            public readonly Vector3 Edge;
            public readonly Vector3 Middle;
            public readonly Vector3 Normal;
            public readonly Color32 Color;
            public int FirstMark;
            public int MarksEnd;

            public Face(Vector3 a, Vector3 b, Vector3 c, Color32 color)
            {
                Middle = (a + b + c) / 3f;
                var normal = Vector3.Cross(b - a, c - a).normalized;
                var isOutside = Vector3.Dot(normal, Middle) > 0f;
                A = a;
                B = isOutside ? b : c;
                C = isOutside ? c : b;
                Normal = isOutside ? normal : -normal;
                Hinge = (a + b) * 0.5f;
                Edge = (b - a).normalized;
                Color = PaperShape.WithCoralBack(color);
                FirstMark = MarksEnd = 0;
            }

            /// <summary>Whether somebody who looks this way from the middle looks at this face.</summary>
            public readonly bool Meets(Vector3 way, out Vector3 place)
            {
                place = default;
                var toward = Vector3.Dot(Normal, way);
                if (toward <= 1e-6f) return false;

                place = way * (Vector3.Dot(Normal, A) / toward);
                return IsInside(A, B, place) && IsInside(B, C, place) && IsInside(C, A, place);
            }

            /// <summary>The same way, on the plane of this face and a little above it.</summary>
            public readonly Vector3 Onto(Vector3 way) =>
                way * (Vector3.Dot(Normal, A) / Mathf.Max(0.05f, Vector3.Dot(Normal, way))) + Normal * StrokeLift;

            private readonly bool IsInside(Vector3 from, Vector3 to, Vector3 place) =>
                Vector3.Dot(Vector3.Cross(to - from, place - from), Normal) >= -1e-6f;
        }

        private readonly struct Mark
        {
            public readonly Vector3 A;
            public readonly Vector3 B;
            public readonly Vector3 C;
            public readonly Vector3 D;

            public Mark(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                A = a;
                B = b;
                C = c;
                D = d;
            }
        }
    }
}
