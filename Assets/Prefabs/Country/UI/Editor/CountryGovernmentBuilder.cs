using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using Theme = CountryGovernmentTheme;

public static class CountryGovernmentBuilder
{
    private const string Folder = "Assets/Prefabs/Country/UI";
    private const string DataPath = "Assets/Data/Country/CountryGovernmentExample.asset";
    private const string FontPath = "Assets/Fonts/Noto_Sans_JP/static/NotoSansJP-Regular SDF.asset";
    private const float Outline = 2.5f;
    internal const float ScrollSensitivity = UiScroll.Sensitivity;
    private static readonly Color Background = Theme.Background, Panel = Theme.Panel, Face = Theme.Face;
    private static readonly Color TextColor = Theme.Text, Muted = Theme.Muted, Gold = Theme.Accent;
    private static readonly Color Border = Theme.Border, Recess = Theme.Recess;

    [MenuItem("WarSim/Country/Set Up Government UI")]
    public static void Build()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != "Assets/Scenes/Country.unity")
            throw new InvalidOperationException("Open the Country scene outside Play mode first.");
        var data = BuildData();
        SavePrefab("CountryGovernment", root => BuildWindow(root, data));
        using (var scope = new PrefabUtility.EditPrefabContentsScope(Folder + "/CountryHud.prefab"))
        {
            var root = scope.prefabContentsRoot.transform;
            var instance = root.Find("Government");
            if (instance == null)
            {
                instance = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/CountryGovernment.prefab"), root)).transform;
                instance.name = "Government";
            }
            var panel = instance.GetComponent<CountryGovernmentPanel>();
            Wire(root.Find("BottomLeftButtons/Buttons/Button1").GetComponent<UnityEngine.UI.Button>(), panel.OpenBudget);
            Wire(root.Find("BottomLeftButtons/Buttons/Button2").GetComponent<UnityEngine.UI.Button>(), panel.OpenTraining);
            Wire(root.Find("BottomLeftButtons/Buttons/Button3").GetComponent<UnityEngine.UI.Button>(), panel.OpenConstruction);
            var constructionLabel = root.Find("BottomLeftButtons/Buttons/Button3").GetComponentInChildren<TextMeshProUGUI>();
            constructionLabel.text = "建設";
            PrefabUtility.RecordPrefabInstancePropertyModifications(constructionLabel);
            foreach (var button in root.GetComponentsInChildren<UnityEngine.UI.Button>(true)) CountryButtonFeedbackBuilder.Configure(button);
        }
        AssetDatabase.SaveAssets();
        var government = Object.FindAnyObjectByType<CountryGovernmentPanel>(FindObjectsInactive.Include);
        var comparison = Object.FindAnyObjectByType<CountryComparisonView>();
        if (government != null && comparison != null)
        {
            var sceneData = new SerializedObject(government);
            foreach (var (field, value) in new (string, Object)[] {
                ("_cameraControls", comparison.viewCamera.GetComponent<CountryCameraController>()),
                ("_comparison", comparison),
                ("_facilityPopup", Object.FindAnyObjectByType<CountryFacilityPopup>(FindObjectsInactive.Include)) })
            {
                var property = sceneData.FindProperty(field);
                if (property.objectReferenceValue == null) property.objectReferenceValue = value;
            }
            sceneData.ApplyModifiedProperties();
        }
        foreach (var oldUI in Object.FindObjectsByType<CountryOperationTestUI>(FindObjectsInactive.Include))
        {
            if (!oldUI.enabled) continue;
            Undo.RecordObject(oldUI, "Disable old Country UI");
            oldUI.enabled = false;
        }
    }

    private static CountryGovernmentData BuildData()
    {
        var data = AssetDatabase.LoadAssetAtPath<CountryGovernmentData>(DataPath);
        if (data != null) return data;
        if (!AssetDatabase.IsValidFolder("Assets/Data/Country")) AssetDatabase.CreateFolder("Assets/Data", "Country");
        data = ScriptableObject.CreateInstance<CountryGovernmentData>();
        data.Facilities = new[] {
            Facility("戦士学校", 1, true, 100, 100, "訓練効果", Cost(350,120,60,2,"この学校でメンバーを訓練できる"), Cost(510,260,150,1,"訓練効果 100% → 120%"), PreviewLevels("WarriorAcademy")),
            Facility("魔法学校", 1, true, 80, 80, "訓練効果", Cost(400,110,80,2,"この学校でメンバーを訓練できる"), Cost(580,170,230,1,"訓練効果 100% → 120%"), PreviewLevels("ArcaneAcademy")),
            Facility("教会", 1, true, 60, 60, "訓練効果", Cost(300,100,50,2,"この学校でメンバーを訓練できる"), Cost(340,160,100,1,"訓練効果 100% → 120%"), PreviewSingle("Church")),
            Facility("精霊使役学校", 1, false, 90, 90, "施設効果", Cost(450,130,90,2,"ステータスを上昇させる"), Cost(630,250,255,1,"精霊施設の機能を強化する"), PreviewLevels("SpiritAcademy")),
            Facility("鍛冶場", 1, false, 70, 70, "武器製作の品質", Cost(380,100,80,2,"武器を製作できる"), Cost(350,210,220,1,"製作できる武器の品質が上がる"), PreviewSingle("Blacksmith")),
            Facility("図書館", 0, false, 80, 80, "施設効果", Cost(350,320,60,2,"施設の機能を利用できる"), Cost(620,120,60,1,"施設の機能を強化する"), PreviewSingle("Library")),
            Facility("天文台", 0, false, 80, 80, "施設効果", Cost(470,170,175,2,"施設の機能を利用できる"), Cost(680,100,100,1,"施設の機能を強化する"), PreviewSingle("Observatory")),
            Facility("広場", 0, false, 80, 80, "施設効果", Cost(360,160,140,2,"施設の機能を利用できる"), Cost(520,140,120,1,"施設の機能を強化する"), PreviewSingle("Plaza")),
            Facility("酒場", 0, false, 80, 80, "施設効果", Cost(340,240,70,2,"施設の機能を利用できる"), Cost(500,160,70,1,"施設の機能を強化する"), PreviewSingle("Tavern")),
            Facility("闘技場", 0, false, 80, 80, "施設効果", Cost(460,180,200,2,"施設の機能を利用できる"), Cost(660,150,180,1,"施設の機能を強化する"), PreviewSingle("Arena")),
            Facility("美術館", 0, false, 80, 80, "施設効果", Cost(440,190,150,2,"施設の機能を利用できる"), Cost(620,140,130,1,"施設の機能を強化する"), PreviewSingle("Museum")),
            Facility("診療所", 0, false, 80, 80, "施設効果", Cost(380,200,90,2,"施設の機能を利用できる"), Cost(540,150,80,1,"施設の機能を強化する"), PreviewSingle("Clinic")),
            Facility("カジノ", 0, false, 80, 80, "施設効果", Cost(480,180,140,2,"施設の機能を利用できる"), Cost(680,140,120,1,"施設の機能を強化する"), PreviewSingle("Casino")),
            Facility("衛兵所", 0, false, 80, 80, "施設効果", Cost(360,150,180,2,"施設の機能を利用できる"), Cost(520,120,160,1,"施設の機能を強化する"), PreviewSingle("Guardhouse")),
            Facility("金融屋", 0, false, 80, 80, "施設効果", Cost(450,170,160,2,"施設の機能を利用できる"), Cost(650,130,140,1,"施設の機能を強化する"), PreviewSingle("Bank"))
        };
        AssetDatabase.CreateAsset(data, DataPath);
        return data;
    }

    private static GameObject[] PreviewLevels(string prefix)
        => Enumerable.Range(1, 5).Select(lv => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Kingdom/CityV2/Prefabs/{prefix}_Lv{lv}.prefab")).ToArray();
    private static GameObject[] PreviewSingle(string name)
        => new[] { AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Kingdom/CityV2/Prefabs/{name}.prefab") };

    private static CountryGovernmentFacility Facility(string name, int level, bool school, int minimum, int funding, string effect, CountryGovernmentCost construction, CountryGovernmentCost upgrade, GameObject[] previews = null)
        => new() { Name = name, InitialLevel = level, TrainingSchool = school, Minimum = minimum, Funding = funding, EffectName = effect, Construction = construction, Upgrade = upgrade, PreviewPrefabs = previews ?? Array.Empty<GameObject>() };
    private static CountryGovernmentCost Cost(int money, int wood, int ore, int months, string effect)
        => new() { Money = money, Wood = wood, Ore = ore, Months = months, Effect = effect };

    private static void BuildWindow(GameObject root, CountryGovernmentData data)
    {
        Stretch(root.GetComponent<RectTransform>());
        var controller = Add<CountryGovernmentPanel>(root);
        var window = Fill(root.transform, "Window");
        var canvas = Add<Canvas>(window.gameObject); canvas.overrideSorting = true; canvas.sortingOrder = 50;
        Add<UnityEngine.UI.GraphicRaycaster>(window.gameObject);
        Image(window, Background).raycastTarget = true;
        var shell = Fill(window, "Shell"); var group = Add<CanvasGroup>(shell.gameObject);
        var header = TopFill(shell, "Header", 0, 112); Image(header, Panel);
        var headerLayout = Add<UnityEngine.UI.HorizontalLayoutGroup>(header.gameObject);
        headerLayout.padding = new RectOffset(32, 32, 0, 0); headerLayout.spacing = 16;
        headerLayout.childControlWidth = headerLayout.childControlHeight = true; headerLayout.childForceExpandWidth = false; headerLayout.childForceExpandHeight = true;
        var date = Label(Child(header, "Date"), "1月1日", 34, Gold); Column(date.rectTransform, 192, 0);
        var navigation = Child(header, "Navigation"); Column(navigation, 900, 1); Horizontal(navigation, 8);
        var navLayout = navigation.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>(); navLayout.padding = new RectOffset();
        string[] names = { "Income", "Budget", "Construction", "Training" }, labels = { "報告", "予算", "建設", "育成" }, icons = { "budget-v1", "budget-v1", "construction-v1", "training-v1" };
        var tabs = new UnityEngine.UI.Button[4];
        for (int i = 0; i < tabs.Length; i++)
        {
            var rect = Child(navigation, names[i]); Column(rect, 208, 0);
            tabs[i] = Button(rect, "", Panel);
            Tab(tabs[i]);
            Icon(Top(rect, "Icon", 24, 32, 48, 48), icons[i]);
            Label(Fill(rect, "TabLabel", new Vector2(88, 0), new Vector2(-16, 0)), labels[i], 34);
        }
        var wallet = Child(header, "Treasury"); Column(wallet, 224, 0);
        Icon(Top(wallet, "Icon", 0, 30, 52, 52), "budget-v1");
        var treasury = Label(Top(wallet, "Value", 64, 44, 160, 68), "0", 42);
        var main = Fill(shell, "Main", new Vector2(0, 128), new Vector2(0, -112));
        var pages = names.Select(name => Fill(main, name).gameObject).ToArray();
        BuildIncome(pages[0].transform, controller);
        BuildConstruction(pages[2].transform, controller);
        BuildTraining(pages[3].transform, controller);
        var footer = BottomFill(shell, "Footer", 128); Image(footer, Panel);
        Image(TopFill(footer, "Edge", 0, 1), Theme.Line);
        var back = PageButton(Child(footer, "Back"), Theme.CountryReturnText);
        Theme.PlacePageItem((RectTransform)back.transform, 0, Theme.PageBarInset, Theme.PageBarBackWidth);
        var confirm = Button(Right(footer, "Confirm", 32, 8, 344, 112), "配分を確定", Theme.Selected, true);
        var next = footer.Find("Next");
        if (next != null) Object.DestroyImmediate(next.gameObject);
        var status = Label(Fill(footer, "Status", new Vector2(292, 8), new Vector2(-408, -8)), "", 28, Muted); status.textWrappingMode = TextWrappingModes.Normal;
        CountryGovernmentArtBuilder.Apply(root);
        Set(controller, ("_data", data), ("_window", window.gameObject), ("_shell", group), ("_dateText", date), ("_treasuryText", treasury), ("_status", status),
            ("_backButton", back), ("_confirmButton", confirm), ("_confirmFrame", confirm.transform.Find("Frame").GetComponent<CountryGovernmentPlate>()), ("_confirmLabel", confirm.GetComponentInChildren<TextMeshProUGUI>()));
        SetArray(controller, "_tabs", tabs); SetArray(controller, "_pages", pages);
        CountryGovernmentControlsBuilder.Government(root);
        string glyphs = string.Concat(root.GetComponentsInChildren<TextMeshProUGUI>(true).Select(t => t.text))
            + string.Concat(data.Facilities.Select(f => f.Name + f.EffectName + f.Construction.Effect + f.Upgrade.Effect))
            + "受取済みまだはない月分使用中税収内戻確定計画案保存不足資金必要人追加種類今回変化閉じる未建設強化訓練停止効果の配分政務終える第〔〕詳細完了する決定する計画を外す補填着工取り消す登録する防衛メンバー工期用次回編成として解除0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ%＋→／・（）〈〉か月✓›‹";
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (!font.HasCharacters(glyphs) && !font.TryAddCharacters(glyphs, out string missing)) throw new InvalidOperationException("Missing government glyphs: " + missing);
        EditorUtility.SetDirty(font);
        foreach (var button in root.GetComponentsInChildren<UnityEngine.UI.Button>(true)) CountryButtonFeedbackBuilder.Configure(button);
        window.gameObject.SetActive(false);
    }

    private static void BuildIncome(Transform root, CountryGovernmentPanel panel)
    {
        SetArray(panel, "_resourceIcons", new[] { "budget-v1", "wood-v1", "ore-v1" }
            .Select(name => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Images/Icons/Country/" + name + ".png")).ToArray<Object>());
        var world = AssetDatabase.LoadAssetAtPath<CountryWorldMapData>("Assets/Data/Country/CountryWorldMap.asset");
        if (world != null) CountryExpeditionBuilder.ApplyReport(panel.gameObject, world);
    }

    private static void BuildConstruction(Transform root, CountryGovernmentPanel panel)
    {
        var modes = TopFill(root, "Modes", 96, 112, 40, 40); Image(modes, Color.clear);
        var upgrade = Button(Top(modes, "Upgrade", 0, 0, 220, 112), "強化", Panel); Tab(upgrade, true);
        var build = Button(Top(modes, "New", 228, 0, 220, 112), "新築", Panel); Tab(build, true);
        var symbol = Symbol(Top(root, "Symbol", 0, 0, 0, 0), "戦士学校"); symbol.gameObject.SetActive(false);
        Set(panel, ("_upgradeButton", upgrade), ("_newButton", build), ("_constructionSymbol", symbol));
    }

    private static void BuildTraining(Transform root, CountryGovernmentPanel panel) => CountrySoldierBuilder.ApplyTraining(root, panel);

    internal static UnityEngine.UI.ScrollRect Scroll(RectTransform root, bool verticalLayout = true)
    {
        var scroll = Add<UnityEngine.UI.ScrollRect>(root.gameObject); scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = ScrollSensitivity;
        var viewport = Fill(root, "Viewport", Vector2.zero, new Vector2(-28, 0));
        var maskImage = Image(viewport, Color.white); maskImage.sprite = null; maskImage.raycastTarget = true;
        Add<UnityEngine.UI.Mask>(viewport.gameObject).showMaskGraphic = false;
        var content = Child(viewport, "Content"); content.anchorMin = Vector2.up; content.anchorMax = Vector2.one; content.pivot = Vector2.up;
        content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
        var fitter = Add<UnityEngine.UI.ContentSizeFitter>(content.gameObject); fitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained; fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
        if (verticalLayout)
        {
            var layout = Add<UnityEngine.UI.VerticalLayoutGroup>(content.gameObject); layout.spacing = 12; layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
        }
        var barRect = Fill(root, "Scrollbar"); barRect.anchorMin = new Vector2(1, 0); barRect.anchorMax = Vector2.one; barRect.pivot = Vector2.one;
        barRect.sizeDelta = new Vector2(20, 0); barRect.anchoredPosition = Vector2.zero;
        Image(barRect, new Color(1, 1, 1, .001f)).raycastTarget = true;
        var handle = Fill(barRect, "Handle", new Vector2(7, 3), new Vector2(-7, -3)); var handleImage = Image(handle, Border); handleImage.raycastTarget = true;
        var bar = Add<UnityEngine.UI.Scrollbar>(barRect.gameObject); bar.direction = UnityEngine.UI.Scrollbar.Direction.BottomToTop; bar.handleRect = handle; bar.targetGraphic = handleImage;
        scroll.viewport = viewport; scroll.content = content; scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = UnityEngine.UI.ScrollRect.ScrollbarVisibility.AutoHide;
        return scroll;
    }

    internal static void SavePrefab(string name, Action<GameObject> build)
    {
        string path = Folder + "/" + name + ".prefab";
        bool exists = File.Exists(path); var root = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(name, typeof(RectTransform));
        try {
            root.layer = 5; build(root); CountryTextLayoutBuilder.Apply(name, root); CountryPaletteBuilder.Apply(root);
            foreach (var button in root.GetComponentsInChildren<UnityEngine.UI.Button>(true)) CountryButtonFeedbackBuilder.Configure(button);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { if (exists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root); }
    }
    internal static void Wire(UnityEngine.UI.Button button, UnityEngine.Events.UnityAction callback)
    {
        for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            if (button.onClick.GetPersistentTarget(i) == (callback.Target as Object) && button.onClick.GetPersistentMethodName(i) == callback.Method.Name) return;
        UnityEventTools.AddPersistentListener(button.onClick, callback);
    }
    internal static T Add<T>(GameObject root) where T : Component => root.TryGetComponent<T>(out var component) ? component : root.AddComponent<T>();
    internal static RectTransform Child(Transform parent, string name)
    {
        if (parent.Find(name) is RectTransform existing) return existing;
        var root = new GameObject(name, typeof(RectTransform)); root.layer = 5; root.transform.SetParent(parent, false); return (RectTransform)root.transform;
    }
    internal static void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; rect.localScale = Vector3.one; }
    internal static RectTransform Fill(Transform parent, string name, Vector2 min = default, Vector2 max = default) { var rect = Child(parent, name); Stretch(rect); rect.offsetMin = min; rect.offsetMax = max; return rect; }
    internal static RectTransform Top(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = Child(parent, name); rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up; rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height); return rect;
    }
    internal static RectTransform Right(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = Child(parent, name); rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one; rect.anchoredPosition = new Vector2(-x, -y); rect.sizeDelta = new Vector2(width, height); return rect;
    }
    internal static RectTransform TopFill(Transform parent, string name, float y, float height, float left = 0, float right = 0)
    {
        var rect = Child(parent, name); rect.anchorMin = Vector2.up; rect.anchorMax = Vector2.one; rect.pivot = Vector2.up; rect.sizeDelta = new Vector2(-left - right, height); rect.anchoredPosition = new Vector2(left, -y); return rect;
    }
    internal static RectTransform BottomFill(Transform parent, string name, float height)
    {
        var rect = Child(parent, name); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.right; rect.pivot = Vector2.zero; rect.sizeDelta = new Vector2(0, height); rect.anchoredPosition = Vector2.zero; return rect;
    }
    internal static RectTransform LeftColumn(Transform parent) { var rect = Fill(parent, "Left"); rect.anchorMax = new Vector2(.25f, 1); rect.offsetMax = new Vector2(-24, 0); return rect; }
    internal static RectTransform RightColumn(Transform parent) { var rect = Fill(parent, "Right"); rect.anchorMin = new Vector2(.25f, 0); rect.offsetMin = new Vector2(24, 0); return rect; }
    internal static void Layout(RectTransform rect, float height) { var layout = Add<UnityEngine.UI.LayoutElement>(rect.gameObject); layout.minHeight = layout.preferredHeight = height; layout.flexibleHeight = 0; }
    internal static void Column(RectTransform rect, float width, float flexible) { var layout = Add<UnityEngine.UI.LayoutElement>(rect.gameObject); layout.minWidth = width; layout.preferredWidth = width; layout.flexibleWidth = flexible; }
    internal static void Horizontal(RectTransform rect, float spacing, bool expand = false)
    {
        var layout = Add<UnityEngine.UI.HorizontalLayoutGroup>(rect.gameObject); layout.spacing = spacing; layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = expand; layout.childForceExpandHeight = true;
    }
    internal static UnityEngine.UI.Image Image(RectTransform rect, Color tint)
    {
        var image = Add<UnityEngine.UI.Image>(rect.gameObject); image.sprite = null;
        image.type = UnityEngine.UI.Image.Type.Simple; image.color = tint; image.raycastTarget = false; return image;
    }
    internal static CountryGovernmentPlate Plate(RectTransform rect, Color tint, float cut = 6, float stroke = 0)
    {
        if (rect.TryGetComponent<UnityEngine.UI.Image>(out var image)) Object.DestroyImmediate(image);
        Add<CanvasRenderer>(rect.gameObject);
        var plate = Add<CountryGovernmentPlate>(rect.gameObject);
        plate.color = tint; plate.raycastTarget = false; plate.Configure(cut, stroke);
        return plate;
    }
    private static CountryFacilitySymbol Symbol(RectTransform rect, string facility)
    {
        Add<CanvasRenderer>(rect.gameObject);
        var symbol = Add<CountryFacilitySymbol>(rect.gameObject); symbol.color = Gold; symbol.raycastTarget = false; symbol.SetFacility(facility);
        return symbol;
    }
    private static void Hide(Transform root, string name) { var child = root.Find(name); if (child != null) child.gameObject.SetActive(false); }
    internal static void Focus(RectTransform rect, float cut = 0)
    {
        var focus = Plate(Fill(rect, "Focus"), new Color32(169, 188, 210, 255), cut, Outline);
        focus.enabled = false; focus.transform.SetAsLastSibling();
    }
    private static void Icon(RectTransform rect, string name)
    {
        var image = Image(rect, Color.white); image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Images/Icons/Country/" + name + ".png"); image.type = UnityEngine.UI.Image.Type.Simple; image.preserveAspect = true;
    }
    internal static TextMeshProUGUI Label(RectTransform rect, string text, float size, Color? tint = null)
    {
        var label = Add<TextMeshProUGUI>(rect.gameObject); label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        label.fontSharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Materials/NotoSansJP-Regular SDF - Country HUD.mat");
        label.text = text; label.fontSize = size; label.fontStyle = FontStyles.Normal; label.enableAutoSizing = false;
        label.color = tint ?? TextColor; label.alignment = TextAlignmentOptions.MidlineLeft; label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap; label.overflowMode = TextOverflowModes.Overflow;
        return label;
    }
    internal static UnityEngine.UI.Button Button(RectTransform rect, string text, Color color, bool primary = false)
    {
        var image = Image(rect, Color.clear); image.raycastTarget = true;
        var face = Fill(rect, "Surface", new Vector2(Outline, 8 + Outline), new Vector2(-Outline, -8 - Outline));
        UnityEngine.UI.Graphic graphic;
        if (primary)
        {
            var shadow = Fill(rect, "Shadow", new Vector2(0, 5), new Vector2(0, -11));
            Plate(shadow, Recess, 0);
            var frame = Fill(rect, "Frame", new Vector2(0, 8), new Vector2(0, -8)); Plate(frame, Gold, 0);
            graphic = Plate(face, Color.white, 0);
            shadow.SetAsFirstSibling(); frame.SetSiblingIndex(1); face.SetSiblingIndex(2);
        }
        else
        {
            graphic = Image(face, Color.white); face.SetAsFirstSibling();
            Plate(Fill(rect, "Outline", new Vector2(0, 8), new Vector2(0, -8)), Theme.Line, 0, Outline);
        }
        var button = Add<UnityEngine.UI.Button>(rect.gameObject); button.targetGraphic = graphic; ButtonColors(button, color);
        var label = Label(Fill(rect, "Label", new Vector2(18, 8), new Vector2(-18, -8)), text, 36); label.alignment = TextAlignmentOptions.Center;
        Focus(rect);
        Fill(rect, "Focus", new Vector2(0, 8), new Vector2(0, -8));
        return button;
    }
    internal static UnityEngine.UI.Button PageButton(RectTransform rect, string text)
    {
        var rounded = AssetDatabase.LoadAssetAtPath<Sprite>(Folder + "/Shapes/RoundedPanel.png");
        foreach (string name in new[] { "Shadow", "Outline", "Icon" })
            if (rect.Find(name) is Transform part) Object.DestroyImmediate(part.gameObject);
        Image(rect, Color.clear).raycastTarget = true;
        var frame = Picture(Fill(rect, "Frame", new Vector2(0, 8), new Vector2(0, -8)), rounded);
        frame.color = Theme.Border; frame.gameObject.SetActive(true); frame.transform.SetAsFirstSibling();
        var focus = Picture(Fill(rect, "Focus", new Vector2(0, 8), new Vector2(0, -8)), rounded);
        focus.color = Theme.Accent; focus.enabled = false; focus.transform.SetSiblingIndex(1);
        var face = Picture(Fill(rect, "Surface", new Vector2(3, 11), new Vector2(-3, -11)), rounded);
        face.transform.SetSiblingIndex(2);
        var label = Label(Fill(rect, "Label", new Vector2(8, 8), new Vector2(-8, -8)), text, 32, Theme.Ink);
        label.alignment = TextAlignmentOptions.Center; label.transform.SetAsLastSibling();
        var button = Add<UnityEngine.UI.Button>(rect.gameObject);
        button.transition = UnityEngine.UI.Selectable.Transition.ColorTint;
        button.targetGraphic = face; Theme.Colors(button, Theme.Face);
        CountryButtonFeedbackBuilder.Configure(button);
        return button;
    }

    internal static UnityEngine.UI.Image Picture(RectTransform rect, Sprite sprite)
    {
        foreach (var graphic in rect.GetComponents<UnityEngine.UI.Graphic>().Where(g => g is not UnityEngine.UI.Image).ToArray())
            Object.DestroyImmediate(graphic);
        var image = Image(rect, Color.white); image.sprite = sprite; image.type = UnityEngine.UI.Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 4; image.raycastTarget = false;
        return image;
    }

    internal static void Tab(UnityEngine.UI.Button button, bool inset = false)
    {
        var rect = (RectTransform)button.transform;
        button.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
        Hide(rect, "Outline");
        Fill(rect, "Surface", new Vector2(0, 12), new Vector2(0, -12));
        var selected = BottomFill(rect, "Selected", 3); Image(selected, Gold); selected.anchoredPosition = new Vector2(0, 12);
        Hide(rect, "Separator");
        Focus(rect);
        Fill(rect, "Focus", new Vector2(0, 12), new Vector2(0, -12));
        CountryGovernmentControlsBuilder.TabArtwork(button);
    }
    private static void ButtonColors(UnityEngine.UI.Button button, Color normal)
    {
        Theme.Colors(button, normal);
    }
    internal static void Set(Object target, params (string field, Object value)[] fields)
    {
        var data = new SerializedObject(target); foreach (var field in fields) data.FindProperty(field.field).objectReferenceValue = field.value; data.ApplyModifiedPropertiesWithoutUndo();
    }
    internal static void SetArray(Object target, string field, Object[] values)
    {
        var data = new SerializedObject(target); var property = data.FindProperty(field); property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i]; data.ApplyModifiedPropertiesWithoutUndo();
    }
}
