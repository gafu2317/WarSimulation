using UnityEngine;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class CountrySlantGraphic : UnityEngine.UI.MaskableGraphic
{
    [SerializeField] private float _slant;
    [SerializeField, Range(0, 1)] private float _fade = 1;

    public void Configure(float slant, float fade = 1)
    { _slant = slant; _fade = fade; SetVerticesDirty(); }

    protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
    {
        mesh.Clear();
        var rect = GetPixelAdjustedRect();
        float slant = Mathf.Clamp(_slant, -rect.width, rect.width);
        var end = color; end.a *= _fade;
        mesh.AddVert(new Vector2(rect.xMin, rect.yMin), color, Vector2.zero);
        mesh.AddVert(new Vector2(rect.xMin + slant, rect.yMax), color, Vector2.zero);
        mesh.AddVert(new Vector2(rect.xMax, rect.yMax), end, Vector2.zero);
        mesh.AddVert(new Vector2(rect.xMax - slant, rect.yMin), end, Vector2.zero);
        mesh.AddTriangle(0, 1, 2); mesh.AddTriangle(2, 3, 0);
    }
}
