using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace WarSimulation.CountryComparison.Editor
{
    [ScriptedImporter(14, "townlayout")]
    public sealed class CountryLayoutImporter : ScriptedImporter
    {
        const int Magic = 20261117;
        const string TreeMaterial = "Town_Tree_Paint";
        const float LowestShadowCaster = .8f;
        public const string GroundWeights = "Assets/Models/Kingdom/CityV2/TownGround_Weights.png";
        const string Textures = "Assets/Models/Kingdom/CityV2/Textures/";

        [Serializable] sealed class Town
        {
            public Surface[] materials;
            public Picture[] textures;
            public Geometry[] geometry;
            public Prototype[] prototypes;
            public Placement[] placements;
            public string plan;
        }

        [Serializable] sealed class Surface
        {
            public string name, @base, normal;
            public float[] color, roofShade, roofEdge, emissionColor;
            public float bump, roughness, metallic, opacity, emission;
            public bool roof, tone, cutout, ground;
        }

        [Serializable] sealed class Outline { public Point[] wallOutline; }
        [Serializable] sealed class Point { public float x, z; }

        [Serializable] sealed class Picture { public string key; public int size; }
        [Serializable] sealed class Geometry { public int vertices; public int[] indices; }
        [Serializable] sealed class Prototype
        {
            public string key;
            public int geometry;
            public int[] materials;
            public float[] entrance, site;
        }

        [Serializable] sealed class Placement
        {
            public string name, key, group, kind;
            public float[] position, scale;
            public float yaw;
        }

        public override void OnImportAsset(AssetImportContext context)
        {
            using var file = File.OpenRead(context.assetPath);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new BinaryReader(gzip, Encoding.UTF8);
            if (reader.ReadInt32() != Magic) throw new InvalidDataException("Invalid Country town geometry version.");
            var town = JsonUtility.FromJson<Town>(Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32())));
            var pictures = new Dictionary<string, Texture2D>();
            foreach (var picture in town.textures)
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = picture.key };
                texture.wrapMode = TextureWrapMode.Clamp;
                if (!ImageConversion.LoadImage(texture, reader.ReadBytes(picture.size), true))
                    throw new InvalidDataException("Invalid town texture " + picture.key);
                context.AddObjectToAsset(picture.key, texture);
                pictures.Add(picture.key, texture);
            }

            Texture2D GetTexture(string path)
            {
                if (string.IsNullOrEmpty(path)) return null;
                if (pictures.TryGetValue(path, out var texture)) return texture;
                context.DependsOnSourceAsset(path);
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (texture == null) throw new InvalidDataException("Missing town texture " + path);
                pictures[path] = texture;
                return texture;
            }

            var materials = town.materials.Select(source =>
            {
                if (string.IsNullOrEmpty(source.@base) && CityV2MaterialQuality.IsDedicated(source.name))
                {
                    // FBX round-trips can leave the dedicated CityV2 materials with a default Blender surface.
                    var path = CityV2MaterialQuality.Root + source.name + ".mat";
                    context.DependsOnSourceAsset(path);
                    var authored = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (authored != null) return authored;
                }
                return source.ground ? CreateGround(town.plan, GetTexture)
                    : CreateSurface(source, GetTexture(source.@base), GetTexture(source.normal));
            }).ToArray();
            var geometries = town.geometry.Select(geometry => ReadMesh(reader, geometry)).ToArray();
            if (gzip.ReadByte() >= 0) throw new InvalidDataException("Unexpected data after the town meshes.");

            var trees = TreeModels(context);
            var details = geometries.Select((geometry, index) =>
            {
                bool tree = town.prototypes.Any(model => model.geometry == index && town.materials[model.materials[0]].name == TreeMaterial);
                return new[] { TownMeshReducer.Reduce(geometry, .02f, false) }.Concat(tree ? LightTree(geometry, trees)
                    : new[] { TownMeshReducer.Reduce(geometry, .05f, true), TownMeshReducer.Reduce(geometry, .11f, true) }).ToArray();
            }).ToArray();

            var atlas = new TownSurfaceAtlas(context);
            var levels = new List<CountryMeshDetail.Levels>();
            var models = town.prototypes.ToDictionary(model => model.key, model =>
            {
                var surfaces = model.materials.Select(i => materials[i]).ToArray();
                var meshes = details[model.geometry].Select((geometry, level) =>
                {
                    var mesh = atlas.Pack(geometry, surfaces, model.key, out var slots);
                    context.AddObjectToAsset("mesh/" + model.key + "/" + level, mesh);
                    return (mesh, slots);
                }).ToArray();
                levels.Add(new() { near = meshes[0].mesh, middle = meshes[1].mesh, far = meshes[2].mesh });
                return (meshes[0].mesh, materials: meshes[0].slots);
            });
            atlas.Save();
            foreach (var geometry in geometries.Concat(details.SelectMany(meshes => meshes)).Where(mesh => !AssetDatabase.Contains(mesh)))
                DestroyImmediate(geometry);
            foreach (var material in materials.Where(material => !AssetDatabase.Contains(material)))
            {
                int index = Array.IndexOf(materials, material);
                if (models.Values.Any(model => model.materials.Contains(material))) context.AddObjectToAsset("material/" + index, material);
                else DestroyImmediate(material);
            }

            var root = new GameObject("新モデルの国");
            root.AddComponent<CountryMeshDetail>().meshes = levels.ToArray();
            var groups = new Dictionary<string, Transform> { [""] = root.transform };
            var prototypes = town.prototypes.ToDictionary(model => model.key);
            var repeated = town.placements.GroupBy(p => (p.group, p.name)).Where(g => g.Count() > 1)
                .ToDictionary(g => g.Key, _ => 0);
            foreach (var placement in town.placements)
            {
                var parent = Group(placement.group, groups);
                var model = prototypes[placement.key];
                var id = (placement.group, placement.name);
                string name = repeated.TryGetValue(id, out int number)
                    ? placement.name + " (" + (repeated[id] = number + 1) + ")" : placement.name;
                var instance = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                instance.transform.SetParent(parent, false);
                instance.transform.SetLocalPositionAndRotation(Vector(placement.position), Quaternion.Euler(0, placement.yaw, 0));
                instance.transform.localScale = Vector(placement.scale);
                instance.GetComponent<MeshFilter>().sharedMesh = models[placement.key].mesh;
                var renderer = instance.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = models[placement.key].materials;
                if (models[placement.key].mesh.bounds.size.y < LowestShadowCaster) renderer.shadowCastingMode = ShadowCastingMode.Off;
                AddMarker("Entrance", model.entrance, instance.transform);
                AddMarker("Site", model.site, instance.transform);
            }
            AddKerbs(context, town.plan, root.transform);
            context.AddObjectToAsset("town", root);
            context.AddObjectToAsset("plan", new TextAsset(town.plan) { name = "Town layout plan" });
            context.SetMainObject(root);
        }

        static Mesh[] TreeModels(AssetImportContext context)
        {
            context.DependsOnArtifact(CountryExteriorMountainBuilder.TreeModelPath);
            return AssetDatabase.LoadAllAssetsAtPath(CountryExteriorMountainBuilder.TreeModelPath).OfType<Mesh>().ToArray();
        }

        // Every version of a species fills the same outer dimensions, which tells which light tree belongs to a town tree.
        static Mesh[] LightTree(Mesh tree, Mesh[] models)
        {
            tree.RecalculateBounds();
            var light = models.Where(model => !model.name.EndsWith(CountryExteriorMountainBuilder.FarSuffix))
                .OrderBy(model => (model.bounds.size - tree.bounds.size).sqrMagnitude).First();
            return new[] { light, models.Single(model => model.name == light.name + CountryExteriorMountainBuilder.FarSuffix) };
        }

        static void AddKerbs(AssetImportContext context, string plan, Transform root)
        {
            context.DependsOnSourceAsset(GroundWeights);
            var mesh = TownCurbs.Build(plan, File.ReadAllBytes(GroundWeights));
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Kerb stone", enableInstancing = true };
            material.SetColor("_BaseColor", new Color(.6f, .58f, .52f));
            material.SetFloat("_Smoothness", .12f);
            context.AddObjectToAsset("mesh/kerbs", mesh);
            context.AddObjectToAsset("material/kerbs", material);
            var kerbs = new GameObject("Kerbs", typeof(MeshFilter), typeof(MeshRenderer));
            kerbs.transform.SetParent(root, false);
            kerbs.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = kerbs.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void AddMarker(string name, float[] position, Transform parent)
        {
            if (position is not { Length: 3 }) return;
            var marker = new GameObject(name).transform;
            marker.SetParent(parent, false);
            marker.localPosition = Vector(position);
        }

        static Transform Group(string path, Dictionary<string, Transform> groups)
        {
            if (groups.TryGetValue(path, out var existing)) return existing;
            int slash = path.LastIndexOf('/');
            var group = new GameObject(path[(slash + 1)..]).transform;
            group.SetParent(Group(slash < 0 ? "" : path[..slash], groups), false);
            groups[path] = group;
            return group;
        }

        static Vector3 Vector(float[] values) => new(values[0], values[1], values[2]);
        static Color ColorValue(float[] values) => new(values[0], values[1], values[2], values[3]);

        static Mesh ReadMesh(BinaryReader reader, Geometry geometry)
        {
            var vertices = new Vector3[geometry.vertices];
            var normals = new Vector3[geometry.vertices];
            var uv = new Vector2[geometry.vertices];
            for (int i = 0; i < vertices.Length; ++i)
            {
                vertices[i] = new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                normals[i] = new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                uv[i] = new(reader.ReadSingle(), reader.ReadSingle());
            }
            var mesh = new Mesh
            {
                indexFormat = vertices.Length > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16,
                vertices = vertices,
                normals = normals,
                uv = uv,
                subMeshCount = geometry.indices.Length
            };
            for (int i = 0; i < geometry.indices.Length; ++i)
            {
                var indices = new int[geometry.indices[i]];
                for (int j = 0; j < indices.Length; ++j) indices[j] = reader.ReadInt32();
                mesh.SetTriangles(indices, i, false);
            }
            mesh.RecalculateTangents();
            return mesh;
        }

        static Material CreateGround(string plan, Func<string, Texture2D> texture)
        {
            var wall = JsonUtility.FromJson<Outline>(plan).wallOutline;
            float x = wall.Min(p => p.x), z = wall.Min(p => p.z);
            var material = new Material(GroundShader()) { name = "Town ground", enableInstancing = true };
            material.SetTexture("_Splat", texture(GroundWeights));
            material.SetVector("_SplatRect", new Vector4(x, z, wall.Max(p => p.x) - x, wall.Max(p => p.z) - z));
            SetGroundLayers(material, texture);
            return material;
        }

        static Shader GroundShader() => Shader.Find("WarSimulation/Town Ground")
            ?? throw new InvalidDataException("Missing town shader WarSimulation/Town Ground");

        static void SetGroundLayers(Material material, Func<string, Texture2D> texture)
        {
            material.SetTexture("_GrassMap", texture("Assets/Images/Textures/grass3.png"));
            foreach (var (layer, source) in new[] { ("Earth", "TownEarth"), ("Stone", "Cobble") })
            {
                material.SetTexture("_" + layer + "Map", texture(Textures + source + "_BaseColor.png"));
                material.SetTexture("_" + layer + "Normal", texture(Textures + source + "_Normal.png"));
            }
        }

        static Material CreateSurface(Surface source, Texture2D albedo, Texture2D normal)
        {
            bool transparent = source.opacity < .99f;
            var shaderName = source.roof ? "WarSimulation/City Roof Palette" :
                source.tone && !transparent && !source.cutout ? "WarSimulation/City Surface Tone" :
                "Universal Render Pipeline/Lit";
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidDataException("Missing town shader " + shaderName);
            var material = new Material(shader) { name = source.name, enableInstancing = true };
            var color = ColorValue(source.color);
            color.a = source.opacity;
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", albedo);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_Smoothness", Mathf.Clamp01(1 - source.roughness));
            material.SetFloat("_Metallic", source.metallic);
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", source.bump);
                material.EnableKeyword("_NORMALMAP");
            }
            if (source.roof)
            {
                material.SetColor("_SpecColor", ColorValue(source.roofShade));
                material.SetColor("_EmissionColor", ColorValue(source.roofEdge));
            }
            else if (shaderName == "WarSimulation/City Surface Tone")
            {
                material.EnableKeyword("_TOWN_LAYOUT_TONE");
            }
            else if (source.emission > 0)
            {
                material.EnableKeyword("_EMISSION");
                if (source.emissionColor is { Length: >= 3 })
                {
                    material.SetColor("_EmissionColor", new Color(source.emissionColor[0], source.emissionColor[1], source.emissionColor[2], 1f) * source.emission);
                }
                else
                {
                    material.SetTexture("_EmissionMap", albedo);
                    material.SetColor("_EmissionColor", color * source.emission);
                }
            }
            if (source.cutout)
            {
                material.SetFloat("_AlphaClip", 1);
                material.SetFloat("_Cutoff", .42f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            if (transparent)
            {
                material.SetFloat("_Surface", 1);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetShaderPassEnabled("ShadowCaster", false);
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            return material;
        }
    }
}
