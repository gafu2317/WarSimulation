using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Swaps the meshes below this object for lighter ones as the Country camera zooms out.</summary>
public sealed class CountryMeshDetail : MonoBehaviour
{
    // Unity's own mesh LODs are ignored by GPU instancing, which the town needs to keep its draw calls low.
    [Serializable]
    public struct Levels
    {
        public Mesh near, middle, far;
        public readonly Mesh this[int level] => level == 0 ? near : level == 1 ? middle : far;
    }

    public const float MiddleDistance = 90f, FarDistance = 190f;
    const float Hysteresis = 6f;

    public Levels[] meshes;
    List<(MeshFilter filter, Levels levels)> filters;
    Camera viewCamera;
    int level;

    public static int LevelAt(float distance, int current) =>
        distance > FarDistance + (current == 2 ? -Hysteresis : Hysteresis) ? 2 :
        distance > MiddleDistance + (current >= 1 ? -Hysteresis : Hysteresis) ? 1 : 0;

    void Start()
    {
        viewCamera = Camera.main;
        var levels = meshes.ToDictionary(entry => entry.near);
        filters = GetComponentsInChildren<MeshFilter>(true).Where(filter => filter.sharedMesh != null && levels.ContainsKey(filter.sharedMesh))
            .Select(filter => (filter, levels[filter.sharedMesh])).ToList();
    }

    void LateUpdate()
    {
        if (viewCamera == null) return;
        int next = LevelAt(CountryCameraController.GroundDistance(viewCamera.transform), level);
        if (next == level) return;
        level = next;
        foreach (var (filter, levels) in filters) filter.sharedMesh = levels[level];
    }
}
