using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace WarSimulation.CountryComparison.Editor
{
    public static class CountryTownsfolkBuilder
    {
        const string Source = "Assets/Prefabs/Combat/Character.prefab";
        const string PrefabPath = "Assets/Prefabs/Country/Town/CountryTownsperson.prefab";
        const float Height = 2f;

        [MenuItem("WarSim/Country/Set Up Townsfolk")]
        public static void Build()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.path != "Assets/Scenes/Country.unity")
                throw new InvalidOperationException("Open the Country scene outside Play mode first.");
            var prefab = BuildPrefab();
            var view = Object.FindAnyObjectByType<CountryComparisonView>();
            var town = view.cities.Last(city => city != null).transform;
            var plan = AssetDatabase.LoadAllAssetsAtPath(CountryLayoutInstaller.AssetPath).OfType<TextAsset>()
                .Single(asset => asset.name == "Town layout plan");

            var folk = view.transform.Find("Townsfolk")?.GetComponent<CountryTownsfolk>();
            if (folk == null)
            {
                folk = new GameObject("Townsfolk").AddComponent<CountryTownsfolk>();
                Undo.RegisterCreatedObjectUndo(folk.gameObject, "Add townsfolk");
                folk.transform.SetParent(view.transform, false);
            }
            var data = new SerializedObject(folk);
            data.FindProperty("_prefab").objectReferenceValue = prefab;
            data.FindProperty("_plan").objectReferenceValue = plan;
            data.FindProperty("_town").objectReferenceValue = town;
            data.FindProperty("_facilities").objectReferenceValue = Object.FindAnyObjectByType<CountryFacilityLayer>(FindObjectsInactive.Include);
            data.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // キャラの見た目を使い、足元を原点、身長を Height にそろえる。
        static CountryTownsperson BuildPrefab()
        {
            var source = PrefabUtility.LoadPrefabContents(Source);
            var root = new GameObject("CountryTownsperson");
            try
            {
                var character = Object.Instantiate(source, root.transform);
                character.name = "Character";
                character.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                var animation = new SerializedObject(character.GetComponent<CharacterAnimationController>());
                animation.FindProperty("_agent").objectReferenceValue = null;
                animation.FindProperty("_billboardLimitAngle").floatValue = 180;
                animation.ApplyModifiedPropertiesWithoutUndo();

                var bounds = VisibleBounds(character);
                character.transform.localScale *= Height / bounds.size.y;
                bounds = VisibleBounds(character);
                character.transform.localPosition = new Vector3(0, -bounds.min.y, 0);

                foreach (var animator in character.GetComponentsInChildren<Animator>(true))
                    animator.cullingMode = AnimatorCullingMode.CullCompletely;
                var swords = character.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Sword").Select(t => t.gameObject).ToArray();
                foreach (var sword in swords) sword.SetActive(false);
                var person = root.AddComponent<CountryTownsperson>();
                var data = new SerializedObject(person);
                var list = data.FindProperty("_swords");
                list.arraySize = swords.Length;
                for (int i = 0; i < swords.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = swords[i];
                data.ApplyModifiedPropertiesWithoutUndo();

                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath).GetComponent<CountryTownsperson>();
            }
            finally
            {
                Object.DestroyImmediate(root);
                PrefabUtility.UnloadPrefabContents(source);
            }
        }

        static Bounds VisibleBounds(GameObject character)
        {
            var renderers = character.GetComponentsInChildren<SpriteRenderer>(false);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
    }
}
