#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WarSimulation.GrandStudy
{
    public static class GrandStudyUnityImporter
    {
        const string ManifestPath = "docs/Art/Records/GrandStudy/unity_export_manifest.json";
        const string ModelRoot = "Assets/Models/GrandStudy/Models";
        const string TextureRoot = "Assets/Models/GrandStudy/Textures";
        const string MaterialRoot = "Assets/Prefabs/GrandStudy/Materials";
        const string PrefabRoot = "Assets/Prefabs/GrandStudy/Objects";
        const string RoomPrefabPath = "Assets/Prefabs/GrandStudy/GrandStudyRoom.prefab";
        const string ScenePath = "Assets/Scenes/GrandStudyRoom.unity";
        const string ValidationPath = "docs/Art/Records/GrandStudy/unity_validation.json";

        [Serializable]
        class ExportModel
        {
            public string name;
            public string asset_type;
            public string fbx;
            public int parts;
            public int triangles;
            public float[] minimum;
            public float[] maximum;
            public string[] materials;
        }

        [Serializable]
        class ExportMaterial
        {
            public string name;
            public float[] base_color;
            public float metallic;
            public float roughness;
            public float alpha;
            public float normal_scale;
            public string wrap;
            public bool alpha_clip;
            public bool transparent;
            public bool double_sided;
            public string base_texture;
            public string normal_texture;
            public string mask_texture;
        }

        [Serializable]
        class RoomInstance
        {
            public string name;
            public string asset;
            public float[] location;
            public float rotation_z;
            public float[] scale;
        }

        [Serializable]
        class CameraData
        {
            public float[] location;
            public float[] target;
            public float lens;
            public float sensor_width;
            public float sensor_height;
            public string sensor_fit;
        }

        [Serializable]
        class RoomData
        {
            public RoomInstance[] instances;
            public CameraData camera;
        }

        [Serializable]
        class ExportManifest
        {
            public string blender;
            public string source;
            public ExportMaterial[] materials;
            public ExportModel[] models;
            public RoomData room;
        }

        [Serializable]
        class ModelValidation
        {
            public string name;
            public string fbx;
            public string prefab;
            public int rendererCount;
            public int materialCount;
            public int triangles;
            public Vector3 expectedSize;
            public Vector3 prefabSize;
            public float groundHeight;
            public bool usesUrpLit;
            public bool grounded;
            public bool dimensionsMatch;
            public string status;
        }

        [Serializable]
        class ValidationReport
        {
            public string unityVersion;
            public string scene;
            public string roomPrefab;
            public int expectedModels;
            public int importedFbx;
            public int createdPrefabs;
            public int roomInstances;
            public bool allUseUrpLit;
            public bool allGrounded;
            public bool allDimensionsMatch;
            public bool roomPrefabConnections;
            public bool cameraConfigured;
            public ModelValidation[] models;
            public string status;
        }

        [MenuItem("WarSim/Grand Study/Import Objects And Build Room")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Exit Play mode before importing the grand study.");

            var manifest = ReadManifest();
            Directory.CreateDirectory(MaterialRoot);
            Directory.CreateDirectory(PrefabRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(ValidationPath));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureTextures(manifest);
            var definitions = MaterialDefinitions(manifest);
            var urpMaterials = BuildAllMaterials(manifest, definitions);

            foreach (var model in manifest.models)
            {
                ConfigureModelImporter(model.fbx);
                BuildObjectPrefab(model, urpMaterials);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var roomPrefab = BuildRoomPrefab(manifest);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            BuildScene(manifest, roomPrefab);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var report = Validate(manifest);
            File.WriteAllText(ValidationPath, JsonUtility.ToJson(report, true));
            AssetDatabase.Refresh();
            if (report.status != "PASS")
                throw new InvalidOperationException("Grand study Unity validation failed. See " + ValidationPath);
            Debug.Log($"Grand study V2 imported: {report.createdPrefabs} prefabs, {report.roomInstances} room instances, {urpMaterials.Count} shared URP Lit materials.");
        }

        [MenuItem("WarSim/Grand Study/Import Objects And Build Room Prefab")]
        public static void BuildPrefabsOnly()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Exit Play mode before importing the grand study.");

            var manifest = ReadManifest();
            Directory.CreateDirectory(MaterialRoot);
            Directory.CreateDirectory(PrefabRoot);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureTextures(manifest);
            var definitions = MaterialDefinitions(manifest);
            var urpMaterials = BuildAllMaterials(manifest, definitions);

            foreach (var model in manifest.models)
            {
                ConfigureModelImporter(model.fbx);
                BuildObjectPrefab(model, urpMaterials);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            BuildRoomPrefab(manifest);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        static ExportManifest ReadManifest()
        {
            if (!File.Exists(ManifestPath))
                throw new FileNotFoundException("Grand study export manifest was not found.", ManifestPath);
            var manifest = JsonUtility.FromJson<ExportManifest>(File.ReadAllText(ManifestPath));
            if (manifest == null || manifest.models == null || manifest.models.Length != 73)
                throw new InvalidOperationException("Grand study manifest must contain exactly 73 models.");
            if (manifest.room == null || manifest.room.instances == null || manifest.room.instances.Length == 0)
                throw new InvalidOperationException("Grand study manifest has no room instances.");
            return manifest;
        }

        static IReadOnlyDictionary<string, ExportMaterial> MaterialDefinitions(ExportManifest manifest)
        {
            if (manifest.materials == null || manifest.materials.Length == 0)
                throw new InvalidOperationException("Grand study manifest has no material definitions.");
            return manifest.materials.ToDictionary(material => material.name, StringComparer.Ordinal);
        }

        static void ConfigureTextures(ExportManifest manifest)
        {
            var colorConfigured = new HashSet<string>(StringComparer.Ordinal);
            var normalConfigured = new HashSet<string>(StringComparer.Ordinal);
            var maskConfigured = new HashSet<string>(StringComparer.Ordinal);

            foreach (var def in manifest.materials)
            {
                var wrap = string.Equals(def.wrap, "clamp", StringComparison.OrdinalIgnoreCase)
                    ? TextureWrapMode.Clamp
                    : TextureWrapMode.Repeat;

                if (!string.IsNullOrEmpty(def.base_texture))
                {
                    var path = ToAssetPath(def.base_texture);
                    if (colorConfigured.Add(path))
                    {
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                        if (importer == null) throw new InvalidOperationException("Could not import texture: " + path);
                        importer.textureType = TextureImporterType.Default;
                        importer.sRGBTexture = true;
                        bool needsAlpha = def.alpha_clip || def.transparent;
                        importer.alphaSource = needsAlpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                        importer.alphaIsTransparency = needsAlpha;
                        importer.mipmapEnabled = true;
                        importer.wrapMode = wrap;
                        importer.filterMode = FilterMode.Trilinear;
                        importer.anisoLevel = 8;
                        importer.maxTextureSize = 1024;
                        importer.SaveAndReimport();
                    }
                }

                if (!string.IsNullOrEmpty(def.normal_texture))
                {
                    var path = ToAssetPath(def.normal_texture);
                    if (normalConfigured.Add(path))
                    {
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                        if (importer == null) throw new InvalidOperationException("Could not import normal map: " + path);
                        importer.textureType = TextureImporterType.NormalMap;
                        importer.sRGBTexture = false;
                        importer.mipmapEnabled = true;
                        importer.wrapMode = wrap;
                        importer.filterMode = FilterMode.Trilinear;
                        importer.anisoLevel = 8;
                        importer.maxTextureSize = 1024;
                        importer.SaveAndReimport();
                    }
                }

                if (!string.IsNullOrEmpty(def.mask_texture))
                {
                    var path = ToAssetPath(def.mask_texture);
                    if (maskConfigured.Add(path))
                    {
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                        if (importer == null) throw new InvalidOperationException("Could not import mask map: " + path);
                        importer.textureType = TextureImporterType.Default;
                        importer.sRGBTexture = false;
                        importer.alphaSource = TextureImporterAlphaSource.FromInput;
                        importer.alphaIsTransparency = false;
                        importer.mipmapEnabled = true;
                        importer.wrapMode = wrap;
                        importer.filterMode = FilterMode.Trilinear;
                        importer.anisoLevel = 4;
                        importer.maxTextureSize = 1024;
                        importer.SaveAndReimport();
                    }
                }
            }
        }

        static Dictionary<string, Material> BuildAllMaterials(
            ExportManifest manifest,
            IReadOnlyDictionary<string, ExportMaterial> definitions)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("Universal Render Pipeline/Lit shader is unavailable.");

            var result = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (var def in manifest.materials)
            {
                var matName = "GrandStudyV2_" + SanitizeFileName(def.name);
                var path = MaterialRoot + "/" + matName + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(shader) { name = matName };
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.shader = shader;
                mat.enableInstancing = true;

                // Reset keywords cleanly
                mat.DisableKeyword("_NORMALMAP");
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.DisableKeyword("_EMISSION");
                mat.DisableKeyword("_SPECULAR_SETUP");
                mat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
                mat.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                mat.SetFloat("_WorkflowMode", 1f);
                mat.SetFloat("_SpecularHighlights", 1f);
                mat.SetFloat("_EnvironmentReflections", 1f);
                mat.SetColor("_EmissionColor", Color.black);
                mat.SetTexture("_BaseMap", null);
                mat.SetTexture("_BumpMap", null);
                mat.SetTexture("_MetallicGlossMap", null);

                // Backface culling ON by default; double-sided only for intentional thin sheets (lace/sheer/glass/linen)
                mat.SetFloat("_Cull", def.double_sided ? 0f : 2f);

                float a = def.base_color != null && def.base_color.Length > 3 ? def.base_color[3] : def.alpha;
                var baseCol = def.base_color != null && def.base_color.Length >= 3
                    ? new Color(def.base_color[0], def.base_color[1], def.base_color[2], a)
                    : Color.white;
                mat.SetColor("_BaseColor", baseCol);
                mat.SetFloat("_Metallic", Mathf.Clamp01(def.metallic));
                mat.SetFloat("_Smoothness", 1f - Mathf.Clamp01(def.roughness));

                if (!string.IsNullOrEmpty(def.base_texture))
                {
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ToAssetPath(def.base_texture));
                    if (tex == null) throw new InvalidOperationException("Missing base texture: " + def.base_texture);
                    mat.SetTexture("_BaseMap", tex);
                }

                if (!string.IsNullOrEmpty(def.normal_texture))
                {
                    var ntex = AssetDatabase.LoadAssetAtPath<Texture2D>(ToAssetPath(def.normal_texture));
                    if (ntex == null) throw new InvalidOperationException("Missing normal texture: " + def.normal_texture);
                    mat.SetTexture("_BumpMap", ntex);
                    mat.SetFloat("_BumpScale", def.normal_scale > 0f ? def.normal_scale : 1f);
                    mat.EnableKeyword("_NORMALMAP");
                }

                if (!string.IsNullOrEmpty(def.mask_texture))
                {
                    var mtex = AssetDatabase.LoadAssetAtPath<Texture2D>(ToAssetPath(def.mask_texture));
                    if (mtex == null) throw new InvalidOperationException("Missing mask texture: " + def.mask_texture);
                    mat.SetTexture("_MetallicGlossMap", mtex);
                    mat.SetFloat("_Metallic", 1f);
                    mat.SetFloat("_Smoothness", 1f);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }

                if (def.alpha_clip)
                {
                    mat.SetFloat("_Surface", 0f);
                    mat.SetFloat("_AlphaClip", 1f);
                    mat.SetFloat("_Cutoff", 0.40f);
                    mat.SetFloat("_ZWrite", 1f);
                    mat.EnableKeyword("_ALPHATEST_ON");
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                    mat.SetOverrideTag("RenderType", "TransparentCutout");
                }
                else if (def.transparent)
                {
                    mat.SetFloat("_Surface", 1f);
                    mat.SetFloat("_Blend", 0f);
                    mat.SetFloat("_AlphaClip", 0f);
                    mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_ZWrite", 0f);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    mat.SetOverrideTag("RenderType", "Transparent");
                }
                else
                {
                    mat.SetFloat("_Surface", 0f);
                    mat.SetFloat("_AlphaClip", 0f);
                    mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                    mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                    mat.SetFloat("_ZWrite", 1f);
                    mat.renderQueue = -1;
                    mat.SetOverrideTag("RenderType", "Opaque");
                }

                EditorUtility.SetDirty(mat);
                result[def.name] = mat;
            }
            return result;
        }

        static void ConfigureModelImporter(string manifestPath)
        {
            var path = ToAssetPath(manifestPath);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("ModelImporter unavailable for " + path);
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.SaveAndReimport();
        }

        static void BuildObjectPrefab(ExportModel model, IReadOnlyDictionary<string, Material> urpMaterials)
        {
            var fbxPath = ToAssetPath(model.fbx);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (source == null) throw new InvalidOperationException("Could not load FBX: " + fbxPath);

            var prefabPath = PrefabRoot + "/" + model.name + ".prefab";
            bool exists = File.Exists(prefabPath);
            GameObject root = exists
                ? PrefabUtility.LoadPrefabContents(prefabPath)
                : new GameObject(model.name);
            try
            {
                root.name = model.name;
                // Remove old Visual & BoxCollider while preserving root GameObject/Transform FileIDs!
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                foreach (var oldCol in root.GetComponents<Collider>())
                    UnityEngine.Object.DestroyImmediate(oldCol);

                var visual = PrefabUtility.InstantiatePrefab(source) as GameObject;
                if (visual == null) throw new InvalidOperationException("Could not instantiate FBX: " + fbxPath);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                PrefabUtility.UnpackPrefabInstance(visual, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

                ReplaceMaterials(visual, model.name, urpMaterials);
                RemoveImportedColliders(visual);
                GroundVisual(root, visual);
                AddPlacementCollider(root, model.asset_type);

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                if (exists)
                    PrefabUtility.UnloadPrefabContents(root);
                else
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static void ReplaceMaterials(GameObject visual, string modelName, IReadOnlyDictionary<string, Material> urpMaterials)
        {
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(imported =>
                {
                    if (imported == null)
                        throw new InvalidOperationException($"Empty material slot on {modelName}/{renderer.name}");
                    var key = imported.name.Replace(" (Instance)", string.Empty);
                    if (!urpMaterials.TryGetValue(key, out var mat))
                        throw new InvalidOperationException($"Material '{key}' on {modelName} is missing from manifest.");
                    return mat;
                }).ToArray();

                if (modelName == "Ceiling_Coffer_2m")
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static void RemoveImportedColliders(GameObject visual)
        {
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(collider);
        }

        static void GroundVisual(GameObject root, GameObject visual)
        {
            var bounds = RendererBounds(root);
            visual.transform.localPosition += Vector3.down * bounds.min.y;
        }

        static void AddPlacementCollider(GameObject root, string assetType)
        {
            if (assetType == "Architecture" || assetType == "Furniture")
            {
                var bounds = RendererBounds(root);
                var collider = root.AddComponent<BoxCollider>();
                collider.center = root.transform.InverseTransformPoint(bounds.center);
                collider.size = bounds.size;
            }
        }

        static GameObject BuildRoomPrefab(ExportManifest manifest)
        {
            var modelsByName = manifest.models.ToDictionary(m => m.name, StringComparer.Ordinal);
            var prefabsByName = manifest.models.ToDictionary(
                m => m.name,
                m => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + "/" + m.name + ".prefab"),
                StringComparer.Ordinal);

            bool exists = File.Exists(RoomPrefabPath);
            GameObject root = exists
                ? PrefabUtility.LoadPrefabContents(RoomPrefabPath)
                : new GameObject("GrandStudyRoom");
            try
            {
                root.name = "GrandStudyRoom";
                var categoryRoots = new Dictionary<string, Transform>(StringComparer.Ordinal);
                var existingByName = new Dictionary<string, Transform>(StringComparer.Ordinal);

                for (int i = 0; i < root.transform.childCount; i++)
                {
                    var catTr = root.transform.GetChild(i);
                    categoryRoots[catTr.name] = catTr;
                    for (int j = 0; j < catTr.childCount; j++)
                    {
                        var child = catTr.GetChild(j);
                        existingByName[child.name] = child;
                    }
                }

                var keptNames = new HashSet<string>(StringComparer.Ordinal);
                foreach (var placement in manifest.room.instances)
                {
                    if (!modelsByName.TryGetValue(placement.asset, out var model) ||
                        !prefabsByName.TryGetValue(placement.asset, out var prefab) ||
                        prefab == null)
                        throw new InvalidOperationException("Missing prefab for room instance: " + placement.asset);

                    if (!categoryRoots.TryGetValue(model.asset_type, out var categoryRoot))
                    {
                        categoryRoot = new GameObject(model.asset_type).transform;
                        categoryRoot.SetParent(root.transform, false);
                        categoryRoots[model.asset_type] = categoryRoot;
                    }

                    keptNames.Add(placement.name);
                    Transform tr;
                    if (existingByName.TryGetValue(placement.name, out var existing) &&
                        PrefabUtility.GetCorrespondingObjectFromSource(existing.gameObject) == prefab)
                    {
                        tr = existing;
                        if (tr.parent != categoryRoot)
                            tr.SetParent(categoryRoot, false);
                    }
                    else
                    {
                        if (existing != null)
                            UnityEngine.Object.DestroyImmediate(existing.gameObject);
                        var inst = PrefabUtility.InstantiatePrefab(prefab, categoryRoot) as GameObject;
                        inst.name = placement.name;
                        tr = inst.transform;
                    }

                    tr.localPosition = MapGroundedPrefabPosition(placement, model);
                    tr.localRotation = Quaternion.Euler(0f, -placement.rotation_z * Mathf.Rad2Deg, 0f);
                    tr.localScale = new Vector3(placement.scale[0], placement.scale[2], placement.scale[1]);
                }

                // Remove any stale instances no longer in manifest
                foreach (var kv in existingByName)
                {
                    if (!keptNames.Contains(kv.Key) && kv.Value != null)
                        UnityEngine.Object.DestroyImmediate(kv.Value.gameObject);
                }

                return PrefabUtility.SaveAsPrefabAsset(root, RoomPrefabPath);
            }
            finally
            {
                if (exists)
                    PrefabUtility.UnloadPrefabContents(root);
                else
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static void BuildScene(ExportManifest manifest, GameObject roomPrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "GrandStudyRoom";
            var room = PrefabUtility.InstantiatePrefab(roomPrefab) as GameObject;
            room.name = "GrandStudyRoom";

            var cameraObject = new GameObject("GrandStudy Camera");
            var camera = cameraObject.AddComponent<Camera>();
            var cameraData = manifest.room.camera;
            cameraObject.transform.position = MapPosition(cameraData.location);
            cameraObject.transform.LookAt(MapPosition(cameraData.target));
            var sensorHeight = cameraData.sensor_height > 0f ? cameraData.sensor_height : 24f;
            camera.fieldOfView = 2f * Mathf.Atan(sensorHeight / (2f * Mathf.Max(cameraData.lens, 1f))) * Mathf.Rad2Deg;
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 100f;
            camera.tag = "MainCamera";
            camera.allowHDR = true;

            var keyObject = new GameObject("GrandStudy Key Light");
            var key = keyObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.4f;
            key.color = new Color(1f, 0.92f, 0.80f);
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.65f;
            keyObject.transform.rotation = Quaternion.Euler(42f, -32f, 0f);

            var fillObject = new GameObject("GrandStudy Window Fill");
            var fill = fillObject.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.range = 10f;
            fill.intensity = 22f;
            fill.color = new Color(0.80f, 0.88f, 1f);
            fill.shadows = LightShadows.Soft;
            fillObject.transform.position = new Vector3(-2.3f, 2.4f, 1.2f);

            var warmObject = new GameObject("GrandStudy Chandelier Warm");
            var warm = warmObject.AddComponent<Light>();
            warm.type = LightType.Point;
            warm.range = 9f;
            warm.intensity = 16f;
            warm.color = new Color(1f, 0.84f, 0.62f);
            warm.shadows = LightShadows.None;
            warmObject.transform.position = new Vector3(0f, 2.45f, 0.42f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.34f, 0.38f);
            RenderSettings.reflectionIntensity = 0.65f;
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static ValidationReport Validate(ExportManifest manifest)
        {
            var records = manifest.models.Select(model =>
            {
                var prefabPath = PrefabRoot + "/" + model.name + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                return ValidateModel(model, prefab, prefabPath);
            }).ToList();

            var scene = SceneManager.GetSceneByPath(ScenePath);
            var roomPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoomPrefabPath);
            var report = new ValidationReport
            {
                unityVersion = Application.unityVersion,
                scene = ScenePath,
                roomPrefab = RoomPrefabPath,
                expectedModels = manifest.models.Length,
                importedFbx = manifest.models.Count(m => AssetDatabase.LoadAssetAtPath<GameObject>(ToAssetPath(m.fbx)) != null),
                createdPrefabs = records.Count(r => r.status == "PASS"),
                roomInstances = manifest.room.instances.Length,
                allUseUrpLit = records.All(r => r.usesUrpLit),
                allGrounded = records.All(r => r.grounded),
                allDimensionsMatch = records.All(r => r.dimensionsMatch),
                roomPrefabConnections = roomPrefab != null && roomPrefab.GetComponentsInChildren<Transform>(true).Length > manifest.room.instances.Length,
                cameraConfigured = scene.IsValid() && scene.GetRootGameObjects().Any(r => r.GetComponentInChildren<Camera>() != null),
                models = records.ToArray(),
            };
            report.status = report.importedFbx == report.expectedModels
                && report.createdPrefabs == report.expectedModels
                && report.allUseUrpLit
                && report.allGrounded
                && report.allDimensionsMatch
                && report.roomPrefabConnections
                && report.cameraConfigured
                ? "PASS"
                : "FAIL";
            return report;
        }

        static ModelValidation ValidateModel(ExportModel model, GameObject prefab, string prefabPath)
        {
            if (prefab == null)
                return new ModelValidation { name = model.name, fbx = model.fbx, prefab = prefabPath, status = "FAIL" };
            var renderers = prefab.GetComponentsInChildren<Renderer>(true);
            var materials = renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToArray();
            var bounds = RendererBounds(prefab);
            var expected = new Vector3(
                model.maximum[0] - model.minimum[0],
                model.maximum[2] - model.minimum[2],
                model.maximum[1] - model.minimum[1]);
            var usesUrp = materials.Length > 0 && materials.All(m => m.shader != null && m.shader.name == "Universal Render Pipeline/Lit");
            var grounded = Mathf.Abs(bounds.min.y) < 0.01f;
            var dimensionsMatch = Approximately(bounds.size, expected, 0.03f);
            return new ModelValidation
            {
                name = model.name,
                fbx = model.fbx,
                prefab = prefabPath,
                rendererCount = renderers.Length,
                materialCount = materials.Length,
                triangles = renderers.Sum(r => r is SkinnedMeshRenderer ? 0 : SubmeshTriangleCount(r.GetComponent<MeshFilter>()?.sharedMesh)),
                expectedSize = expected,
                prefabSize = bounds.size,
                groundHeight = bounds.min.y,
                usesUrpLit = usesUrp,
                grounded = grounded,
                dimensionsMatch = dimensionsMatch,
                status = renderers.Length > 0 && usesUrp && grounded && dimensionsMatch ? "PASS" : "FAIL",
            };
        }

        static Bounds RendererBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("No renderers found under " + root.name);
            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        static int SubmeshTriangleCount(Mesh mesh)
        {
            if (mesh == null) return 0;
            var count = 0;
            for (var i = 0; i < mesh.subMeshCount; i++) count += (int)mesh.GetIndexCount(i) / 3;
            return count;
        }

        static bool Approximately(Vector3 a, Vector3 b, float tol)
        {
            return Mathf.Abs(a.x - b.x) <= tol && Mathf.Abs(a.y - b.y) <= tol && Mathf.Abs(a.z - b.z) <= tol;
        }

        static string SanitizeFileName(string value)
        {
            var invalid = Path.GetInvalidFileNameChars().Concat(new[] { '/', '\\' }).ToHashSet();
            return new string(value.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        }

        static string ToAssetPath(string path) => path.StartsWith("Assets/", StringComparison.Ordinal) ? path : path.Replace('\\', '/');

        static Vector3 MapPosition(float[] src) => new Vector3(src[0], src[2], src[1]);

        static Vector3 MapGroundedPrefabPosition(RoomInstance placement, ExportModel model)
        {
            var pos = MapPosition(placement.location);
            pos.y += model.minimum[2] * placement.scale[2];
            return pos;
        }
    }
}
#endif
