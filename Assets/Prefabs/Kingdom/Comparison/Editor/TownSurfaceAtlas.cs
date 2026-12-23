using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace WarSimulation.CountryComparison.Editor
{
    /// <summary>Packs the opaque town materials into one, so that a whole model draws with a single call.</summary>
    sealed class TownSurfaceAtlas
    {
        const int Size = 512;
        const string Reference = "Assets/Models/Kingdom/CityV2/Textures/Brass_";

        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 position;
            public uint normal, tangent;
            public Vector2 uv;
            public ushort surface, unused;
        }

        static readonly VertexAttributeDescriptor[] VertexLayout =
        {
            new(VertexAttribute.Position),
            new(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4),
            new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
            new(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 2)
        };

        readonly AssetImportContext context;
        readonly List<(string color, string normal)> layers = new() { (null, null) };
        readonly List<Color[]> surfaces = new();
        readonly Dictionary<Material, int> rows = new();

        public Material Material { get; } = new(Shader.Find("WarSimulation/Town Surface")) { name = "Town surface", enableInstancing = true };

        public TownSurfaceAtlas(AssetImportContext context) => this.context = context;

        static bool CanPack(Material material) => material.renderQueue < (int)RenderQueue.AlphaTest &&
            !material.IsKeywordEnabled("_EMISSION") && material.HasProperty("_BumpMap");

        int Row(Material material)
        {
            if (rows.TryGetValue(material, out int row)) return row;
            var color = AssetDatabase.GetAssetPath(material.GetTexture("_BaseMap"));
            var normal = AssetDatabase.GetAssetPath(material.GetTexture("_BumpMap"));
            int layer = layers.IndexOf((color, normal));
            if (string.IsNullOrEmpty(color)) layer = 0;
            else if (layer < 0)
            {
                layer = layers.Count;
                layers.Add((color, normal));
            }

            bool tone = material.shader.name == "WarSimulation/City Surface Tone";
            bool roof = material.shader.name == "WarSimulation/City Roof Palette";
            int kind = roof ? 3 : !tone ? 0 : material.IsKeywordEnabled("_TOWN_LAYOUT_TONE") ? 1 : 2;
            float metallic = material.GetFloat("_Metallic"), smoothness = material.GetFloat("_Smoothness");
            if (material.IsKeywordEnabled("_METALLICSPECGLOSSMAP"))
            {
                var mask = Read(AssetDatabase.GetAssetPath(material.GetTexture("_MetallicGlossMap")), true);
                var average = mask.GetPixels(mask.mipmapCount - 1)[0];
                metallic = average.r;
                smoothness *= average.a;
                Object.DestroyImmediate(mask);
            }
            var body = material.GetColor("_BaseColor").linear;
            var shade = roof ? material.GetColor("_SpecColor").linear : new Color(material.GetColor("_BaseColor").a, 0, 0);
            var edge = roof ? material.GetColor("_EmissionColor").linear : Color.black;
            body.a = smoothness;
            shade.a = string.IsNullOrEmpty(normal) ? 0 : material.GetFloat("_BumpScale");
            edge.a = metallic;
            surfaces.Add(new[] { body, shade, edge, new Color(layer, kind, 0) });
            return rows[material] = surfaces.Count - 1;
        }

        public Mesh Pack(Mesh source, Material[] materials, string name, out Material[] slots)
        {
            var vertices = source.vertices;
            var normals = source.normals;
            var tangents = source.tangents;
            var uv = source.uv;
            var packed = new List<Vertex>();
            var known = new Dictionary<Vertex, int>();
            var shared = new List<int>();
            var separate = new List<(Material material, List<int> indices)>();
            for (int sub = 0; sub < source.subMeshCount; ++sub)
            {
                bool pack = CanPack(materials[sub]);
                int row = pack ? Row(materials[sub]) : 0;
                var indices = shared;
                if (!pack) separate.Add((materials[sub], indices = new List<int>()));
                foreach (int i in source.GetTriangles(sub))
                {
                    var vertex = new Vertex
                    {
                        position = vertices[i],
                        normal = PackDirection(normals[i]),
                        tangent = PackDirection(tangents[i]),
                        uv = uv[i],
                        surface = Mathf.FloatToHalf(row)
                    };
                    if (!known.TryGetValue(vertex, out int index))
                    {
                        known[vertex] = index = packed.Count;
                        packed.Add(vertex);
                    }
                    indices.Add(index);
                }
            }
            if (shared.Count > 0) separate.Insert(0, (Material, shared));

            var mesh = new Mesh { name = name, indexFormat = packed.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertexBufferParams(packed.Count, VertexLayout);
            mesh.SetVertexBufferData(packed, 0, 0, packed.Count);
            mesh.subMeshCount = separate.Count;
            for (int i = 0; i < separate.Count; ++i) mesh.SetTriangles(separate[i].indices, i, false);
            mesh.RecalculateBounds();
            slots = separate.Select(part => part.material).ToArray();
            return mesh;
        }

        static uint PackDirection(Vector4 v)
        {
            static uint Pack(float value) => (byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(value, -1, 1) * 127);
            return Pack(v.x) | Pack(v.y) << 8 | Pack(v.z) << 16 | Pack(v.w) << 24;
        }

        public void Save()
        {
            var table = new Texture2D(4, surfaces.Count, TextureFormat.RGBAHalf, false, true)
                { name = "Town surface table", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            table.SetPixels(surfaces.SelectMany(row => row).ToArray());
            table.Apply(false, true);
            var colors = Layers("Town base colours", Reference + "BaseColor.png", layers.Select(layer => layer.color), false);
            var normals = Layers("Town normals", Reference + "Normal.png", layers.Select(layer => layer.normal), true);
            Material.SetTexture("_Surfaces", table);
            Material.SetTexture("_BaseMaps", colors);
            Material.SetTexture("_NormalMaps", normals);
            context.AddObjectToAsset("surfaces/table", table);
            context.AddObjectToAsset("surfaces/colors", colors);
            context.AddObjectToAsset("surfaces/normals", normals);
            context.AddObjectToAsset("surfaces/material", Material);
        }

        Texture2DArray Layers(string name, string reference, IEnumerable<string> paths, bool normal)
        {
            // The compressed format follows the imported textures, so each build target gets one it supports.
            context.DependsOnArtifact(reference);
            var format = AssetDatabase.LoadAssetAtPath<Texture2D>(reference).format;
            var sources = paths.ToArray();
            var array = new Texture2DArray(Size, Size, sources.Length, format, true, normal)
                { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            for (int layer = 0; layer < sources.Length; ++layer)
            {
                var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, normal);
                var pixels = Enumerable.Repeat(normal ? new Color32(128, 128, 128, 128) : new Color32(255, 255, 255, 255), Size * Size).ToArray();
                if (!string.IsNullOrEmpty(sources[layer]))
                {
                    var source = Read(sources[layer], normal);
                    int mip = source.width / Size / 2;
                    for (int i = 0; i < pixels.Length; ++i)
                        pixels[i] = source.GetPixelBilinear((i % Size + .5f) / Size, (i / Size + .5f) / Size, mip);
                    Object.DestroyImmediate(source);
                    if (normal) pixels = pixels.Select(p => new Color32(p.g, p.g, p.g, p.r)).ToArray();
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                EditorUtility.CompressTexture(texture, format, TextureCompressionQuality.Normal);
                for (int level = 0; level < texture.mipmapCount; ++level)
                    array.SetPixelData(texture.GetPixelData<byte>(level), level, layer);
                Object.DestroyImmediate(texture);
            }
            array.Apply(false, true);
            return array;
        }

        Texture2D Read(string path, bool linear)
        {
            context.DependsOnSourceAsset(path);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear);
            texture.LoadImage(File.ReadAllBytes(path));
            return texture;
        }
    }
}
