using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static CountryGovernmentBuilder;
using Object = UnityEngine.Object;
using Theme = CountryGovernmentTheme;

public static class CountryTimeBuilder
{
    private const string Folder = "Assets/Prefabs/Country/UI/";
    private const float ButtonWidth = 112, Gap = 8, Padding = 12;
    private static readonly (string Name, string Label)[] Modes =
        { ("Stop", "停止"), ("Normal", "1倍速"), ("DoubleSpeed", "2倍速") };

    [MenuItem("WarSim/Country/Set Up Time Controls")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before updating time controls.");
        using (var scope = new PrefabUtility.EditPrefabContentsScope(Folder + "CountryTopBar.prefab"))
            BuildTopBar(scope.prefabContentsRoot);
        using (var scope = new PrefabUtility.EditPrefabContentsScope(Folder + "CountryHud.prefab"))
        {
            var root = scope.prefabContentsRoot;
            var controls = root.GetComponent<CountryTimeControls>();
            var date = root.transform.Find("TopBar/Content/DateControls");
            var buttons = new Button[Modes.Length];
            var frames = new GameObject[Modes.Length];
            for (int i = 0; i < Modes.Length; i++)
            {
                var mode = date.Find(Modes[i].Name);
                buttons[i] = mode.GetComponent<Button>();
                frames[i] = mode.Find("ActiveFrame").gameObject;
            }
            Set(controls, ("_dateText", date.Find("CurrentDate").GetComponent<TextMeshProUGUI>()));
            SetArray(controls, "_modeButtons", buttons);
            SetArray(controls, "_selectionFrames", frames);
        }
        Debug.Log("Three-mode time control updated. The open scene was not saved or reloaded.");
    }

    private static void BuildTopBar(GameObject root)
    {
        var date = (RectTransform)root.transform.Find("Content/DateControls");
        foreach (string name in new[] { "TimeToggle", "MonthEndButton", "Border", "Background", "Separator", "Tray" })
            if (date.Find(name) is Transform old) Object.DestroyImmediate(old.gameObject);
        if (date.TryGetComponent<HorizontalLayoutGroup>(out var group)) Object.DestroyImmediate(group);
        ConfigureLayout(date);
        date.SetAsLastSibling();
        var rounded = AssetDatabase.LoadAssetAtPath<Sprite>(Folder + "Shapes/RoundedPanel.png");
        var pauseSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Images/Icons/Country/Controls/pause-v1.png");
        var playSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Images/Icons/Country/Controls/play-v1.png");

        var border = Picture(Fill(date, "Border"), rounded);
        border.color = Theme.Border;
        border.raycastTarget = false;
        border.transform.SetAsFirstSibling();

        var background = Picture(Fill(date, "Background", Vector2.one * 2.5f, Vector2.one * -2.5f), rounded);
        background.color = Theme.Background;
        background.raycastTarget = false;
        background.transform.SetSiblingIndex(1);

        var separator = Image(TopFill(date, "Separator", 41, 1.5f, 12, 12), Theme.Line);
        separator.raycastTarget = false;
        separator.transform.SetSiblingIndex(2);

        var tray = Picture(TopFill(date, "Tray", 46, 52, 8, 8), rounded);
        tray.color = Theme.Recess;
        tray.raycastTarget = false;
        tray.transform.SetSiblingIndex(3);

        var label = Label(TopFill(date, "CurrentDate", 5, 34, 10, 10), CountryTimeControls.FormatDate(1, 1), 26, Theme.Text);
        label.alignment = TextAlignmentOptions.Center;

        const float btnW = 68f, btnH = 46f, btnGap = 4f, btnStartX = 12f, btnTop = 49f;
        for (int i = 0; i < Modes.Length; i++)
        {
            var rect = Top(date, Modes[i].Name, btnStartX + i * (btnW + btnGap), btnTop, btnW, btnH);
            var button = PageButton(rect, Modes[i].Label);
            button.onClick = new Button.ButtonClickedEvent();
            if (rect.Find("Frame") is RectTransform frameRect)
            {
                frameRect.offsetMin = Vector2.zero;
                frameRect.offsetMax = Vector2.zero;
            }
            if (rect.Find("Focus") is RectTransform focusRect)
            {
                focusRect.offsetMin = Vector2.zero;
                focusRect.offsetMax = Vector2.zero;
            }
            if (rect.Find("Surface") is RectTransform surfaceRect)
            {
                surfaceRect.offsetMin = Vector2.one * 2.5f;
                surfaceRect.offsetMax = Vector2.one * -2.5f;
            }
            if (rect.Find("Label") is Transform labelTransform)
                labelTransform.gameObject.SetActive(false);
            foreach (string iconName in new[] { "Icon", "IconLeft", "IconRight" })
                if (rect.Find(iconName) is Transform oldIcon) Object.DestroyImmediate(oldIcon.gameObject);
            if (i == 0)
                AddModeIcon(rect, "Icon", pauseSprite, Vector2.zero, 26f);
            else if (i == 1)
                AddModeIcon(rect, "Icon", playSprite, Vector2.zero, 26f);
            else
            {
                AddModeIcon(rect, "IconLeft", playSprite, new Vector2(-9f, 0f), 22f);
                AddModeIcon(rect, "IconRight", playSprite, new Vector2(9f, 0f), 22f);
            }
            if (rect.Find("ActiveFrame") is Transform oldActive) Object.DestroyImmediate(oldActive.gameObject);
            var selected = Picture(Fill(rect, "ActiveFrame"), rounded);
            selected.color = Theme.Accent;
            selected.raycastTarget = false;
            selected.transform.SetSiblingIndex(1);
            selected.gameObject.SetActive(i == 0);
            Theme.Colors(button, i == 0 ? Theme.Paper : Theme.Face);
        }
    }

    private static void AddModeIcon(RectTransform parent, string name, Sprite sprite, Vector2 position, float size)
    {
        var iconRect = Child(parent, name);
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = Vector2.one * 0.5f;
        iconRect.anchoredPosition = position;
        iconRect.sizeDelta = new Vector2(size, size);
        var image = Add<Image>(iconRect.gameObject);
        image.sprite = sprite;
        image.color = Theme.Ink;
        image.preserveAspect = true;
        image.raycastTarget = false;
        iconRect.SetAsLastSibling();
    }

    internal static void ConfigureLayout(Transform date)
    {
        var rect = (RectTransform)date;
        Add<LayoutElement>(date.gameObject).ignoreLayout = true;
        rect.anchorMin = rect.anchorMax = Vector2.right;
        rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(0, -6);
        rect.sizeDelta = new Vector2(236, 106);
    }
}
