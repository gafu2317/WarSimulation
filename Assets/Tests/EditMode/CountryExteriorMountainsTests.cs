using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WarSimulation.CountryComparison.Editor;

public sealed class CountryExteriorMountainsTests
{
    private const string TerrainMeshPath = "Assets/Prefabs/Kingdom/Comparison/Meshes/Exterior/MountainTerrain.asset";
    private const string ForestPath = "Assets/Prefabs/Kingdom/Comparison/ExteriorForest.prefab";
    private const string RocksPath = "Assets/Prefabs/Kingdom/Comparison/Meshes/Exterior/ExteriorRocks.asset";
    private const string TerrainMatPath = "Assets/Prefabs/Kingdom/Comparison/Materials/ExteriorTerrain.mat";
    private const string FoliageMatPath = "Assets/Prefabs/Kingdom/Comparison/Materials/ExteriorFoliage.mat";

    [Test]
    public void TerrainInsideWallsNeverRisesAboveTownGround()
    {
        Mesh terrain = AssetDatabase.LoadAssetAtPath<Mesh>(TerrainMeshPath);
        Assert.That(terrain, Is.Not.Null, "MountainTerrain.asset is missing.");

        Vector3[] verts = terrain.vertices;
        int[] tris = terrain.triangles;
        for (int i = 0; i < tris.Length; i += 3)
        {
            float d0 = CountryExteriorMountainField.SignedDistanceOutsideWall(new Vector2(verts[tris[i]].x, verts[tris[i]].z));
            float d1 = CountryExteriorMountainField.SignedDistanceOutsideWall(new Vector2(verts[tris[i + 1]].x, verts[tris[i + 1]].z));
            float d2 = CountryExteriorMountainField.SignedDistanceOutsideWall(new Vector2(verts[tris[i + 2]].x, verts[tris[i + 2]].z));
            Assert.That(d0 < -5f && d1 < -5f && d2 < -5f, Is.False,
                "Deep interior terrain triangle should have been excluded.");
        }

        for (int i = 0; i < verts.Length; i++)
        {
            Vector2 xz = new(verts[i].x, verts[i].z);
            float wallDist = CountryExteriorMountainField.SignedDistanceOutsideWall(xz);
            if (wallDist < -0.5f)
                Assert.That(verts[i].y, Is.LessThan(-0.003f), $"Interior terrain vertex protrudes at {verts[i]}.");
        }

        // Verify perimeter apron stays flat at BaseGroundY outside the river channel.
        for (int i = 0; i < 64; i++)
        {
            float a = i * Mathf.PI * 2f / 64f;
            Vector2 probe = CountryExteriorMountainField.BasinCenter + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 120f;
            float wallDist = CountryExteriorMountainField.SignedDistanceOutsideWall(probe);
            if (wallDist < 0f || wallDist > 14f) continue;
            CountryExteriorMountainField.RiverDistanceAndWaterY(probe, out float riverDist, out _);
            if (riverDist < 7.8f) continue;
            Assert.That(CountryExteriorMountainField.SampleHeight(probe), Is.EqualTo(CountryExteriorMountainField.BaseGroundY).Within(0.001f));
        }
    }

    [Test]
    public void RiverChannelStaysBelowWaterSurfaceOutsideWalls()
    {
        for (float x = -140f; x <= 38f; x += 20f)
        {
            float z = CountryExteriorMountainField.RiverCenterZ(x);
            Vector2 xz = new(x, z);
            CountryExteriorMountainField.RiverDistanceAndWaterY(xz, out float riverDist, out float waterY);
            Assert.That(riverDist, Is.LessThan(0.5f));
            Assert.That(CountryExteriorMountainField.SampleHeight(xz), Is.LessThan(waterY - 0.1f),
                $"West river channel blocked at ({x}, {z}).");
        }

        for (float x = 268f; x <= 450f; x += 20f)
        {
            float z = CountryExteriorMountainField.RiverCenterZ(x);
            Vector2 xz = new(x, z);
            CountryExteriorMountainField.RiverDistanceAndWaterY(xz, out float riverDist, out float waterY);
            Assert.That(riverDist, Is.LessThan(0.5f));
            Assert.That(CountryExteriorMountainField.SampleHeight(xz), Is.LessThan(waterY - 0.1f),
                $"East river channel blocked at ({x}, {z}).");
        }
    }

