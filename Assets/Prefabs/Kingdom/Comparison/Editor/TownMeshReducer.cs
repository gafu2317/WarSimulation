using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace WarSimulation.CountryComparison.Editor
{
    /// <summary>Drops the triangles the Country camera, which always looks down on the town, can never show.</summary>
    static class TownMeshReducer
    {
        const int LargestView = 2048;
        static readonly float[] Elevations = { 14, 32, 48, 70 };
        const int Bearings = 12;

        /// <summary>A pixel is the size (m) one screen pixel covers at the closest zoom the mesh is used at.</summary>
        public static Mesh Reduce(Mesh source, float pixel, bool snap)
        {
            var vertices = source.vertices;
            var normals = source.normals;
            if (snap) vertices = Snap(vertices, source.triangles, pixel);
            // Where snapping lays two sides of a thin part on top of each other, the first one wins: keep the upper side.
            var faces = Enumerable.Range(0, source.subMeshCount).SelectMany(sub =>
                {
                    var indices = source.GetTriangles(sub);
                    return Enumerable.Range(0, indices.Length / 3).Select(i => (sub, a: indices[i * 3], b: indices[i * 3 + 1], c: indices[i * 3 + 2]));
                }).OrderByDescending(face => normals[face.a].y + normals[face.b].y + normals[face.c].y).ToArray();
            var triangles = faces.SelectMany(face => new[] { face.a, face.b, face.c }).ToArray();
            var visible = new bool[faces.Length];
            Parallel.For(0, Elevations.Length * Bearings, view =>
            {
                float bearing = (view % Bearings + view / Bearings * .27f) * 360f / Bearings;
                Mark(vertices, triangles, Quaternion.Inverse(Quaternion.Euler(Elevations[view / Bearings], bearing, 0)), pixel, visible);
            });

            var mesh = Object.Instantiate(source);
            mesh.vertices = vertices;
            for (int sub = 0; sub < source.subMeshCount; ++sub)
                mesh.SetTriangles(faces.Where((face, i) => face.sub == sub && visible[i]).SelectMany(face => new[] { face.a, face.b, face.c }).ToArray(), sub, false);
            return mesh;
        }

        static Vector3[] Snap(Vector3[] vertices, int[] triangles, float size)
        {
            var snapped = new Vector3[vertices.Length];
            foreach (var cell in Enumerable.Range(0, vertices.Length).GroupBy(i => Vector3Int.RoundToInt(vertices[i] / size)))
            {
                var points = cell.Select(i => vertices[i]).Distinct().ToArray();
                var center = points.Aggregate(Vector3.zero, (sum, point) => sum + point) / points.Length;
                foreach (int i in cell) snapped[i] = center;
            }
            // Posts and rails thinner than a pixel would vanish along their whole length, so they keep their shape.
            var slender = new HashSet<Vector3>();
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                if (snapped[a] != snapped[b] && snapped[b] != snapped[c] && snapped[c] != snapped[a]) continue;
                if (Mathf.Max((vertices[a] - vertices[b]).magnitude, (vertices[b] - vertices[c]).magnitude) < size * 4) continue;
                slender.Add(vertices[a]);
                slender.Add(vertices[b]);
                slender.Add(vertices[c]);
            }
            for (int i = 0; i < vertices.Length; ++i)
                if (slender.Contains(vertices[i])) snapped[i] = vertices[i];
            return snapped;
        }

        static void Mark(Vector3[] vertices, int[] triangles, Quaternion view, float pixel, bool[] visible)
        {
            var points = Array.ConvertAll(vertices, v => view * v);
            Vector2 min = points[0], max = points[0];
            foreach (var p in points) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            pixel = Mathf.Max(pixel, Mathf.Max(max.x - min.x, max.y - min.y) / LargestView);
            int width = Mathf.CeilToInt((max.x - min.x) / pixel) + 1, height = Mathf.CeilToInt((max.y - min.y) / pixel) + 1;
            var depth = new float[width * height];
            var owner = new int[width * height];
            Array.Fill(depth, float.MaxValue);
            Array.Fill(owner, -1);
            for (int t = 0; t < visible.Length; ++t)
            {
                Vector3 a = points[triangles[t * 3]], b = points[triangles[t * 3 + 1]], c = points[triangles[t * 3 + 2]];
                a.x = (a.x - min.x) / pixel; a.y = (a.y - min.y) / pixel;
                b.x = (b.x - min.x) / pixel; b.y = (b.y - min.y) / pixel;
                c.x = (c.x - min.x) / pixel; c.y = (c.y - min.y) / pixel;
                float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                if (Mathf.Abs(area) < 1e-6f) continue;
                int x0 = Mathf.CeilToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
                int y0 = Mathf.CeilToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
                for (int y = y0; y <= y1; ++y)
                    for (int x = x0; x <= x1; ++x)
                    {
                        float u = ((b.x - x) * (c.y - y) - (b.y - y) * (c.x - x)) / area;
                        float v = ((c.x - x) * (a.y - y) - (c.y - y) * (a.x - x)) / area;
                        if (u < 0 || v < 0 || u + v > 1) continue;
                        float z = u * a.z + v * b.z + (1 - u - v) * c.z;
                        int i = y * width + x;
                        if (z >= depth[i] - 1e-4f) continue;
                        depth[i] = z;
                        owner[i] = t;
                    }
            }
            foreach (int t in owner)
                if (t >= 0) visible[t] = true;
        }
    }
}
