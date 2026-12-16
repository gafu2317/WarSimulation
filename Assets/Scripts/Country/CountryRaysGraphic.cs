using UnityEngine;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class CountryRaysGraphic : UnityEngine.UI.MaskableGraphic
{
    [SerializeField, Min(2)] private int _rays = 16;
    [SerializeField, Range(0, 1)] private float _width = .45f;

    protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
    {
        mesh.Clear();
        var rect = GetPixelAdjustedRect();
        float radius = Mathf.Max(rect.width, rect.height) * .5f;
        var edge = color; edge.a = 0;
        float step = Mathf.PI * 2 / _rays;
        for (int i = 0; i < _rays; i++)
        {
            float a = i * step, b = a + step * _width;
            int offset = mesh.currentVertCount;
            mesh.AddVert(rect.center, color, Vector2.zero);
            mesh.AddVert(rect.center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, edge, Vector2.zero);
            mesh.AddVert(rect.center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius, edge, Vector2.zero);
            mesh.AddTriangle(offset, offset + 1, offset + 2);
        }
    }
}
