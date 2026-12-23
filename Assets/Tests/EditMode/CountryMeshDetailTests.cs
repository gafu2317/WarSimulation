using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class CountryMeshDetailTests
{
    [TestCase("Assets/Models/Kingdom/CityV2/TownLayout.townlayout")]
    [TestCase("Assets/Prefabs/Kingdom/Comparison/ExteriorForest.prefab")]
    public void LighterMeshesCoverEveryPlacedModelAndKeepItsOutline(string path)
    {
        var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var levels = root.GetComponent<CountryMeshDetail>().meshes;
        var ungrouped = root.GetComponentsInChildren<MeshFilter>(true).Where(filter => filter.name != "Kerbs")
            .Select(filter => filter.sharedMesh).Distinct().Except(levels.Select(level => level.near));
        Assert.That(ungrouped, Is.Empty);
        foreach (var level in levels)
        {
            // Light trees have fewer, larger leaves; everything else only loses sub-pixel detail.
            float tolerance = path.EndsWith(".prefab") || level.near.name.Contains("Tree") ? .75f : .2f;
            foreach (var mesh in new[] { level.middle, level.far })
            {
                Assert.That(mesh.subMeshCount, Is.EqualTo(level.near.subMeshCount), level.near.name);
                Assert.That(mesh.GetIndexCount(0), Is.InRange(1, level.near.GetIndexCount(0) * 1.05f), level.near.name);
                Assert.That(Vector3.Distance(mesh.bounds.min, level.near.bounds.min), Is.LessThan(tolerance), level.near.name);
                Assert.That(Vector3.Distance(mesh.bounds.max, level.near.bounds.max), Is.LessThan(tolerance), level.near.name);
            }
        }
    }

    [Test]
    public void DetailLevelDoesNotFlickerAroundAThreshold()
    {
        foreach (float threshold in new[] { CountryMeshDetail.MiddleDistance, CountryMeshDetail.FarDistance })
        {
            int near = CountryMeshDetail.LevelAt(threshold - 20, 1), far = CountryMeshDetail.LevelAt(threshold + 20, near);
            Assert.That(far, Is.EqualTo(near + 1));
            Assert.That(CountryMeshDetail.LevelAt(threshold + 1, near), Is.EqualTo(near));
            Assert.That(CountryMeshDetail.LevelAt(threshold - 1, far), Is.EqualTo(far));
        }
    }
}
