using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class CountryRadarGraphic : MaskableGraphic
{
    public const int Axes = 5;
    private const float Radius = .5f;

    public readonly struct Series
    {
        public readonly float[] Values, InnerValues;
        public readonly Color Line, Fill, NegativeFill;
        public readonly bool Dashed;
        public Series(float[] values, Color line, Color fill, bool dashed = false,
            float[] innerValues = null, Color? negativeFill = null)
        {
            Values = values; InnerValues = innerValues;
            Line = line; Fill = fill; NegativeFill = negativeFill ?? fill; Dashed = dashed;
        }
    }

    private readonly List<Series> _series = new();
    private readonly List<float[]> _displayValues = new();
    private readonly List<float[]> _displayInners = new();

    public void Show(params Series[] series)
    {
        bool sameShape = Application.isPlaying && _displayValues.Count == series.Length;
        if (sameShape)
        {
            for (int i = 0; i < series.Length; i++)
            {
                if ((_displayInners[i] != null) != (series[i].InnerValues != null))
                {
                    sameShape = false;
                    break;
                }
            }
        }

        _series.Clear(); _series.AddRange(series);
        if (!sameShape)
        {
            SyncDisplay();
        }
        SetVerticesDirty();
    }

    private void SyncDisplay()
    {
        _displayValues.Clear();
        _displayInners.Clear();
        for (int s = 0; s < _series.Count; s++)
        {
            _displayValues.Add(CloneAxis(_series[s].Values));
            _displayInners.Add(_series[s].InnerValues != null ? CloneAxis(_series[s].InnerValues) : null);
        }
    }

    private static float[] CloneAxis(float[] source)
    {
        var copy = new float[Axes];
        if (source != null)
        {
            for (int i = 0; i < Axes && i < source.Length; i++) copy[i] = source[i];
        }
        return copy;
    }

    private void Update()
    {
        if (!Application.isPlaying || _displayValues.Count != _series.Count || _series.Count == 0) return;

        float step = Time.unscaledDeltaTime * 5.5f;
        bool dirty = false;
        for (int s = 0; s < _series.Count; s++)
        {
            dirty |= StepAxis(_displayValues[s], _series[s].Values, step);
            if (_displayInners[s] != null && _series[s].InnerValues != null)
            {
                dirty |= StepAxis(_displayInners[s], _series[s].InnerValues, step);
            }
        }

        if (dirty) SetVerticesDirty();
    }

    private static bool StepAxis(float[] current, float[] target, float step)
    {
        if (target == null) return false;
        bool changed = false;
        for (int i = 0; i < Axes && i < target.Length; i++)
        {
            if (Mathf.Approximately(current[i], target[i])) continue;
            current[i] = Mathf.MoveTowards(current[i], target[i], step);
            changed = true;
        }
        return changed;
    }

    private static float MapRatio(float value) =>
        value > 1e-4f ? Mathf.Lerp(0.12f, 1f, Mathf.Clamp01(value)) : 0f;

    public static Vector2 Point(Rect rect, int axis, float ratio)
    {
        float angle = Mathf.PI / 2 - axis * Mathf.PI * 2 / Axes;
        float radius = Mathf.Min(rect.width, rect.height) * Radius * ratio;
        return rect.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect = GetPixelAdjustedRect();
        var grid = color;
        for (int ring = 1; ring <= 4; ring++)
            Outline(mesh, Ring(ring / 4f), ring == 4 ? grid : grid * new Color(1, 1, 1, .5f), 2, false);
        for (int i = 0; i < Axes; i++) Segment(mesh, rect.center, Point(rect, i, 1), grid * new Color(1, 1, 1, .5f), 2);
        for (int s = 0; s < _series.Count; s++)
        {
            var series = _series[s];
            bool useDisplay = Application.isPlaying && _displayValues.Count == _series.Count;
            float[] values = useDisplay ? _displayValues[s] : series.Values;
            float[] innerValues = useDisplay ? _displayInners[s] : series.InnerValues;
            var points = new Vector2[Axes];
            for (int i = 0; i < Axes; i++) points[i] = Point(rect, i, MapRatio(values[i]));
            const float eps = 1e-4f;
            if (series.Fill.a > 0 || series.NegativeFill.a > 0)
            {
                if (innerValues == null)
                {
                    if (series.Fill.a > 0)
                    {
                        int center = mesh.currentVertCount;
                        mesh.AddVert(rect.center, series.Fill, Vector2.zero);
                        foreach (var point in points) mesh.AddVert(point, series.Fill, Vector2.zero);
                        for (int i = 0; i < Axes; i++) mesh.AddTriangle(center, center + 1 + i, center + 1 + (i + 1) % Axes);
                    }
                }
                else
                {
                    var inner = new Vector2[Axes];
                    for (int i = 0; i < Axes; i++) inner[i] = Point(rect, i, MapRatio(innerValues[i]));
                    for (int i = 0; i < Axes; i++)
                    {
                        int next = (i + 1) % Axes;
                        float d0 = values[i] - innerValues[i];
                        float d1 = values[next] - innerValues[next];
                        if (Mathf.Abs(d0) <= eps && Mathf.Abs(d1) <= eps) continue;
                        if (d0 >= -eps && d1 >= -eps) Quad(mesh, inner[i], points[i], points[next], inner[next], series.Fill);
                        else if (d0 <= eps && d1 <= eps) Quad(mesh, points[i], inner[i], inner[next], points[next], series.NegativeFill);
                        else
                        {
                            float t = Mathf.Abs(d0) / (Mathf.Abs(d0) + Mathf.Abs(d1));
                            var mid = Vector2.Lerp(inner[i], inner[next], t);
                            Tri(mesh, inner[i], points[i], mid, d0 >= 0 ? series.Fill : series.NegativeFill);
                            Tri(mesh, mid, points[next], inner[next], d1 >= 0 ? series.Fill : series.NegativeFill);
                        }
                    }
                }
            }
            if (series.Line.a > 0)
            {
                if (innerValues == null) Outline(mesh, points, series.Line, 4, series.Dashed);
                else
                {
                    for (int i = 0; i < Axes; i++)
                    {
                        int next = (i + 1) % Axes;
                        if (Mathf.Abs(values[i] - innerValues[i]) <= eps &&
                            Mathf.Abs(values[next] - innerValues[next]) <= eps) continue;
                        OutlineSegment(mesh, points[i], points[next], series.Line, 4, series.Dashed);
                    }
                }
            }
        }

        Vector2[] Ring(float ratio)
        {
            var points = new Vector2[Axes];
            for (int i = 0; i < Axes; i++) points[i] = Point(rect, i, ratio);
            return points;
        }
    }

    private static void Outline(VertexHelper mesh, Vector2[] points, Color color, float width, bool dashed)
    {
        for (int i = 0; i < points.Length; i++)
            OutlineSegment(mesh, points[i], points[(i + 1) % points.Length], color, width, dashed);
    }

    private static void OutlineSegment(VertexHelper mesh, Vector2 from, Vector2 to, Color color, float width, bool dashed)
    {
        if (!dashed) { Segment(mesh, from, to, color, width); return; }
        float length = Vector2.Distance(from, to);
        for (float start = 0; start < length; start += 16)
            Segment(mesh, Vector2.Lerp(from, to, start / length), Vector2.Lerp(from, to, Mathf.Min(length, start + 9) / length), color, width);
    }

    private static void Segment(VertexHelper mesh, Vector2 from, Vector2 to, Color color, float width)
    {
        var normal = Vector2.Perpendicular((to - from).normalized) * width / 2;
        var direction = (to - from).normalized * width / 2;
        int offset = mesh.currentVertCount;
        mesh.AddVert(from - direction - normal, color, Vector2.zero);
        mesh.AddVert(from - direction + normal, color, Vector2.zero);
        mesh.AddVert(to + direction + normal, color, Vector2.zero);
        mesh.AddVert(to + direction - normal, color, Vector2.zero);
        mesh.AddTriangle(offset, offset + 1, offset + 2);
        mesh.AddTriangle(offset, offset + 2, offset + 3);
    }

    private static void Tri(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Color color)
    {
        if (color.a <= 0) return;
        int offset = mesh.currentVertCount;
        mesh.AddVert(a, color, Vector2.zero);
        mesh.AddVert(b, color, Vector2.zero);
        mesh.AddVert(c, color, Vector2.zero);
        mesh.AddTriangle(offset, offset + 1, offset + 2);
    }

    private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
    {
        if (color.a <= 0) return;
        int offset = mesh.currentVertCount;
        mesh.AddVert(a, color, Vector2.zero);
        mesh.AddVert(b, color, Vector2.zero);
        mesh.AddVert(c, color, Vector2.zero);
        mesh.AddVert(d, color, Vector2.zero);
        mesh.AddTriangle(offset, offset + 1, offset + 2);
        mesh.AddTriangle(offset, offset + 2, offset + 3);
    }
}
