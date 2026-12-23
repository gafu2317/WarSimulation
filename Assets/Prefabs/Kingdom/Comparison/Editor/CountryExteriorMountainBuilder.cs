using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace WarSimulation.CountryComparison.Editor
{
    public static class CountryExteriorMountainBuilder
    {
        public const string RootObjectName = "Exterior mountains";
        public const string MeshFolder = "Assets/Prefabs/Kingdom/Comparison/Meshes/Exterior";
        public const string MaterialFolder = "Assets/Prefabs/Kingdom/Comparison/Materials";
        public const string TerrainMeshPath = MeshFolder + "/MountainTerrain.asset";
        public const string ForestPrefabPath = "Assets/Prefabs/Kingdom/Comparison/ExteriorForest.prefab";
        public const string RocksMeshPath = MeshFolder + "/ExteriorRocks.asset";
        public const string RiverMeshPath = "Assets/Prefabs/Kingdom/Comparison/Meshes/ApprovedTownRiver.asset";
        public const string TerrainMatPath = MaterialFolder + "/ExteriorTerrain.mat";
        public const string TreeModelPath = "Assets/Models/Kingdom/Exterior/ExteriorTrees.fbx";
        public const string FarSuffix = " Far";
        public const string RocksMatPath = MaterialFolder + "/ExteriorRocks.mat";
        public const string FoliageMatPath = MaterialFolder + "/ExteriorFoliage.mat";

        private const string ScenePath = "Assets/Scenes/Country.unity";
        private const string CityTextures = "Assets/Models/Kingdom/CityV2/Textures/";
        private const float CameraFarClip = 1100f;

        // Distances outside the wall (m): scenery fades into the camera background before the terrain ends.
        private const float HazeStart = 130f;
        private const float HazeEnd = 190f;
        private const float TerrainEnd = 205f;
        private const float PlantEnd = 165f;

        private const int GridCells = 180;
        private const float HalfSpan = 345f;

        private static readonly Color[] RockPalette = { Hex(0x464B52), Hex(0x555B63), Hex(0x646970), Hex(0x757675), Hex(0x837E77) };

        private sealed class MeshBuffer
        {
            public readonly List<Vector3> vertices = new();
            public readonly List<Vector3> normals = new();
            public readonly List<Color32> colors = new();
            public readonly List<int> triangles = new();

            public int AddIndexedVertex(Vector3 pos, Vector3 normal, Color col)
            {
                int idx = vertices.Count;
                vertices.Add(pos);
                normals.Add(normal.sqrMagnitude < 1e-6f ? Vector3.up : normal.normalized);
                colors.Add(col);
                return idx;
            }

            public void AddIndexTri(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }

            public Mesh ToMesh(string name)
            {
                Mesh mesh = new()
                {
                    name = name,
                    indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
                };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0, true);
                return mesh;
            }
        }

        [MenuItem("WarSim/Country/Build Exterior Mountains")]
        public static void BuildMenu()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || EditorApplication.isPlaying || EditorApplication.isCompiling)
                throw new InvalidOperationException("Open Country.unity in Edit Mode before building exterior mountains.");
            var view = Object.FindAnyObjectByType<CountryComparisonView>();
            if (view == null || view.gameObject.scene != scene)
                throw new InvalidOperationException("CountryComparisonView is missing from Country.unity.");

            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Build exterior mountains");
            try
            {
                BuildInScene(view);
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(undo);
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene))
                    throw new IOException("Could not save Country.unity.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        internal static void BuildInScene(CountryComparisonView view)
        {
            EnsureFolder(MeshFolder);
            EnsureFolder(MaterialFolder);

            Material terrainMat = CreateOrUpdateTerrainMaterial();
            Material foliageMat = CreateOrUpdateFoliageMaterial(FoliageMatPath, LoadTex("TownTree_BaseColor.png"));
            Material rocksMat = CreateOrUpdateFoliageMaterial(RocksMatPath, Texture2D.whiteTexture);

            Mesh terrainMesh = SaveMesh(BuildTerrainMesh(), TerrainMeshPath);
            System.Random rng = new(20261223);
            GameObject forest = BuildForest(rng, foliageMat, out int treeCount, out int bushCount);
            Mesh rocks = SaveMesh(BuildRocks(rng, out int rockCount), RocksMeshPath);

            Transform existing = view.transform.Find(RootObjectName);
            if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

            GameObject root = new(RootObjectName);
            Undo.RegisterCreatedObjectUndo(root, "Create exterior mountains");
            root.transform.SetParent(view.transform, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;

            CreateChildMesh(root.transform, "Mountain terrain", terrainMesh, terrainMat, ShadowCastingMode.Off);
            PrefabUtility.InstantiatePrefab(forest, root.transform);
            CreateChildMesh(root.transform, "Exterior rocks", rocks, rocksMat, ShadowCastingMode.On);

            BuildRiver(view);
            DisableRendererOnly(view.transform.Find("Continuous meadow"));
            DisableRendererOnly(view.transform.Find("Hidden country meadow 0"));

            if (view.viewCamera != null)
            {
                Undo.RecordObject(view.viewCamera, "Set camera far clip plane");
                view.viewCamera.farClipPlane = CameraFarClip;
                EditorUtility.SetDirty(view.viewCamera);
            }

            EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
            Debug.Log($"Exterior mountains built: terrain {terrainMesh.vertexCount} verts / {terrainMesh.triangles.Length / 3} tris, " +
                      $"trees {treeCount}, bushes {bushCount}, rocks {rockCount}, farClip {CameraFarClip}.");
        }

        private static GameObject CreateChildMesh(Transform parent, string name, Mesh mesh, Material mat, ShadowCastingMode shadowMode)
        {
            GameObject go = new(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadowMode;
            r.receiveShadows = true;
            // Intentionally keep BatchingStatic off: the ground and rocks are single meshes, the trees are drawn by GPU instancing,
            // and BatchingStatic can hold stale GPU buffers across editor rebuilds.
            return go;
        }

        private static void DisableRendererOnly(Transform target)
        {
            if (target == null) return;
            MeshRenderer r = target.GetComponent<MeshRenderer>();
            if (r == null) return;
            Undo.RecordObject(r, "Hide replaced flat meadow renderer");
            r.enabled = false;
            EditorUtility.SetDirty(r);
        }

        private static void BuildRiver(CountryComparisonView view)
        {
            const int segments = 76;
            var river = view.transform.Find("River beyond city walls/Continuous central river").GetComponent<MeshFilter>();
            float west = CountryExteriorMountainField.TownCenter.x - 112f - HazeEnd;
            float east = CountryExteriorMountainField.EastGate.x + HazeEnd;
            var vertices = new List<Vector3>();
            var flow = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float x = Mathf.Lerp(west, east, i / (float)segments);
                float z = CountryExteriorMountainField.RiverCenterZ(x);
                float haze = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HazeStart, HazeEnd,
                    CountryExteriorMountainField.SignedDistanceOutsideWall(new Vector2(x, z))));
                foreach (float side in new[] { -CountryExteriorMountainField.RiverHalfWidth, CountryExteriorMountainField.RiverHalfWidth })
                {
                    vertices.Add(river.transform.InverseTransformPoint(new Vector3(x, CountryExteriorMountainField.RiverWaterY(x), z + side)));
                    flow.Add(new Vector3(x - west, side, haze));
                }
                if (i == 0) continue;
                int n = i * 2;
                triangles.AddRange(new[] { n - 2, n - 1, n, n - 1, n + 1, n });
            }
            Mesh mesh = new() { name = "Continuous river at the modern quay" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(2, flow);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Undo.RecordObject(river, "Shorten the river");
            river.sharedMesh = SaveMesh(mesh, RiverMeshPath);
        }

        private static Mesh BuildTerrainMesh()
        {
            int stride = GridCells + 1;
            int totalVerts = stride * stride;
            Vector3[] vertices = new Vector3[totalVerts];
            Vector3[] normals = new Vector3[totalVerts];
            Vector2[] uvs = new Vector2[totalVerts];
            Color[] colors = new Color[totalVerts];
            float[] wallDists = new float[totalVerts];

            for (int iz = 0; iz <= GridCells; iz++)
            {
                float tz = (iz / (float)GridCells) * 2f - 1f;
                float wz = CountryExteriorMountainField.BasinCenter.y + HalfSpan * tz;
                for (int ix = 0; ix <= GridCells; ix++)
                {
                    float tx = (ix / (float)GridCells) * 2f - 1f;
                    float wx = CountryExteriorMountainField.BasinCenter.x + HalfSpan * tx;
                    int idx = iz * stride + ix;
                    Vector2 xz = new(wx, wz);
                    TerrainSample s = CountryExteriorMountainField.Sample(xz);
                    vertices[idx] = new Vector3(wx, s.height, wz);
                    normals[idx] = CountryExteriorMountainField.SampleNormal(xz, 2.5f);
                    uvs[idx] = xz;
                    colors[idx] = new Color(s.roadMask, s.bankMask, s.forestMask, s.ridgeAo);
                    wallDists[idx] = CountryExteriorMountainField.SignedDistanceOutsideWall(xz);
                }
            }

            List<int> triangles = new(GridCells * GridCells * 6);
            for (int iz = 0; iz < GridCells; iz++)
            {
                for (int ix = 0; ix < GridCells; ix++)
                {
                    int i00 = iz * stride + ix;
                    int i10 = i00 + 1;
                    int i01 = i00 + stride;
                    int i11 = i01 + 1;

                    TryAddTerrainTri(triangles, vertices, wallDists, i00, i01, i11);
                    TryAddTerrainTri(triangles, vertices, wallDists, i00, i11, i10);
                }
            }

            Mesh mesh = new()
            {
                name = "Exterior mountain terrain",
                indexFormat = totalVerts > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void TryAddTerrainTri(List<int> triangles, Vector3[] vertices, float[] wallDists, int a, int b, int c)
        {
            // Only skip triangles well inside the walls so the outer wall perimeter never gets sawtooth cutouts.
            if (wallDists[a] < -5.0f && wallDists[b] < -5.0f && wallDists[c] < -5.0f) return;
            if (Mathf.Min(wallDists[a], Mathf.Min(wallDists[b], wallDists[c])) > TerrainEnd) return;
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        private static GameObject BuildForest(System.Random rng, Material material, out int treeCount, out int bushCount)
        {
            var models = new Dictionary<string, Mesh>();
            foreach (MeshFilter filter in AssetDatabase.LoadAssetAtPath<GameObject>(TreeModelPath).GetComponentsInChildren<MeshFilter>())
                models[filter.name] = filter.sharedMesh;
            GameObject forest = new("Forest");
            var placed = new List<Vector2>();
            treeCount = 0;
            bushCount = 0;

            for (int attempt = 0; attempt < 60000 && treeCount < 1100; attempt++)
            {
                Vector2 xz = RandomPoint(rng);
                float wallDist = CountryExteriorMountainField.SignedDistanceOutsideWall(xz);
                if (wallDist < 17f || wallDist > PlantEnd) continue;
                CountryExteriorMountainField.RiverDistanceAndWaterY(xz, out float riverDist, out _);
                bool riverbank = riverDist > 9.5f && riverDist < 20f;
                float density = CountryExteriorMountainField.WoodDensity(xz);
                float chance = Mathf.Max(density, riverbank ? 0.3f : 0.006f) * Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(70f, PlantEnd, wallDist));
                if (rng.NextDouble() > chance || !IsOpenGround(xz, 9.5f, 0.8f)) continue;
                float scale = Lerp(rng, 1.05f, 1.75f);
                if (TooClose(xz, placed, 3.1f * scale)) continue;

                // Species keep to their own stands: firs on high ground, willows along the river.
                float stand = CountryExteriorMountainField.Noise(xz * 0.028f + new Vector2(5.2f, 88.1f)) + Lerp(rng, -0.16f, 0.16f);
                float height = CountryExteriorMountainField.SampleHeight(xz);
                string species = riverbank && rng.NextDouble() < 0.7 ? "Willow"
                    : stand + Mathf.Clamp(height * 0.012f, 0f, 0.25f) > 0.62f ? "Fir"
                    : stand > 0.42f ? "Oak" : stand > 0.24f ? "Maple" : "Birch";
                AddPlant(species, xz, height - 0.25f, scale);
                placed.Add(xz);
                treeCount++;
            }

            for (int attempt = 0; attempt < 30000 && bushCount < 420; attempt++)
            {
                Vector2 xz = RandomPoint(rng);
                float wallDist = CountryExteriorMountainField.SignedDistanceOutsideWall(xz);
                if (wallDist < 9f || wallDist > 130f) continue;
                float density = CountryExteriorMountainField.WoodDensity(xz);
                // Bushes soften the edge of the woods and the foot of the wall.
                float chance = Mathf.Max(density * (1f - density) * 3f, wallDist < 22f ? 0.3f * CountryExteriorMountainField.Noise(xz * 0.07f) : 0.05f);
                if (rng.NextDouble() > chance || !IsOpenGround(xz, 7f, 0.75f) || TooClose(xz, placed, 2.6f)) continue;
                AddPlant("Bush", xz, CountryExteriorMountainField.SampleHeight(xz) - 0.12f, Lerp(rng, 0.8f, 1.6f));
                placed.Add(xz);
                bushCount++;
            }
            forest.AddComponent<CountryMeshDetail>().meshes = models.Where(model => !model.Key.EndsWith(FarSuffix))
                .Select(model => new CountryMeshDetail.Levels { near = model.Value, middle = model.Value, far = models[model.Key + FarSuffix] }).ToArray();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(forest, ForestPrefabPath);
            Object.DestroyImmediate(forest);
            return prefab;

            void AddPlant(string name, Vector2 xz, float y, float scale)
            {
                GameObject plant = CreateChildMesh(forest.transform, name, models[name], material, ShadowCastingMode.On);
                plant.transform.SetPositionAndRotation(new Vector3(xz.x, y, xz.y), Quaternion.Euler(0f, Lerp(rng, 0f, 360f), 0f));
                plant.transform.localScale = new Vector3(scale, scale * Lerp(rng, 0.9f, 1.15f), scale);
            }
        }

        private static Mesh BuildRocks(System.Random rng, out int rockCount)
        {
            MeshBuffer rocks = new();
            var placed = new List<Vector2>();
            rockCount = 0;
            for (int attempt = 0; attempt < 40000 && rockCount < 150; attempt++)
            {
                Vector2 xz = RandomPoint(rng);
                float wallDist = CountryExteriorMountainField.SignedDistanceOutsideWall(xz);
                if (wallDist < 14f || wallDist > PlantEnd) continue;
                CountryExteriorMountainField.RiverDistanceAndWaterY(xz, out float riverDist, out _);
                Vector3 normal = CountryExteriorMountainField.SampleNormal(xz, 3f);
                // Boulders lie where a rock face meets the grass, and along the river.
                bool foot = wallDist < 90f && normal.y < 0.93f && normal.y > 0.68f;
                if (!foot && riverDist > 14f && rng.NextDouble() > 0.003) continue;
                if (!IsOpenGround(xz, 6.6f, 0.68f) || TooClose(xz, placed, 5f)) continue;
                float scale = Lerp(rng, 0.9f, foot ? 3.4f : 1.6f);
                AddRockCluster(rocks, new Vector3(xz.x, CountryExteriorMountainField.SampleHeight(xz) - scale * 0.3f, xz.y),
                    scale, Lerp(rng, 0f, Mathf.PI * 2f), normal, rng);
                placed.Add(xz);
                rockCount++;
            }
            return rocks.ToMesh("Exterior natural rocks");
        }

        private static Vector2 RandomPoint(System.Random rng) => CountryExteriorMountainField.BasinCenter
            + new Vector2(Lerp(rng, -112f - PlantEnd, 112f + PlantEnd), Lerp(rng, -140f - PlantEnd, 140f + PlantEnd));

        private static bool IsOpenGround(Vector2 xz, float riverClearance, float minNormalY)
        {
            CountryExteriorMountainField.RiverDistanceAndWaterY(xz, out float riverDist, out _);
            return riverDist >= riverClearance
                && CountryExteriorMountainField.RoadDistance(xz) >= 8.5f
                && Vector2.Distance(xz, CountryExteriorMountainField.SouthGate) >= 24f
                && Vector2.Distance(xz, CountryExteriorMountainField.EastGate) >= 24f
                && CountryExteriorMountainField.SampleNormal(xz, 3f).y >= minNormalY;
        }

        private static bool TooClose(Vector2 p, List<Vector2> others, float minDist)
        {
            float minSq = minDist * minDist;
            for (int i = 0; i < others.Count; i++)
            {
                if ((others[i] - p).sqrMagnitude < minSq) return true;
            }
            return false;
        }

        private static void AddRockCluster(MeshBuffer buf, Vector3 basePos, float scale, float yaw, Vector3 slopeNormal, System.Random rng)
        {
            Quaternion align = Quaternion.FromToRotation(Vector3.up, Vector3.Lerp(Vector3.up, slopeNormal, 0.45f));
            Quaternion rot = align * Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
            int count = rng.Next(1, 4);
            for (int i = 0; i < count; i++)
            {
                float subScale = i == 0 ? scale : scale * Lerp(rng, 0.42f, 0.72f);
                Vector3 localOff = i == 0
                    ? Vector3.zero
                    : new Vector3(Lerp(rng, -0.8f, 0.8f) * scale, -subScale * 0.16f, Lerp(rng, -0.8f, 0.8f) * scale);
                Vector3 rad = new(
                    subScale * Lerp(rng, 0.85f, 1.25f),
                    subScale * Lerp(rng, 0.55f, 0.90f),
                    subScale * Lerp(rng, 0.80f, 1.20f));
                Color low = RockPalette[rng.Next(0, 2)];
                Color high = RockPalette[rng.Next(2, RockPalette.Length)];
                AddBoulder(buf, basePos, rot, localOff, rad, low, high, rng);
            }
        }

        private static readonly Vector3[] OctSphereDirs = BuildOctSphereDirs();

        private static Vector3[] BuildOctSphereDirs()
        {
            // Normalized vertices of an octahedron subdivided once? Simple 2-ring + poles = 14 verts, 24 tris.
            List<Vector3> pts = new() { Vector3.up, Vector3.down };
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                pts.Add(new Vector3(Mathf.Cos(a) * 0.88f, 0.44f, Mathf.Sin(a) * 0.88f).normalized);
            }
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 3f;
                pts.Add(new Vector3(Mathf.Cos(a) * 0.94f, -0.32f, Mathf.Sin(a) * 0.94f).normalized);
            }
            return pts.ToArray();
        }

        private static readonly int[] OctSphereTris =
        {
            // Top cap (0 -> ringA 2..7)
            0, 3, 2,  0, 4, 3,  0, 5, 4,  0, 6, 5,  0, 7, 6,  0, 2, 7,
            // Middle belt (ringA 2..7 <-> ringB 8..13)
            2, 3, 8,  3, 9, 8,   3, 4, 9,  4, 10, 9,  4, 5, 10, 5, 11, 10,
            5, 6, 11, 6, 12, 11, 6, 7, 12, 7, 13, 12, 7, 2, 13, 2, 8, 13,
            // Bottom cap (1 -> ringB 8..13)
            1, 8, 9,  1, 9, 10,  1, 10, 11, 1, 11, 12, 1, 12, 13, 1, 13, 8
        };

        private static void AddBoulder(
            MeshBuffer buf,
            Vector3 origin,
            Quaternion rot,
            Vector3 localCenter,
            Vector3 radii,
            Color lowCol,
            Color highCol,
            System.Random rng)
        {
            int[] idx = new int[OctSphereDirs.Length];
            for (int i = 0; i < OctSphereDirs.Length; i++)
            {
                Vector3 d = OctSphereDirs[i];
                float jitter = Lerp(rng, 0.72f, 1.24f);
                // Flatten rock undersides slightly so they seat solidly into slopes.
                float yScale = d.y < 0f ? 0.65f : 1.0f;
                Vector3 local = localCenter + new Vector3(d.x * radii.x, d.y * radii.y * yScale, d.z * radii.z) * jitter;
                Vector3 n = (rot * d).normalized;
                Color col = Color.Lerp(lowCol, highCol, Mathf.Clamp01(n.y * 0.75f + 0.30f));
                col.a = Mathf.Clamp01(0.76f + 0.24f * Mathf.Clamp01(n.y * 0.5f + 0.5f));
                idx[i] = buf.AddIndexedVertex(origin + rot * local, n, col);
            }

            for (int t = 0; t < OctSphereTris.Length; t += 3)
                buf.AddIndexTri(idx[OctSphereTris[t]], idx[OctSphereTris[t + 1]], idx[OctSphereTris[t + 2]]);
        }

        private static Material CreateOrUpdateTerrainMaterial()
        {
            Shader shader = Shader.Find("WarSimulation/Country Exterior Terrain")
                ?? throw new InvalidOperationException("Missing shader: WarSimulation/Country Exterior Terrain");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(TerrainMatPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "ExteriorTerrain" };
                AssetDatabase.CreateAsset(mat, TerrainMatPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetTexture("_GrassMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Images/Textures/grass3.png"));
            mat.SetTexture("_EarthMap", LoadTex("TownEarth_BaseColor.png"));
            mat.SetTexture("_EarthNormal", LoadTex("TownEarth_Normal.png"));
            mat.SetTexture("_RockMap", LoadTex("Rock_BaseColor.png"));
            mat.SetTexture("_RockNormal", LoadTex("Rock_Normal.png"));
            mat.SetFloat("_GrassTile", 7f);
            mat.SetFloat("_EarthTile", 8f);
            mat.SetFloat("_RockTile", 24f);
            mat.SetColor("_GrassColor", new Color(0.37f, 0.43f, 0.25f, 1f));
            mat.SetColor("_ForestFloorColor", new Color(0.72f, 0.70f, 0.62f, 1f));
            mat.SetColor("_RoadColor", new Color(0.92f, 0.87f, 0.75f, 1f));
            mat.SetColor("_BankColor", new Color(0.47f, 0.43f, 0.35f, 1f));
            mat.SetColor("_RockColor", new Color(0.66f, 0.63f, 0.56f, 1f));
            mat.SetColor("_AlpineColor", new Color(0.62f, 0.65f, 0.62f, 1f));
            mat.SetColor("_HazeColor", new Color(0.55f, 0.66f, 0.70f, 1f));
            mat.SetFloat("_HazeStart", HazeStart);
            mat.SetFloat("_HazeEnd", HazeEnd);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateFoliageMaterial(string path, Texture2D texture)
        {
            Shader shader = Shader.Find("WarSimulation/Country Exterior Foliage")
                ?? throw new InvalidOperationException("Missing shader: WarSimulation/Country Exterior Foliage");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetTexture("_BaseMap", texture);
            mat.SetFloat("_Smoothness", 0.08f);
            mat.SetColor("_HazeColor", new Color(0.55f, 0.66f, 0.70f, 1f));
            mat.SetFloat("_HazeStart", HazeStart);
            mat.SetFloat("_HazeEnd", HazeEnd);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D LoadTex(string filename)
        {
            string path = CityTextures + filename;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) throw new FileNotFoundException("Missing CityV2 texture: " + path);
            return tex;
        }

        private static Mesh SaveMesh(Mesh mesh, string path)
        {
            Mesh saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null)
            {
                mesh.UploadMeshData(false);
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            saved.Clear();
            saved.name = mesh.name;
            saved.indexFormat = mesh.indexFormat;
            saved.vertices = mesh.vertices;
            saved.normals = mesh.normals;
            saved.uv = mesh.uv;
            saved.colors32 = mesh.colors32;
            var flow = new List<Vector3>();
            mesh.GetUVs(2, flow);
            saved.SetUVs(2, flow);
            saved.SetTriangles(mesh.triangles, 0, true);
            saved.UploadMeshData(false);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(saved);
            return saved;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f).linear;
        }

        private static float Lerp(System.Random rng, float a, float b)
        {
            return a + (float)rng.NextDouble() * (b - a);
        }
    }
}
