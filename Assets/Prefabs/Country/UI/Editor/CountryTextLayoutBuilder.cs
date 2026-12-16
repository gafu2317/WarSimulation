using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using static CountryGovernmentBuilder;
using Object = UnityEngine.Object;

public static class CountryTextLayoutBuilder
{
    [MenuItem("WarSim/Country/Set Up Text Layout")]
    public static void Build()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode before changing text layout.");
        foreach(string name in new[] { "CountryTraining","CountryGovernment","CountryExpeditionRow","CountryTopBar","CountryMinimap","CountryFacilityBanner","CountryBudgetCommand","CountryTrainingCommand","CountryConstructionCommand","CountryDefense" })
            SavePrefab(name,root=>Apply(name,root));
    }

    internal static void Apply(string name,GameObject root)
    {
        switch(name)
        {
            case "CountryTraining":
                foreach(Transform school in root.transform.Find("Schools"))
                    if(school.GetComponent<UnityEngine.UI.Button>()!=null)Group(school,"Label",16,16);
                break;
            case "CountryExpeditionRow":
                var title=(RectTransform)root.transform.Find("Name");title.anchoredPosition=new Vector2(title.anchoredPosition.x,-20);title.sizeDelta=new Vector2(title.sizeDelta.x,54);Record(title);
                break;
            case "CountryFacilityBanner": Banner(root);break;
            case "CountryTopBar": TopBar(root.transform);break;
            case "CountryMinimap": Minimap(root.transform);break;
            case "CountryGovernment":
                foreach(Transform tab in root.transform.Find("Window/Shell/Header/Navigation"))Group(tab,"TabLabel",24,24);
                break;
            case "CountryBudgetCommand": Group(root.transform,"Label",32,68);break;
            case "CountryTrainingCommand": Group(root.transform,"Label",32,48);break;
            case "CountryConstructionCommand": Group(root.transform,"Label",64,64);break;
            case "CountryDefense":
                var notice=(RectTransform)root.transform.Find("Window/Shell/Alert/Card/Info/Text");
                notice.offsetMax=new Vector2(-24,notice.offsetMax.y);Record(notice);break;
        }
    }

    private static void Group(Transform button,string label,float left,float right)
    {
        var component=Add<CountryButtonContent>(button.gameObject);
        Set(component,("_icon",button.Find("Icon") as RectTransform),("_label",button.Find(label).GetComponent<TextMeshProUGUI>()));
        var data=new SerializedObject(component);data.FindProperty("_sidePadding").vector2Value=new Vector2(left,right);data.ApplyModifiedPropertiesWithoutUndo();Record(component);
    }

    internal static void Banner(GameObject root)
    {
        var label=root.transform.Find("Face/Label").GetComponent<TextMeshProUGUI>();
        label.rectTransform.offsetMin=new Vector2(88,0);label.rectTransform.offsetMax=new Vector2(-24,0);Record(label.rectTransform);
    }

    private static void TopBar(Transform root)
    {
        var content = root.Find("Content");
        var layout = content.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        if (layout != null) { layout.padding.right = 0; Record(layout); }
        var controls = content.Find("DateControls");
        CountryTimeBuilder.ConfigureLayout(controls);
        var kingdom = content.Find("KingdomName");
        var kingdomLayout = kingdom.GetComponent<UnityEngine.UI.LayoutElement>();
        kingdomLayout.minWidth = kingdomLayout.preferredWidth = 284;
        Record(kingdomLayout);

        var kingdomGap = Child(content, "KingdomSpacing");
        var kingdomSpace = Add<UnityEngine.UI.LayoutElement>(kingdomGap.gameObject);
        kingdomSpace.minWidth = kingdomSpace.preferredWidth = 0;
        kingdomSpace.flexibleWidth = 1;
        Record(kingdomSpace);
        kingdomGap.SetSiblingIndex(kingdom.GetSiblingIndex() + 1);
        Record(kingdomGap);

        foreach (string name in new[] { "Population", "TaxIncome", "Wood", "Ore" })
        {
            var item = content.Find(name);
            var width = item.GetComponent<UnityEngine.UI.LayoutElement>();
            width.minWidth = width.preferredWidth = 236;
            width.flexibleWidth = 0;
            Record(width);
            var icon = item.Find("Icon").GetComponent<UnityEngine.UI.LayoutElement>();
            icon.minWidth = icon.preferredWidth = 56;
            Record(icon);
            var existingGap = content.Find(name + "Spacing");
            if (existingGap != null) Object.DestroyImmediate(existingGap.gameObject);
        }
    }

    internal static void Minimap(Transform root)
    {
        var map=root.Find("MapFrame/MapArea/Map");var north=(RectTransform)map.Find("North");
        north.anchoredPosition=new Vector2(-8,-8);north.sizeDelta=new Vector2(32,40);Record(north);
        var arrow=(RectTransform)map.Find("NorthArrow");arrow.anchoredPosition=new Vector2(-24,-54);Record(arrow);
    }

    private static void Inset(Transform transform,float left,float top,float right,float bottom)
    {
        var rect=(RectTransform)transform;rect.offsetMin=new Vector2(left,bottom);rect.offsetMax=new Vector2(-right,-top);Record(rect);
    }
    private static void Record(Object target)
    {
        EditorUtility.SetDirty(target);
        if(PrefabUtility.IsPartOfPrefabInstance(target))PrefabUtility.RecordPrefabInstancePropertyModifications(target);
    }
}
