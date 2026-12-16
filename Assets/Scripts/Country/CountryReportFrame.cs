using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class CountryReportFrame : MaskableGraphic
{
    [SerializeField] private float _outer = 20, _inner = 29, _outerThickness = 2.5f, _innerThickness = 1.2f, _corner = 18;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect = GetPixelAdjustedRect();
        if (rect.width <= _inner * 2 || rect.height <= _inner * 2) return;

        Outline(rect, _outer, _outerThickness);
        Outline(rect, _inner, _innerThickness);

        float mid = (_outer + _inner) * .5f;
        float half = _corner * .5f;
        foreach (var sign in new[] { new Vector2(1, -1), new Vector2(-1, -1), new Vector2(1, 1), new Vector2(-1, 1) })
        {
            var center = new Vector2(
                sign.x > 0 ? rect.xMin + mid : rect.xMax - mid,
                sign.y < 0 ? rect.yMax - mid : rect.yMin + mid);
            Outline(new Rect(center.x - half, center.y - half, _corner, _corner), 0, _innerThickness * 1.2f);
            Diamond(center, 4.5f);
        }

        void Outline(Rect r, float inset, float t)
        {
            float l = r.xMin + inset, r0 = r.xMax - inset, b = r.yMin + inset, top = r.yMax - inset;
            if (r0 <= l || top <= b) return;
            Quad(l, top - t, r0, top);
            Quad(l, b, r0, b + t);
            Quad(l, b + t, l + t, top - t);
            Quad(r0 - t, b + t, r0, top - t);
        }

        void Diamond(Vector2 c, float r)
        {
            int o = mesh.currentVertCount;
            mesh.AddVert(new Vector2(c.x, c.y + r), color, Vector2.zero);
            mesh.AddVert(new Vector2(c.x + r, c.y), color, Vector2.zero);
            mesh.AddVert(new Vector2(c.x, c.y - r), color, Vector2.zero);
            mesh.AddVert(new Vector2(c.x - r, c.y), color, Vector2.zero);
            mesh.AddTriangle(o, o + 1, o + 2);
            mesh.AddTriangle(o, o + 2, o + 3);
        }

        void Quad(float x0, float y0, float x1, float y1)
        {
            int o = mesh.currentVertCount;
            mesh.AddVert(new Vector2(x0, y0), color, Vector2.zero);
            mesh.AddVert(new Vector2(x0, y1), color, Vector2.zero);
            mesh.AddVert(new Vector2(x1, y1), color, Vector2.zero);
            mesh.AddVert(new Vector2(x1, y0), color, Vector2.zero);
            mesh.AddTriangle(o, o + 1, o + 2);
            mesh.AddTriangle(o, o + 2, o + 3);
        }
    }
}
