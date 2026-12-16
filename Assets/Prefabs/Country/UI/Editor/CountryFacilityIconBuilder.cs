using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using static CountryGovernmentBuilder;

public static class CountryFacilityIconBuilder
{
    internal const string Art = "Assets/Images/UI/Country/Controls/FacilityEmblems-v1.png";
    private const string Folder = "Assets/Prefabs/Country/UI/";
    private static readonly string[] Names = { "戦士学校", "魔法学校", "教会", "精霊使役学校", "鍛冶場", "図書館", "広場", "酒場", "天文台", "闘技場", "美術館", "診療所", "カジノ", "衛兵所", "金融屋" };

    [MenuItem("WarSim/Country/Set Up Facility Icons")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before updating facility prefabs.");
        AssetDatabase.ImportAsset(Art);
        CountryButtonSpriteImporter.Import(Art, new[] {
            Region("Spirit", 28, 715, 319, 339), Region("Blacksmith", 384, 721, 344, 289),
            Region("Library", 759, 719, 310, 299), Region("Plaza", 1100, 717, 327, 331),
            Region("Tavern", 51, 371, 303, 301), Region("Observatory", 400, 366, 305, 324),
            Region("Arena", 742, 366, 329, 319), Region("Museum", 1113, 366, 311, 304),
            Region("Clinic", 21, 40, 340, 294), Region("Casino", 405, 38, 314, 254),
            Region("Guardhouse", 755, 33, 305, 316), Region("Finance", 1110, 24, 320, 313)
        });
        var importer = (TextureImporter)AssetImporter.GetAtPath(Art); importer.isReadable = false; importer.SaveAndReimport();
        foreach (string name in new[] { "CountryFacilityBanner", "CountryFacilityPopup", "CountryGovernment" })
        {
            string path = Folder + name + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (name == "CountryFacilityBanner") ApplyBanner(root);
                if (name == "CountryFacilityPopup") ApplyPopup(root);
                CountryGovernmentControlsBuilder.FacilityIllustrations(root);
                CountryPaletteBuilder.Apply(root); PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        Debug.Log("15 shared facility icons updated. The open scene was not saved or reloaded.");
    }

    private static SpriteRect Region(string name, int x, int y, int width, int height) => new() { name = "Facility-" + name, rect = new Rect(x, y, width, height) };

    internal static void ApplyBanner(GameObject root)
    {
        var face = root.transform.Find("Face");
        var rect = Child(face, "Symbol"); rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, .5f);
        rect.anchoredPosition = new Vector2(14, 0); rect.sizeDelta = new Vector2(56, 56);
        var symbol = Configure(rect);
        var label = face.Find("Label").GetComponent<TextMeshProUGUI>();
        label.rectTransform.offsetMin = new Vector2(80, 0); label.rectTransform.offsetMax = new Vector2(-8, 0);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        Set(root.GetComponent<CountryFacilityBanner>(), ("_symbol", symbol));
        CountryTextLayoutBuilder.Banner(root);
    }

    internal static void ApplyPopup(GameObject root)
    {
        var panel = root.transform.Find("Modal/Panel");
        var symbol = Configure(Top(panel, "Symbol", 36, 36, 96, 96));
        Top(panel, "Title", 148, 28, 596, 76);
        Top(panel, "Category", 148, 114, 600, 56);
        Set(root.GetComponent<CountryFacilityPopup>(), ("_symbol", symbol));
    }

    private static CountryFacilitySymbol Configure(RectTransform rect)
    {
        var symbol = Add<CountryFacilitySymbol>(rect.gameObject); symbol.raycastTarget = false;
        SetArray(symbol, "_icons", CountryGovernmentControlsBuilder.FacilityIcons());
        symbol.SetFacility("戦士学校");
        return symbol;
    }
}
