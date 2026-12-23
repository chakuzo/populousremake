using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    // Dress each face of the installed hut separately so roofs, walls and braces can
    // still come away on their original damage stage and follow their original pivot.
    internal static class ModelledHut
    {
        private static readonly Color32 Clay = new Color32(199, 166, 123, 255);
        private static readonly Color32 Wood = new Color32(101, 70, 48, 255);
        private static readonly Color32 UnderThatch = new Color32(112, 88, 49, 255);
        private static readonly Color32 Straw = new Color32(177, 145, 77, 255);
        private static readonly Vector4 Solid = new Vector4(0, 0, -1, 0);

        internal static Mesh Build(Mesh source, Vector3[] rest, List<int> groupSizes = null)
        {
            var output = new Builder();
            var uvs = new List<Vector4>();
            source.GetUVs(0, uvs);
            var indices = source.triangles;
            for (int i = 0; i < indices.Length;)
            {
                int first = indices[i];
                int count = i + 5 < indices.Length && indices[i + 3] == first ? 4 : 3;
                int initial = output.Vertices.Count;
                output.Face(rest, uvs, first, count);
                groupSizes?.Add(output.Vertices.Count - initial);
                i += count == 4 ? 6 : 3;
            }
            var mesh = new Mesh { name = source.name + " · reed and timber" };
            mesh.SetVertices(output.Vertices);
            mesh.SetColors(output.Colours);
            mesh.SetUVs(0, output.Coordinates);
            mesh.SetTriangles(output.Indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private sealed class Builder
        {
            internal readonly List<Vector3> Vertices = new List<Vector3>();
            internal readonly List<Color32> Colours = new List<Color32>();
            internal readonly List<Vector4> Coordinates = new List<Vector4>();
            internal readonly List<int> Indices = new List<int>();
            private readonly Vector3[] corners = new Vector3[4];
            private int count;
            private Vector3 normal, across;
            private float low, high;

            internal void Face(Vector3[] rest, List<Vector4> uvs, int first, int sides)
            {
                count = sides;
                low = high = rest[first].y;
                for (int i = 0; i < count; i++)
                {
                    corners[i] = rest[first+i];
                    low = Mathf.Min(low, corners[i].y);
                    high = Mathf.Max(high, corners[i].y);
                }
                normal = Vector3.Cross(corners[1]-corners[0], corners[2]-corners[0]).normalized;
                across = Vector3.Cross(Vector3.up, normal).normalized;
                int tile = (int)uvs[first].z;
                bool fence = tile == 21 || tile == 29 || tile == 250;
                bool standing = high-low > .075f && Mathf.Abs(normal.y) < .75f;
                if (fence && standing)
                {
                    Frame(tile == 250);
                    return;
                }

                bool daub = tile == 127 || tile == 123 || tile == 33 || tile == 17 || tile == 198;
                bool roof = tile == 25;
                int start = Vertices.Count;
                for (int i = 0; i < count; i++)
                {
                    var uv = uvs[first+i];
                    if (daub) uv.z += 256; // Retain the authored painted marks and openings on fresh plaster.
                    Add(corners[i], roof ? UnderThatch : daub ? Clay : new Color32(255,255,255,255), roof ? Solid : uv);
                }
                Triangle(start, start+1, start+2);
                if (count == 4) Triangle(start, start+2, start+3);

                if (roof && high-low > .035f && normal.y > .08f) Thatch();
                if ((daub || tile == 169) && standing) WallTimbers();
            }

            // Intersect a single convex source panel with a horizontal plane. Matching
            // that plane on neighbouring panels keeps the courses aligned on round roofs.
            private void Section(float height, out Vector3 left, out Vector3 right)
            {
                left = right = corners[0];
                float min = float.PositiveInfinity, max = float.NegativeInfinity;
                for (int i = 0; i < count; i++)
                {
                    Vector3 a = corners[i], b = corners[(i+1)%count];
                    if ((a.y <= height) == (b.y <= height)) continue;
                    Vector3 p = Vector3.LerpUnclamped(a, b, (height-a.y)/(b.y-a.y));
                    float u = Vector3.Dot(p, across);
                    if (u < min) { left = p; min = u; }
                    if (u > max) { right = p; max = u; }
                }
            }

            private void Thatch()
            {
                int rows = Mathf.Clamp(Mathf.RoundToInt((high-low)/.14f), 1, 7);
                for (int row = 0; row < rows; row++)
                {
                    // Overlap the tips above the darker base and droop them over the eave.
                    Section(Mathf.Lerp(low, high, (row+.015f)/rows), out var bl, out var br);
                    Section(Mathf.Lerp(low, high, (row+.985f)/rows), out var tl, out var tr);
                    int bunches = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max((br-bl).magnitude,(tr-tl).magnitude)/.13f),1,16);
                    for (int j = 0; j < bunches; j++)
                    {
                        float l = (j+.012f)/bunches, r = (j+.988f)/bunches, m = (l+r)*.5f;
                        var a = Vector3.Lerp(tl,tr,l) + normal*.007f;
                        var b = Vector3.Lerp(tl,tr,r) + normal*.007f;
                        var c = Vector3.Lerp(bl,br,r) + normal*.024f - Vector3.up*.018f;
                        var d = Vector3.Lerp(bl,br,l) + normal*.024f - Vector3.up*.018f;
                        float variation = Mathf.PerlinNoise(d.x*13.6f+2.1f, d.z*12.1f+low*3);
                        var spine = Vector3.Lerp(bl,br,m) + normal*(.039f+.018f*variation) - Vector3.up*(.032f+.018f*variation);
                        var tip = (a+b)*.5f + normal*.014f;
                        var colour = Tint(Straw, .87f+.22f*variation);
                        Panel(a,d,spine,tip,colour);
                        Panel(tip,spine,c,b,Tint(colour,.96f));
                        Panel(d,d-normal*.022f,spine-normal*.026f,spine,UnderThatch);
                        Panel(spine,spine-normal*.026f,c-normal*.022f,c,UnderThatch);
                    }
                }
            }

            private void WallTimbers()
            {
                Section(Mathf.Lerp(low,high,.03f), out var bl, out _);
                Section(Mathf.Lerp(low,high,.96f), out var tl, out var tr);
                Vector3 outside = normal*.013f;
                Beam(bl+outside,tl+outside,.025f,Wood);
                Beam(tl+outside,tr+outside,.024f,Wood);
            }

            private void Frame(bool scaffold)
            {
                Section(Mathf.Lerp(low,high,.012f),out var bl,out var br);
                Section(Mathf.Lerp(low,high,.97f),out var tl,out var tr);
                if (scaffold)
                {
                    Beam(bl,tl,.022f,Wood);
                    Beam(tl,tr,.021f,Wood);
                    Beam(bl,tr,.018f,Tint(Wood,1.12f));
                    return;
                }
                int poles = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((tr-tl).magnitude,(br-bl).magnitude)/.105f),1,18);
                for (int i = 0; i < poles; i++)
                {
                    float t = (i+.5f)/poles;
                    var a = Vector3.Lerp(bl,br,t);
                    float variety = Mathf.PerlinNoise(31+a.x*17,29+a.z*13);
                    var b = Vector3.Lerp(tl,tr,t) - Vector3.up*(.065f*variety);
                    var colour = Tint(Wood, .90f+.33f*variety);
                    Beam(a,b,.027f,colour);
                    Beam(b,b+Vector3.up*.036f,.027f,Tint(colour,1.30f),.003f);
                }
                Beam(Vector3.Lerp(bl,tl,.58f),Vector3.Lerp(br,tr,.58f),.024f,Wood);
            }

            private void Beam(Vector3 a, Vector3 b, float radius, Color32 colour, float endRadius = -1)
            {
                var axis = (b-a).normalized;
                if (axis.sqrMagnitude < .5f) return;
                var u = Vector3.Cross(axis, Mathf.Abs(axis.y) > .85f ? Vector3.right : Vector3.up).normalized;
                var v = Vector3.Cross(axis, u);
                if (endRadius < 0) endRadius = radius;
                Vector3 prev = u;
                for (int i = 1; i <= 6; i++)
                {
                    float angle = i*(Mathf.PI/3);
                    Vector3 next = Mathf.Cos(angle)*u + Mathf.Sin(angle)*v;
                    Panel(a+prev*radius,a+next*radius,b+next*endRadius,b+prev*endRadius,colour);
                    int k = Vertices.Count;
                    Add(b,colour,Solid);
                    Add(b+prev*endRadius,colour,Solid);
                    Add(b+next*endRadius,colour,Solid);
                    Triangle(k,k+1,k+2);
                    prev = next;
                }
            }

            private static Color32 Tint(Color32 input, float level) => new Color32(
                (byte)Mathf.Min(255,input.r*level),(byte)Mathf.Min(255,input.g*level),(byte)Mathf.Min(255,input.b*level),255);

            private void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 colour)
            {
                int i = Vertices.Count;
                Add(a,colour,Solid); Add(b,colour,Solid); Add(c,colour,Solid); Add(d,colour,Solid);
                Triangle(i,i+1,i+2); Triangle(i,i+2,i+3);
            }

            private void Add(Vector3 p, Color32 colour, Vector4 uv)
            {
                Vertices.Add(p);
                Colours.Add(colour);
                Coordinates.Add(uv);
            }

            private void Triangle(int a, int b, int c)
            {
                Indices.Add(a); Indices.Add(b); Indices.Add(c);
            }
        }
    }
}
