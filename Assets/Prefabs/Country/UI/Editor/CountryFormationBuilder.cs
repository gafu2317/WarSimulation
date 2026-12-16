using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using static CountryGovernmentBuilder;
using Object = UnityEngine.Object;

public static class CountryFormationBuilder
{
    private const string Folder = "Assets/Prefabs/Country/UI/";
    private const string ViewPath = Folder + "CountryFormationView.prefab";
    private static readonly string[] WeaponIcons = { "sword", "shield", "staff", "grimoire", "holybook", "rosary" };
    private const string Glyphs = "おまかせ装備味方敵優勢互角劣勢戦力合計VS初期追加武器なし入れ替える定員学ぶ技完了開始訓練予約復活待ち他校選択済み▲加閉じ付け替え装備中遠征中おすすめほかの兵士が外す全⇄＋▼›→±メンバー習得スキル0123456789/";

    [MenuItem("WarSim/Country/Set Up Formation")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before updating the formation prefabs.");
        var view = BuildView();
        using (var scope = new PrefabUtility.EditPrefabContentsScope(Folder + "CountryExpedition.prefab"))
            ApplyExpedition(scope.prefabContentsRoot, view);
        Apply("CountryDefense", "Window/Shell/Formation/Main", typeof(CountryDefensePanel), view, 50);
        Apply("CountryTraining", "Selection", typeof(CountryTrainingView), view);
        Apply("CountryPersonnel", "Window/Shell/Main", typeof(CountryPersonnelPanel), view, 50);
        AddGlyphs();
        Debug.Log("Formation view connected. The open scene was not saved or reloaded.");
    }

    private static CountryFormationView BuildView()
    {
        var root = new GameObject("CountryFormationView", typeof(RectTransform));
        try
        {
            root.layer = 5;
            var view = root.AddComponent<CountryFormationView>();
            Set(view, ("_data", AssetDatabase.LoadAssetAtPath<CountryRosterData>("Assets/Data/Country/CountryRosterExample.asset")),
                ("_font", AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Noto_Sans_JP/static/NotoSansJP-Regular SDF.asset")),
                ("_rounded", AssetDatabase.LoadAssetAtPath<Sprite>(Folder + "Shapes/RoundedPanel.png")));
            SetArray(view, "_weaponIcons", WeaponIcons.Select(name => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Images/Icons/{name}.png")).ToArray());
            return PrefabUtility.SaveAsPrefabAsset(root, ViewPath).GetComponent<CountryFormationView>();
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static CountryFormationView Place(Transform area, CountryFormationView prefab, float bottom = 0)
    {
        for (int i = area.childCount - 1; i >= 0; i--) Object.DestroyImmediate(area.GetChild(i).gameObject);
        var view = (CountryFormationView)PrefabUtility.InstantiatePrefab(prefab, area);
        Stretch((RectTransform)view.transform);
        ((RectTransform)view.transform).offsetMin = new Vector2(0, bottom);
        return view;
    }

    private static void ApplyExpedition(GameObject root, CountryFormationView prefab)
    {
        var area = root.transform.Find("Window/Shell/Main/Formation");
        Set(root.GetComponent<CountryExpeditionPanel>(), ("_formation", Place(area, prefab)));
    }

    private static void Apply(string prefab, string area, Type owner, CountryFormationView view, float bottom = 0)
    {
        using var scope = new PrefabUtility.EditPrefabContentsScope(Folder + prefab + ".prefab");
        var root = scope.prefabContentsRoot;
        Set(root.GetComponent(owner), ("_view", Place(root.transform.Find(area), view, bottom)));
    }

    internal static void SetPageInsets(RectTransform page)
    {
        page.offsetMin = new Vector2(40, 24);
        page.offsetMax = new Vector2(-40, 0);
    }

    private static void AddGlyphs()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Noto_Sans_JP/static/NotoSansJP-Regular SDF.asset");
        if (font.HasCharacters(Glyphs)) return;
        if (!font.TryAddCharacters(Glyphs, out string missing)) Debug.LogWarning("Formation glyphs missing from the font: " + missing);
        EditorUtility.SetDirty(font); AssetDatabase.SaveAssetIfDirty(font);
    }
}
