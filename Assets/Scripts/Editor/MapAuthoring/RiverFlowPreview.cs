using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WarSimulation.Combat.Map.EditorOnly
{
    public static class RiverFlowPreview
    {
        [MenuItem("WarSim/Map/川の流れを表示に反映")]
        public static void ApplyCurrent()
        {
            Apply(SceneManager.GetActiveScene());
            SceneView.RepaintAll();
        }

        private static void Apply(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (MapSceneHost host in root.GetComponentsInChildren<MapSceneHost>(true))
            {
                RiverRenderer renderer = host.GetComponent<RiverRenderer>();
                if (renderer == null) continue;
                MapData map = host.LastAppliedMap;
                if (map == null)
                {
                    foreach (string guid in AssetDatabase.FindAssets("t:BakedMapData"))
                    {
                        BakedMapData baked = AssetDatabase.LoadAssetAtPath<BakedMapData>(
                            AssetDatabase.GUIDToAssetPath(guid));
                        if (baked.BakeFingerprint != host.BakedRenderFingerprint) continue;
                        map = baked.CreateRuntimeMap();
                        break;
                    }
                }
                if (map == null) throw new InvalidOperationException("川の元MapDataが見つかりません: " + host.name);
                renderer.Render(map);
                EditorSceneManager.MarkSceneDirty(scene);
            }
        }

        [MenuItem("WarSim/Map/保存済みの川の流れを更新")]
        public static void ApplySavedScenes()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("先に編集中のSceneを保存してください。");
            Material material = Resources.Load<Material>("Combat/Map/StylizedRiver");
            if (material == null || ShaderUtil.ShaderHasError(material.shader))
                throw new InvalidOperationException("River shader failed to compile.");
            ApplySavedScene("Assets/Scenes/Combat/GafuTest.unity");
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes/BakedMaps" }))
                ApplySavedScene(AssetDatabase.GUIDToAssetPath(guid));
            if (!Application.isBatchMode) EditorSceneManager.RestoreSceneManagerSetup(setup);
            Debug.Log("RIVER_FLOW_APPLIED");
        }

        private static void ApplySavedScene(string path)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Apply(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException("川のSceneを保存できません: " + path);
        }
    }
}
