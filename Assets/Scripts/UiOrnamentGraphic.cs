using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class UiOrnamentGraphic : MaskableGraphic
{
    public enum OrnamentShape
    {
        FacetedDiamond,
        FourPointStar,
        MagicCrystal,
        Chevron,
    }

    [SerializeField] private OrnamentShape _shape;
    [SerializeField] private Color _outlineColor;
    [SerializeField] private bool _useOutline;

    public void Configure(OrnamentShape shape, Color? outlineColor = null)
    {
        _shape = shape;
        _useOutline = outlineColor.HasValue;
        _outlineColor = outlineColor ?? default;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = GetPixelAdjustedRect();
        if (rect.width <= 0f || rect.height <= 0f) return;

        switch (_shape)
        {
            case OrnamentShape.FacetedDiamond:
                PopulateFacetedDiamond(vh, rect);
                break;
            case OrnamentShape.FourPointStar:
                PopulateFourPointStar(vh, rect);
                break;
            case OrnamentShape.MagicCrystal:
                PopulateMagicCrystal(vh, rect);
                break;
            case OrnamentShape.Chevron:
                PopulateChevron(vh, rect);
                break;
        }
    }

    private void PopulateFacetedDiamond(VertexHelper vh, Rect rect)
    {
        Vector2 c = rect.center;
        float rx = rect.width * 0.5f;
        float ry = rect.height * 0.5f;

        if (_useOutline)
        {
            Color rim = WithAlpha(_outlineColor, _outlineColor.a * color.a);
            AddQuad(vh, c + new Vector2(0f, ry), c + new Vector2(rx, 0f), c + new Vector2(0f, -ry), c + new Vector2(-rx, 0f), rim);
            rx *= 0.84f;
            ry *= 0.84f;
        }

        Vector2 top = c + new Vector2(0f, ry);
        Vector2 right = c + new Vector2(rx, 0f);
        Vector2 bottom = c + new Vector2(0f, -ry);
        Vector2 left = c + new Vector2(-rx, 0f);

        Color light = Shade(color, Color.white, 0.28f);
        Color shadow = Shade(color, Color.black, 0.22f);

        AddTriangle(vh, c, left, top, light);
        AddTriangle(vh, c, top, right, color);
        AddTriangle(vh, c, bottom, left, color);
        AddTriangle(vh, c, right, bottom, shadow);
    }

    private void PopulateFourPointStar(VertexHelper vh, Rect rect)
    {
        Vector2 c = rect.center;
        float rx = rect.width * 0.5f;
        float ry = rect.height * 0.5f;

        if (_useOutline)
        {
            Color rim = WithAlpha(_outlineColor, _outlineColor.a * color.a);
            AddStar(vh, c, rx, ry, 0.30f, rim, rim, rim);
            rx *= 0.82f;
            ry *= 0.82f;
        }

        Color centerColor = Shade(color, Color.white, 0.42f);
        Color shadowColor = Shade(color, Color.black, 0.16f);
        AddStar(vh, c, rx, ry, 0.26f, centerColor, color, shadowColor);
    }

    private static void AddStar(VertexHelper vh, Vector2 c, float rx, float ry, float innerRatio, Color center, Color edge, Color shadow)
    {
        float ix = rx * innerRatio;
        float iy = ry * innerRatio;
        Vector2[] ring =
        {
            c + new Vector2(0f, ry),
            c + new Vector2(ix, iy),
            c + new Vector2(rx, 0f),
            c + new Vector2(ix, -iy),
            c + new Vector2(0f, -ry),
            c + new Vector2(-ix, -iy),
            c + new Vector2(-rx, 0f),
            c + new Vector2(-ix, iy),
        };

        for (int i = 0; i < ring.Length; i++)
        {
            Color outer = i is >= 2 and <= 5 ? shadow : edge;
            Color outerNext = (i + 1) % ring.Length is >= 2 and <= 5 ? shadow : edge;
            int offset = vh.currentVertCount;
            vh.AddVert(c, center, Vector2.zero);
            vh.AddVert(ring[i], outer, Vector2.zero);
            vh.AddVert(ring[(i + 1) % ring.Length], outerNext, Vector2.zero);
            vh.AddTriangle(offset, offset + 1, offset + 2);
        }
    }

    private void PopulateMagicCrystal(VertexHelper vh, Rect rect)
    {
        Vector2 c = rect.center;
        float rx = rect.width * 0.5f;
        float ry = rect.height * 0.5f;

        Color rimColor = _useOutline
            ? WithAlpha(_outlineColor, _outlineColor.a * color.a)
            : new Color(0.03f, 0.05f, 0.09f, 0.95f * color.a);

        // 外周暗縁の下地に一回り小さい六角クリスタルを載せて輪郭と立体感を出す。
        AddHexagon(vh, c, rx, ry, rimColor, rimColor, rimColor);

        float irx = rx * 0.82f;
        float iry = ry * 0.82f;
        Color highlight = Shade(color, Color.white, 0.34f);
        Color shadow = Shade(color, Color.black, 0.26f);
        AddHexagon(vh, c, irx, iry, highlight, color, shadow);
    }

    private static void AddHexagon(VertexHelper vh, Vector2 c, float rx, float ry, Color light, Color mid, Color dark)
    {
        float yShoulder = ry * 0.44f;
        Vector2 top = c + new Vector2(0f, ry);
        Vector2 ur = c + new Vector2(rx, yShoulder);
        Vector2 lr = c + new Vector2(rx, -yShoulder);
        Vector2 bot = c + new Vector2(0f, -ry);
        Vector2 ll = c + new Vector2(-rx, -yShoulder);
        Vector2 ul = c + new Vector2(-rx, yShoulder);

        AddTriangle(vh, c, ul, top, light);
        AddTriangle(vh, c, top, ur, Color.Lerp(light, mid, 0.5f));
        AddTriangle(vh, c, ur, lr, mid);
        AddTriangle(vh, c, lr, bot, dark);
        AddTriangle(vh, c, bot, ll, Color.Lerp(mid, dark, 0.55f));
        AddTriangle(vh, c, ll, ul, light);
    }

    private void PopulateChevron(VertexHelper vh, Rect rect)
    {
        Vector2 c = rect.center;
        float hx = rect.width * 0.36f;
        float hy = rect.height * 0.30f;
        float thick = Mathf.Max(2f, Mathf.Min(rect.width, rect.height) * 0.24f);

        Vector2 topOuter = c + new Vector2(0f, hy);
        Vector2 topInner = c + new Vector2(0f, hy - thick);
        Vector2 leftOuter = c + new Vector2(-hx, -hy + thick * 0.5f);
        Vector2 leftInner = c + new Vector2(-hx, -hy - thick * 0.5f);
        Vector2 rightOuter = c + new Vector2(hx, -hy + thick * 0.5f);
        Vector2 rightInner = c + new Vector2(hx, -hy - thick * 0.5f);

        AddQuad(vh, leftInner, leftOuter, topOuter, topInner, color);
        AddQuad(vh, topInner, topOuter, rightOuter, rightInner, color);
    }

    private static Color Shade(Color baseColor, Color target, float amount)
        => Color.Lerp(baseColor, WithAlpha(target, baseColor.a), amount);

    private static Color WithAlpha(Color c, float a)
        => new(c.r, c.g, c.b, a);

    private static void AddTriangle(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color col)
    {
        int offset = vh.currentVertCount;
        vh.AddVert(a, col, Vector2.zero);
        vh.AddVert(b, col, Vector2.zero);
        vh.AddVert(c, col, Vector2.zero);
        vh.AddTriangle(offset, offset + 1, offset + 2);
    }

    private static void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
    {
        int offset = vh.currentVertCount;
        vh.AddVert(a, col, Vector2.zero);
        vh.AddVert(b, col, Vector2.zero);
        vh.AddVert(c, col, Vector2.zero);
        vh.AddVert(d, col, Vector2.zero);
        vh.AddTriangle(offset, offset + 1, offset + 2);
        vh.AddTriangle(offset, offset + 2, offset + 3);
    }
}
