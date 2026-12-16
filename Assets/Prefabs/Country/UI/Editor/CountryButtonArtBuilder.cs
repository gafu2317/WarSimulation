using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using static CountryGovernmentBuilder;

public static class CountryButtonArtBuilder
{
    private const string Art = "Assets/Images/UI/Country/Buttons/ExpeditionParts-v1.png";
    private const string CoinArt = "Assets/Images/UI/Country/Controls/AllocationCoin-v1.png";
    private const string LockArt = "Assets/Images/UI/Country/Controls/AllocationLock-v1.png";
    private const string ReportSealArt = "Assets/Images/UI/Country/ReportWaxSeal-v1.png";

    [MenuItem("WarSim/Country/Set Up Button Artwork")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before editing prefabs.");
        CountryButtonSpriteImporter.Import(CountryGovernmentControlsBuilder.TabArt, new[] {
            new SpriteRect { name = "Game-Tab", rect = new Rect(33, 84, 2032, 581), border = new Vector4(224, 160, 224, 160) }
        });
        CountryButtonSpriteImporter.Import(CountryGovernmentControlsBuilder.SchoolArt, new[] {
            new SpriteRect { name = "School-Warrior", rect = new Rect(128, 44, 482, 601) },
            new SpriteRect { name = "School-Magic", rect = new Rect(806, 44, 547, 642) },
            new SpriteRect { name = "School-Church", rect = new Rect(1528, 57, 571, 605) }
        });
        CountryButtonSpriteImporter.Import(CoinArt, new[] { new SpriteRect { name = "Allocation-Coin", rect = new Rect(362, 335, 547, 547) } });
        var coinImporter = (TextureImporter)AssetImporter.GetAtPath(CoinArt); coinImporter.maxTextureSize = 128; coinImporter.isReadable = false; coinImporter.SaveAndReimport();
        CountryButtonSpriteImporter.Import(LockArt, new[] { new SpriteRect { name = "Allocation-Lock", rect = new Rect(0, 0, 512, 512) } });
        var lockImporter = (TextureImporter)AssetImporter.GetAtPath(LockArt); lockImporter.maxTextureSize = 128; lockImporter.isReadable = false; lockImporter.SaveAndReimport();
        CountryButtonSpriteImporter.Import(ReportSealArt, new[] { new SpriteRect { name = "Report-WaxSeal", rect = new Rect(0, 0, 512, 512) } });
        var sealImporter = (TextureImporter)AssetImporter.GetAtPath(ReportSealArt); sealImporter.maxTextureSize = 256; sealImporter.isReadable = false; sealImporter.SaveAndReimport();
        CountryButtonSpriteImporter.Import(Art, new[] {
            new SpriteRect { name = "Expedition-Map", rect = new Rect(25, 104, 1217, 675) },
            new SpriteRect { name = "Expedition-Flag", rect = new Rect(1313, 95, 432, 628) }
        });
        SavePrefab("CountryTraining", CountryGovernmentControlsBuilder.Training);
        foreach (string name in new[] { "CountryGovernment", "CountryPersonnel", "CountryRosterConfirm" })
            SavePrefab(name, root => {
                if (name == "CountryGovernment") CountryGovernmentControlsBuilder.Government(root);
                foreach (var button in root.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                    if (!PrefabUtility.IsPartOfPrefabInstance(button) && button.name is "Back" or "Confirm" or "Cancel" or "Close" or "Action")
                    {
                        foreach (var plate in button.GetComponentsInChildren<CountryGovernmentPlate>(true))
                        {
                            var data = new SerializedObject(plate); data.FindProperty("_cut").floatValue = 0; data.ApplyModifiedPropertiesWithoutUndo();
                        }
                        Motion(button, 3, .012f, 0);
                    }
            });
        SavePrefab("CountryButtonGroup", root => {
            foreach (var button in root.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            {
                DisableEdges(button.transform.Find("Face"));
                Motion(button, 3, .025f, 0);
            }
        });
        SavePrefab("CountryHud", root => {
            foreach (var button in root.transform.Find("BottomLeftButtons").GetComponentsInChildren<UnityEngine.UI.Button>(true))
            {
                foreach (var feedback in button.GetComponents<CountryButtonFeedback>())
                    if (PrefabUtility.GetCorrespondingObjectFromSource(feedback) == null) UnityEngine.Object.DestroyImmediate(feedback);
                Motion(button, 3, .025f, 0);
            }
            ApplyExpedition(root.transform.Find("BottomRightButton"));
        });
        AssetDatabase.SaveAssets();
        Debug.Log("Country button artwork updated. The open scene was not saved or reloaded.");
    }

    private static void ApplyExpedition(Transform root)
    {
        var rect = (RectTransform)root; rect.sizeDelta = new Vector2(224, 208);
        root.GetComponent<UnityEngine.UI.Image>().enabled = false;
        var faceRect = Fill(root, "Face");
        var face = faceRect.GetComponent<UnityEngine.UI.Image>();
        face.sprite = Load("Expedition-Map"); face.type = UnityEngine.UI.Image.Type.Simple;
        face.preserveAspect = true; face.color = Color.white; face.raycastTarget = true;
        face.GetComponent<UnityEngine.UI.Mask>().enabled = false;
        DisableEdges(face.transform);
        var shadowRect = Fill(root, "Shadow"); shadowRect.anchoredPosition = new Vector2(0, -4); shadowRect.SetAsFirstSibling();
        var shadow = Image(shadowRect, new Color(.12f, .15f, .2f, .45f));
        shadow.sprite = face.sprite; shadow.preserveAspect = true;
        var button = root.GetComponent<UnityEngine.UI.Button>(); button.targetGraphic = face;
        var colors = button.colors; colors.normalColor = colors.selectedColor = colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(.72f, .72f, .72f); colors.disabledColor = CountryGovernmentTheme.DisabledFace;
        colors.fadeDuration = .08f; button.colors = colors;
        var icon = root.GetComponentsInChildren<UnityEngine.UI.Image>(true).First(image => image.name == "Icon");
        icon.sprite = Load("Expedition-Flag"); icon.raycastTarget = true;
        var flag = icon.rectTransform; flag.anchorMin = flag.anchorMax = new Vector2(.65f, 0); flag.pivot = new Vector2(.15f, 0);
        flag.sizeDelta = new Vector2(80, 112); flag.anchoredPosition = new Vector2(0, 96);
        var label = root.GetComponentsInChildren<TextMeshProUGUI>(true).First(text => text.name == "Label");
        label.rectTransform.offsetMin = new Vector2(-42, 20); label.rectTransform.offsetMax = new Vector2(42, 124);
        label.fontSize = 68; label.enableAutoSizing = false; label.raycastTarget = true;
        const string materialPath = "Assets/Prefabs/Country/UI/Materials/NotoSansJP-Regular SDF - Country Expedition.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(label.fontSharedMaterial) { name = "NotoSansJP-Regular SDF - Country Expedition" };
            AssetDatabase.CreateAsset(material, materialPath);
        }
        material.SetFloat("_OutlineWidth", .5f); material.EnableKeyword("OUTLINE_ON"); EditorUtility.SetDirty(material);
        label.fontSharedMaterial = material; label.UpdateMeshPadding();
        foreach (var component in new Component[] { rect, root.GetComponent<UnityEngine.UI.Image>(), face, face.GetComponent<UnityEngine.UI.Mask>(), button, icon, flag, label.rectTransform, label })
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        if (!root.TryGetComponent<CountryButtonShape>(out var shape)) shape = root.gameObject.AddComponent<CountryButtonShape>();
        var shapeData = new SerializedObject(shape); var images = shapeData.FindProperty("_images"); images.arraySize = 2;
        images.GetArrayElementAtIndex(0).objectReferenceValue = face; images.GetArrayElementAtIndex(1).objectReferenceValue = icon;
        shapeData.FindProperty("_label").objectReferenceValue = label.rectTransform;
        shapeData.ApplyModifiedPropertiesWithoutUndo(); PrefabUtility.RecordPrefabInstancePropertyModifications(shape);
        AlignExpeditionArtwork(root);
        Motion(button, 5, .055f, -4);
    }

    internal static void AlignExpeditionArtwork(Transform root)
    {
        var sprite = root.Find("Face").GetComponent<UnityEngine.UI.Image>().sprite;
        float height = ((RectTransform)root).rect.width * sprite.rect.height / sprite.rect.width;
        foreach (string name in new[] { "Face", "Shadow" })
        {
            var rect = (RectTransform)root.Find(name);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.right; rect.pivot = new Vector2(.5f, 0);
            rect.sizeDelta = new Vector2(0, height);
            rect.anchoredPosition = name == "Shadow" ? new Vector2(0, -4) : Vector2.zero;
            PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
        }
    }

    private static void DisableEdges(Transform face)
    {
        foreach (string name in new[] { "UpperEdge", "LowerEdge" })
        {
            var edge = face.Find(name);
            if (edge != null) { edge.gameObject.SetActive(false); PrefabUtility.RecordPrefabInstancePropertyModifications(edge.gameObject); }
        }
    }
    private static void Motion(UnityEngine.UI.Button button, float depth, float hover, float tilt)
    {
        CountryButtonFeedbackBuilder.Configure(button);
        var feedback = button.GetComponent<CountryButtonFeedback>();
        if (feedback == null) return;
        var data = new SerializedObject(feedback);
        data.FindProperty("_pressDepth").floatValue = depth; data.FindProperty("_hoverScale").floatValue = hover; data.FindProperty("_hoverTilt").floatValue = tilt;
        data.ApplyModifiedPropertiesWithoutUndo(); PrefabUtility.RecordPrefabInstancePropertyModifications(feedback);
    }
    private static Sprite Load(string name) => AssetDatabase.LoadAllAssetsAtPath(Art).OfType<Sprite>().First(sprite => sprite.name == name);
}
