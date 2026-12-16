using TMPro;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static CountryGovernmentBuilder;
using Theme = CountryGovernmentTheme;

public static class CountryGovernmentControlsBuilder
{
    internal const string TabArt = "Assets/Images/UI/Country/Controls/GameTab-v1.png";
    internal const string SchoolArt = "Assets/Images/UI/Country/Controls/SchoolEmblems-v1.png";

    public static void Government(GameObject root)
    {
        var shell = root.transform.Find("Window/Shell");
        foreach (Transform tab in shell.Find("Header/Navigation"))
        {
            TabArtwork(tab.GetComponent<UnityEngine.UI.Button>());
            var icon = Top(tab, "Icon", 14, 28, 56, 56).GetComponent<UnityEngine.UI.Image>();
            if (tab.name == "Income") icon.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/Images/UI/Country/Controls/AllocationCoin-v1.png").OfType<Sprite>().Single();
            var label = tab.Find("TabLabel").GetComponent<TextMeshProUGUI>(); label.fontSize = 36;
            label.rectTransform.offsetMin = new Vector2(84, 0); label.rectTransform.offsetMax = new Vector2(-12, 0);
            tab.Find("Label").gameObject.SetActive(false);
        }
        foreach (string mode in new[] { "Upgrade", "New" }) TabArtwork(shell.Find("Main/Construction/Modes/" + mode).GetComponent<UnityEngine.UI.Button>());
        FacilityIllustrations(root);
        var confirm = shell.Find("Footer/Confirm").GetComponent<UnityEngine.UI.Button>();
        ((RectTransform)confirm.transform).sizeDelta = new Vector2(440, 112);
        Command(confirm, MenuIcon("budget-v1"));
        ((RectTransform)shell.Find("Footer/Status")).offsetMax = new Vector2(-504, -8);
        var panel = root.GetComponent<CountryGovernmentPanel>();
        Set(panel, ("_confirmIcon", confirm.transform.Find("Icon").GetComponent<UnityEngine.UI.Image>()));
        Set(panel, ("_lockIcon", AssetDatabase.LoadAllAssetsAtPath("Assets/Images/UI/Country/Controls/AllocationLock-v1.png").OfType<Sprite>().Single()));
        Set(panel, ("_reportSeal", AssetDatabase.LoadAllAssetsAtPath("Assets/Images/UI/Country/ReportWaxSeal-v1.png").OfType<Sprite>().Single()));
        SetArray(panel, "_confirmIcons", new[] { MenuIcon("budget-v1"), MenuIcon("budget-v1"), MenuIcon("construction-v1"), MenuIcon("training-v1") });
        CountryConstructionSignBuilder.Apply(root);
        CountryCommandMotifsBuilder.ApplyGovernment(root);
    }

    public static void Training(GameObject root)
    {
        var icons = SchoolIcons();
        for (int i = 0; i < icons.Length; i++)
        {
            var button = root.transform.Find("Schools/School" + (i + 1)).GetComponent<UnityEngine.UI.Button>(); TabArtwork(button);
            var icon = Image(Top(button.transform, "Icon", 16, 24, 64, 64), Color.white); icon.sprite = icons[i]; icon.preserveAspect = true;
            var label = button.transform.Find("Label").GetComponent<TextMeshProUGUI>(); label.fontSize = 32;
            label.rectTransform.offsetMin = new Vector2(88, 8); label.rectTransform.offsetMax = new Vector2(-12, -8);
        }
        FacilityIllustrations(root);
    }
    public static void FacilityIllustrations(GameObject root)
    {
        var icons = FacilityIcons();
        foreach (var symbol in root.GetComponentsInChildren<CountryFacilitySymbol>(true))
        {
            SetArray(symbol, "_icons", icons);
            var data = new SerializedObject(symbol); symbol.SetFacility(data.FindProperty("_facility").stringValue);
            PrefabUtility.RecordPrefabInstancePropertyModifications(symbol);
        }
    }
    public static void TabArtwork(UnityEngine.UI.Button button)
    {
        var sprite = AssetDatabase.LoadAllAssetsAtPath(TabArt).OfType<Sprite>().Single();
        var root = (RectTransform)button.transform;
        var shadowRect = Fill(root, "Shadow", new Vector2(0, 12), new Vector2(0, -12)); shadowRect.anchoredPosition += Vector2.down * 4;
        var shadow = PanelImage(shadowRect, CountryButtonBorderBuilder.Shadow); shadowRect.SetAsFirstSibling();
        var face = PanelImage(Fill(root, "Surface", new Vector2(0, 12), new Vector2(0, -12)), Color.white);
        var focusRect = Fill(root, "Focus", new Vector2(-4, 8), new Vector2(4, -8));
        var focus = PanelImage(focusRect, Theme.Ink); focus.enabled = false; focusRect.SetSiblingIndex(1);
        foreach (var image in new[] { shadow, face, focus })
        { image.sprite = sprite; image.type = UnityEngine.UI.Image.Type.Sliced; image.pixelsPerUnitMultiplier = 8; }
        face.material = focus.material = CountryButtonBorderBuilder.Material;
        button.targetGraphic = face;
        root.Find("Selected").GetComponent<UnityEngine.UI.Graphic>().enabled = false;
        Theme.SelectTab(button, false); CountryButtonFeedbackBuilder.Configure(button);
    }
    private static UnityEngine.UI.Image PanelImage(RectTransform rect, Color tint)
    {
        if (rect.TryGetComponent<CountryGovernmentPlate>(out var plate)) UnityEngine.Object.DestroyImmediate(plate);
        return Image(rect, tint);
    }
    internal static Sprite[] FacilityIcons()
    {
        var sprites = AssetDatabase.LoadAllAssetsAtPath(CountryFacilityIconBuilder.Art).OfType<Sprite>().ToArray();
        var facilities = new[] { "Spirit", "Blacksmith", "Library", "Plaza", "Tavern", "Observatory", "Arena", "Museum", "Clinic", "Casino", "Guardhouse", "Finance" };
        return SchoolIcons().Concat(facilities.Select(name => sprites.Single(sprite => sprite.name == "Facility-" + name))).ToArray();
    }
    private static Sprite[] SchoolIcons()
    {
        var sprites = AssetDatabase.LoadAllAssetsAtPath(SchoolArt).OfType<Sprite>().ToArray();
        return new[] { "School-Warrior", "School-Magic", "School-Church" }.Select(name => sprites.Single(sprite => sprite.name == name)).ToArray();
    }

    internal static void Command(UnityEngine.UI.Button button, Sprite motif)
    {
        var icon = Image(Top(button.transform, "Icon", 20, 28, 56, 56), Color.white);
        icon.sprite = motif; icon.preserveAspect = true; icon.raycastTarget = true;
        var label = button.transform.Find("Label").GetComponent<TextMeshProUGUI>(); label.rectTransform.offsetMin = new Vector2(92, 8);
        label.fontSize = 32; label.enableAutoSizing = false;
        foreach (var plate in button.GetComponentsInChildren<CountryGovernmentPlate>(true)) plate.Configure(0, plate.name == "Frame" || plate.name == "Focus" ? 2.5f : 0, 0);
        CountryButtonFeedbackBuilder.Configure(button);
    }
    private static Sprite MenuIcon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Images/Icons/Country/" + name + ".png");
}