    [Test]
    public void ForestAndRocksClearWallsRiverAndGateRoads()
    {
        var forest = AssetDatabase.LoadAssetAtPath<GameObject>(ForestPath);
        Assert.That(forest, Is.Not.Null, $"Missing asset: {ForestPath}");
        MeshFilter[] plants = forest.GetComponentsInChildren<MeshFilter>();
        Assert.That(plants, Is.Not.Empty);
        foreach (MeshFilter plant in plants)
        {
            Vector3 position = plant.transform.position;
            Vector3 extents = plant.sharedMesh.bounds.extents;
            AssertClear(new Vector2(position.x, position.z), Mathf.Max(extents.x, extents.z) * plant.transform.localScale.x, plant.name);
        }

        Mesh rocks = AssetDatabase.LoadAssetAtPath<Mesh>(RocksPath);
        Assert.That(rocks, Is.Not.Null, $"Missing asset: {RocksPath}");
        foreach (Vector3 vertex in rocks.vertices) AssertClear(new Vector2(vertex.x, vertex.z), 0f, "Rock");
    }

    private static void AssertClear(Vector2 xz, float radius, string name)
    {
        CountryExteriorMountainField.RiverDistanceAndWaterY(xz, out float riverDist, out _);
        Assert.That(CountryExteriorMountainField.SignedDistanceOutsideWall(xz) - radius, Is.GreaterThanOrEqualTo(6f), $"{name} touches the wall at {xz}.");
        Assert.That(riverDist - radius, Is.GreaterThanOrEqualTo(3.5f), $"{name} stands in the river at {xz}.");
        Assert.That(Vector2.Distance(xz, CountryExteriorMountainField.SouthGate) - radius, Is.GreaterThanOrEqualTo(14f), $"{name} blocks the South Gate at {xz}.");
        Assert.That(Vector2.Distance(xz, CountryExteriorMountainField.EastGate) - radius, Is.GreaterThanOrEqualTo(14f), $"{name} blocks the East Gate at {xz}.");
    }

    [Test]
    public void SavedExteriorAssetsAndCameraClearTerrain()
    {
        foreach (string matPath in new[] { TerrainMatPath, FoliageMatPath })
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Assert.That(mat, Is.Not.Null, $"Missing material: {matPath}");
            Assert.That(mat.shader, Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(mat.shader), Is.False, $"Shader error in {mat.shader.name}");
        }

        foreach (string meshPath in new[] { TerrainMeshPath, RocksPath })
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            Assert.That(mesh, Is.Not.Null);
            Assert.That(float.IsFinite(mesh.bounds.center.x) && float.IsFinite(mesh.bounds.size.y), Is.True);
        }

        Vector3 backDir = Quaternion.Euler(41.05f, 0f, 0f) * -Vector3.forward;
        (Vector3 pos, Vector3 target)[] views =
        {
            (new Vector3(154f, 91.37f, 32.96f), new Vector3(154f, 6f, 134f)),
            (new Vector3(154f, 215f, -245f), new Vector3(154f, 6f, -5f)),
            (new Vector3(154f, 6f, 28f) + backDir * 280f, new Vector3(154f, 6f, 28f)),
            (new Vector3(154f, 6f, -112f) + backDir * 280f, new Vector3(154f, 6f, -112f))
        };

        foreach (var (pos, target) in views)
        {
            float groundAtCam = CountryExteriorMountainField.SampleHeight(new Vector2(pos.x, pos.z));
            Assert.That(pos.y, Is.GreaterThan(groundAtCam + 30f), $"Camera {pos} too close to terrain ({groundAtCam}).");

            // Sightline check between camera and target.
            for (int step = 1; step < 12; step++)
            {
                float t = step / 12f;
                Vector3 samplePos = Vector3.Lerp(pos, target, t);
                float h = CountryExteriorMountainField.SampleHeight(new Vector2(samplePos.x, samplePos.z));
                Assert.That(samplePos.y, Is.GreaterThan(h + 2f), $"Sightline blocked at {samplePos} (terrain {h}).");
            }
        }
    }
}
