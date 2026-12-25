using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The surface of a rock around its middle, worked out once. Big ones are carved out of a block with flat cuts, so
    /// each has other facets and corners. Small ones are a block with cut edges.</summary>
    internal sealed class RockShape
    {
        /// <summary>How often the picture of the rock fits into a meter.</summary>
        private const float TilesPerMeter = 1f;

        private const int Sides = 6;
        private const int BlockCorners = 8;

        /// <summary>The higher, the sharper the edges between two cuts.</summary>
        private const float Sharpness = 34f;
        private const float Tilt = 0.045f;
        private const float Waviness = 0.012f;

        /// <summary>Of a small rock, which is 1 wide before it gets its size.</summary>
        private const float CutEdge = 0.1f;
        private const float CrookedCorner = 0.24f;

        private RockShape(Vector3 size, Vector3[] places, Vector3[] normals, Vector2[] uvs, ushort[] triangles)
        {
            Size = size;
            Places = places;
            Normals = normals;
            Uvs = uvs;
            Triangles = triangles;
        }

        /// <summary>In meters.</summary>
        public Vector3 Size { get; }
        public Vector3[] Places { get; }
        public Vector3[] Normals { get; }
        public Vector2[] Uvs { get; }
        public ushort[] Triangles { get; }

        /// <param name="cells">Squares along each edge.</param>
        /// <param name="cuts">How many corners and edges are knocked off: first the eight corners, then edges. With all of them cut
        /// deep it is a boulder, with few a block.</param>
        /// <param name="deepest">How much a cut takes away at most, as a share of the way to the corner.</param>
        /// <param name="taper">How much narrower the bottom is, in degrees on the left and the right side. For a keystone.</param>
        public static RockShape Carve(uint seed, Vector3 size, int cells, int cuts, float deepest, float taper = 0f)
        {
            var dice = new Dice(seed);
            var half = size / 2f;
            var planes = new List<Vector3>();
            for (var side = 0; side < Sides; side++)
            {
                var outward = SideOf(side);
                var normal = outward + dice.Aside() * Tilt;
                if (side / 2 == 0) normal += Vector3.down * Mathf.Tan(taper * Mathf.Deg2Rad);
                planes.Add(PlaneOf(normal, Vector3.Dot(Vector3.Scale(outward, outward), half)));
            }

            for (var i = 0; i < cuts; i++)
            {
                // By the bits of its number, so that no corner is left out.
                var number = i * 3;
                var corner = new Vector3((number & 1) == 0 ? -1f : 1f, (number & 2) == 0 ? -1f : 1f, (number & 4) == 0 ? -1f : 1f);
                var isEdge = i >= BlockCorners;
                if (isEdge) corner[i % 3] = 0f;
                var normal = new Vector3(corner.x / size.x, corner.y / size.y, corner.z / size.z).normalized + dice.Aside() * 0.3f;
                normal.Normalize();
                var toCorner = Mathf.Abs(normal.x) * half.x + Mathf.Abs(normal.y) * half.y + Mathf.Abs(normal.z) * half.z;
                planes.Add(PlaneOf(normal, toCorner * (1f - dice.Between(0.55f, 1f) * (isEdge ? deepest * 0.7f : deepest))));
            }

            var rows = cells + 1;
            var count = Sides * rows * rows;
            var places = new Vector3[count];
            var normals = new Vector3[count];
            var uvs = new Vector2[count];
            var triangles = new List<ushort>();
            var phase = dice.Aside() * 7f;
            for (var side = 0; side < Sides; side++)
            {
                var (across, along) = AxesOf(side);
                var shift = new Vector2(dice.Roll(), dice.Roll());
                for (var row = 0; row < rows; row++)
                {
                    for (var column = 0; column < rows; column++)
                    {
                        // Closer together near the edges, where the shape bends.
                        var x = Mathf.Sin((column / (float)cells - 0.5f) * Mathf.PI);
                        var y = Mathf.Sin((row / (float)cells - 0.5f) * Mathf.PI);
                        var way = Vector3.Scale(SideOf(side) + across * x + along * y, half).normalized;
                        var index = (side * rows + row) * rows + column;
                        var place = Meet(planes, way, out normals[index]);
                        place *= 1f + Waviness * (Mathf.Sin(place.x * 13f + phase.x) + Mathf.Sin(place.y * 11f + phase.y) +
                            Mathf.Sin(place.z * 12f + phase.z));
                        places[index] = place;
                        uvs[index] = new Vector2(Vector3.Dot(place, across), Vector3.Dot(place, along)) * TilesPerMeter + shift;
                        if (row == cells || column == cells) continue;

                        AddFacing(triangles, side, index, index + 1, index + rows);
                        AddFacing(triangles, side, index + 1, index + rows + 1, index + rows);
                    }
                }
            }

            return new RockShape(size, places, normals, uvs, triangles.ToArray());
        }

        /// <summary>A crooked block, 1 wide in every direction, with few triangles. It is stretched to the size it needs.</summary>
        public static RockShape Chunk(uint seed)
        {
            const int CornersPerSide = 4;
            var dice = new Dice(seed);
            var crooked = new Vector3[BlockCorners];
            for (var i = 0; i < crooked.Length; i++)
                crooked[i] = new Vector3(dice.Roll(), dice.Roll(), dice.Roll()) * CrookedCorner;

            var places = new Vector3[Sides * CornersPerSide];
            var normals = new Vector3[places.Length];
            var uvs = new Vector2[places.Length];
            // Which of the eight corners of the block each point belongs to.
            var cornerOf = new int[places.Length];
            for (var side = 0; side < Sides; side++)
            {
                var (across, along) = AxesOf(side);
                for (var i = 0; i < CornersPerSide; i++)
                {
                    var index = side * CornersPerSide + i;
                    var x = i is 1 or 2 ? 1f : -1f;
                    var y = i >= 2 ? 1f : -1f;
                    var corner = SideOf(side) + across * x + along * y;
                    cornerOf[index] = (corner.x > 0f ? 1 : 0) + (corner.y > 0f ? 2 : 0) + (corner.z > 0f ? 4 : 0);
                    places[index] = SideOf(side) / 2f + (across * x + along * y) * (0.5f - CutEdge) -
                        Vector3.Scale(corner, crooked[cornerOf[index]]);
                    uvs[index] = new Vector2(Vector3.Dot(places[index], across), Vector3.Dot(places[index], along));
                }

                var first = side * CornersPerSide;
                var normal = Vector3.Cross(places[first + 2] - places[first], places[first + 3] - places[first + 1]).normalized;
                if (Vector3.Dot(normal, SideOf(side)) < 0f) normal = -normal;
                for (var i = 0; i < CornersPerSide; i++) normals[first + i] = normal;
            }

            var triangles = new List<ushort>();
            void Add(int a, int b, int c)
            {
                var faces = Vector3.Dot(
                    Vector3.Cross(places[b] - places[a], places[c] - places[a]), places[a] + places[b] + places[c]) > 0f;
                triangles.Add((ushort)a);
                triangles.Add((ushort)(faces ? b : c));
                triangles.Add((ushort)(faces ? c : b));
            }

            for (var first = 0; first < places.Length; first += CornersPerSide)
            {
                Add(first, first + 1, first + 2);
                Add(first, first + 2, first + 3);
            }

            // Between two sides: the two points of each that sit at the same two corners of the block.
            for (var a = 0; a < places.Length; a++)
            {
                var next = a / CornersPerSide * CornersPerSide + (a + 1) % CornersPerSide;
                for (var side = a / CornersPerSide + 1; side < Sides; side++)
                {
                    var b = PointAt(cornerOf, side * CornersPerSide, CornersPerSide, cornerOf[a]);
                    var other = PointAt(cornerOf, side * CornersPerSide, CornersPerSide, cornerOf[next]);
                    if (b < 0 || other < 0) continue;

                    Add(a, next, other);
                    Add(a, other, b);
                }
            }

            for (var corner = 0; corner < crooked.Length; corner++)
            {
                var a = PointAt(cornerOf, 0, places.Length, corner);
                var b = PointAt(cornerOf, a + 1, places.Length - a - 1, corner);
                Add(a, b, PointAt(cornerOf, b + 1, places.Length - b - 1, corner));
            }

            return new RockShape(Vector3.one, places, normals, uvs, triangles.ToArray());
        }

        private static int PointAt(int[] cornerOf, int first, int count, int corner)
        {
            for (var i = first; i < first + count; i++)
                if (cornerOf[i] == corner) return i;
            return -1;
        }

        /// <summary>A cut as the way it faces, divided by how far it is from the middle.</summary>
        private static Vector3 PlaneOf(Vector3 normal, float distance) => normal.normalized / distance;

        /// <summary>Where a line from the middle leaves the rock. Near the edge of two cuts both count, which rounds it.</summary>
        private static Vector3 Meet(List<Vector3> planes, Vector3 way, out Vector3 normal)
        {
            var sum = 0f;
            normal = Vector3.zero;
            foreach (var plane in planes)
            {
                var closeness = Vector3.Dot(plane, way);
                if (closeness <= 0f) continue;

                var weight = Mathf.Pow(closeness, Sharpness - 1f);
                sum += weight * closeness;
                normal += plane * weight;
            }

            normal.Normalize();
            return way * Mathf.Pow(sum, -1f / Sharpness);
        }

        private static void AddFacing(List<ushort> triangles, int side, int a, int b, int c)
        {
            var (across, along) = AxesOf(side);
            var faces = Vector3.Dot(Vector3.Cross(across, along), SideOf(side)) > 0f;
            triangles.Add((ushort)a);
            triangles.Add((ushort)(faces ? b : c));
            triangles.Add((ushort)(faces ? c : b));
        }

        private static Vector3 SideOf(int side)
        {
            var way = Vector3.zero;
            way[side / 2] = side % 2 == 0 ? 1f : -1f;
            return way;
        }

        private static (Vector3 Across, Vector3 Along) AxesOf(int side) => (side / 2) switch
        {
            0 => (Vector3.forward, Vector3.up),
            1 => (Vector3.right, Vector3.forward),
            _ => (Vector3.right, Vector3.up),
        };
    }
}
