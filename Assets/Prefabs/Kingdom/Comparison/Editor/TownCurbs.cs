using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace WarSimulation.CountryComparison.Editor
{
    // Kerbs along every edge where the painted paving meets earth, read from the ground weights so they follow the
    // paving exactly. No kerb is laid across a doorway or against a wall, the river or the city wall; a path through
    // a forecourt inside a building's footprint keeps its kerbs along both sides.
    static class TownCurbs
    {
        const float Pixel = .25f, Width = .2f, Height = .07f, Length = .9f, Gap = .015f;

        [Serializable] sealed class Plan { public float riverZ, riverWidth; public Plot[] buildings; public Point[] wallOutline; }
        [Serializable] sealed class Plot { public string name; public float x, z, width, depth, yaw; }
        [Serializable] sealed class Point { public float x, z; }

        public static Mesh Build(string json, byte[] weights)
        {
            var plan = JsonUtility.FromJson<Plan>(json);
            var image = new Texture2D(2, 2);
            image.LoadImage(weights);
            int w = image.width, h = image.height;
            var pixels = image.GetPixels32();
            Object.DestroyImmediate(image);
            float ox = plan.wallOutline.Min(p => p.x), oz = plan.wallOutline.Min(p => p.z);
            bool Paved(int x, int y) => pixels[y * w + x].b > 127;

            // (dx, dy) points from the paving to the earth pixel (x, y).
            bool Open(int x, int y, int dx, int dy)
            {
                float px = ox + (x + .5f) * Pixel, pz = oz + (y + .5f) * Pixel;
                if (Mathf.Abs(pz - plan.riverZ) < plan.riverWidth / 2 + 1.5f || !Inside(plan.wallOutline, px, pz)) return false;
                return !plan.buildings.Any(b =>
                {
                    bool turned = Mathf.RoundToInt(b.yaw / 90) % 2 != 0;
                    float hx = (turned ? b.depth : b.width) / 2 + .1f, hz = (turned ? b.width : b.depth) / 2 + .1f;
                    if (Mathf.Abs(px - b.x) >= hx || Mathf.Abs(pz - b.z) >= hz) return false;
                    // The plaza and the castle bring their own paving. Elsewhere only the edge facing the facade is
                    // dropped: that is the doorstep, or paving running into a wall.
                    if (b.name is "Plaza" or "Royal_Castle") return true;
                    float yaw = b.yaw * Mathf.Deg2Rad;
                    return Vector2.Dot(new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)), new Vector2(dx, dy)) > .7f;
                });
            }

            var kerbs = new Kerbs();
            // Edges between rows run along x, edges between columns along z; +1 when the paving lies on the high side.
            for (int y = 1; y < h; ++y)
                Runs(w, x => Paved(x, y) == Paved(x, y - 1) ? 0 : Paved(x, y) ? (Open(x, y - 1, 0, -1) ? 1 : 0) : (Open(x, y, 0, 1) ? -1 : 0),
                    (a, b, side) => kerbs.Add(true, oz + y * Pixel, ox + a * Pixel, ox + b * Pixel, side));
            for (int x = 1; x < w; ++x)
                Runs(h, y => Paved(x, y) == Paved(x - 1, y) ? 0 : Paved(x, y) ? (Open(x - 1, y, -1, 0) ? 1 : 0) : (Open(x, y, 1, 0) ? -1 : 0),
                    (a, b, side) => kerbs.Add(false, ox + x * Pixel, oz + a * Pixel, oz + b * Pixel, side));
            return kerbs.Mesh();
        }

        static void Runs(int count, Func<int, int> side, Action<int, int, int> emit)
        {
            int start = 0, current = 0;
            for (int i = 0; i <= count; ++i)
            {
                int s = i < count ? side(i) : 0;
                if (s == current) continue;
                if (current != 0) emit(start, i, current);
                start = i;
                current = s;
            }
        }

        static bool Inside(Point[] polygon, float x, float z)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
                if ((polygon[i].z > z) != (polygon[j].z > z) &&
                    x < (polygon[j].x - polygon[i].x) * (z - polygon[i].z) / (polygon[j].z - polygon[i].z) + polygon[i].x)
                    inside = !inside;
            return inside;
        }

        sealed class Kerbs
        {
            readonly List<Vector3> vertices = new(), normals = new();
            readonly List<int> triangles = new();

            // A kerb run on the paving side of the edge line `at`, cut into stones of about 0.9 m. Kerbs along z sit
            // a few millimetres lower so their tops never fight with the crossing run at a corner.
            public void Add(bool alongX, float at, float from, float to, int side)
            {
                int stones = Mathf.Max(1, Mathf.RoundToInt((to - from) / Length));
                float step = (to - from) / stones;
                for (int i = 0; i < stones; ++i)
                {
                    float a = from + step * i + Gap, b = from + step * (i + 1) - Gap;
                    float top = Height + (Hash(at * 7.1f + a * 3.3f) - .5f) * .012f - (alongX ? 0 : .004f);
                    float c0 = at, c1 = at + side * Width;
                    Vector3 P(float along, float across, float y) => alongX ? new(along, y, across) : new(across, y, along);
                    Vector3 across = alongX ? Vector3.forward * side : Vector3.right * side;
                    Vector3 along = alongX ? Vector3.right : Vector3.forward;
                    Quad(P(a, c0, top), P(b, c0, top), P(b, c1, top), P(a, c1, top), Vector3.up);
                    Quad(P(a, c0, 0), P(b, c0, 0), P(b, c0, top), P(a, c0, top), -across);
                    Quad(P(a, c1, 0), P(b, c1, 0), P(b, c1, top), P(a, c1, top), across);
                    Quad(P(a, c0, 0), P(a, c1, 0), P(a, c1, top), P(a, c0, top), -along);
                    Quad(P(b, c0, 0), P(b, c1, 0), P(b, c1, top), P(b, c0, top), along);
                }
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                int start = vertices.Count;
                vertices.AddRange(new[] { a, b, c, d });
                normals.AddRange(new[] { normal, normal, normal, normal });
                // Wind towards the normal whichever order the corners came in.
                bool facing = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0;
                triangles.AddRange(facing ? new[] { start, start + 1, start + 2, start, start + 2, start + 3 }
                    : new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }

            static float Hash(float v) => Mathf.Repeat(Mathf.Sin(v) * 43758.5453f, 1);

            public Mesh Mesh()
            {
                var mesh = new Mesh { name = "Town kerbs", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
