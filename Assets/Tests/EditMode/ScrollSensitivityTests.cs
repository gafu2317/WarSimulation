using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public sealed class ScrollSensitivityTests
{
    [Test]
    public void EveryShippedPrefabScrollUsesTheSharedWheelSensitivity()
    {
        var wrong = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .SelectMany(path => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<ScrollRect>(true)
                .Where(scroll => scroll.scrollSensitivity != UiScroll.Sensitivity).Select(scroll => path + ":" + scroll.name))
            .ToArray();
        Assert.That(wrong, Is.Empty);
    }
}
