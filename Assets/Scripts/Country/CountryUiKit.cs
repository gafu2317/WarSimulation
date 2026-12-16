using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CountryUiKit
{
    public static readonly Color Ally = new Color32(143, 208, 255, 255);
    public static readonly Color Enemy = new Color32(255, 143, 134, 255);
    public static readonly Color Gain = new Color32(150, 224, 166, 255);
    public static readonly Color Loss = new Color32(255, 160, 140, 255);
    public static readonly Color Faint = new Color32(224, 231, 238, 150);
    public static readonly Color Unused = new Color32(224, 231, 238, 86);
    public static readonly Color Track = new Color32(255, 255, 255, 26);
    public static readonly Color Veil = new Color(0, 0, 0, .7f);

    private readonly TMP_FontAsset _font;
    private readonly Sprite _rounded;

    public CountryUiKit(TMP_FontAsset font, Sprite rounded) { _font = font; _rounded = rounded; }

    public static RectTransform Node(string name, Transform parent)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    public static RectTransform Fill(RectTransform rect, float left = 0, float bottom = 0, float right = 0, float top = 0)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, .5f);
        rect.offsetMin = new Vector2(left, bottom); rect.offsetMax = new Vector2(-right, -top);
        return rect;
    }

    public static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position; rect.sizeDelta = size;
        return rect;
    }

    public Image Box(Transform parent, string name, Color color, float radius = 16)
    {
        var image = Node(name, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        if (radius <= 0) return image;
        image.sprite = _rounded; image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 20f / radius;
        return image;
    }

    public static CountrySlantGraphic Slant(Transform parent, string name, Color color, float slant, float fade = 1)
    {
        var graphic = Node(name, parent).gameObject.AddComponent<CountrySlantGraphic>();
        graphic.color = color; graphic.raycastTarget = false;
        graphic.Configure(slant, fade);
        return graphic;
    }

    public TextMeshProUGUI Label(Transform parent, string name, float size, Color color,
        TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, bool bold = false)
    {
        var label = Node(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = _font;
        label.fontSize = size; label.color = color; label.alignment = alignment;
        label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        label.textWrappingMode = TextWrappingModes.NoWrap; label.overflowMode = TextOverflowModes.Overflow;
        label.raycastTarget = false;
        return label;
    }

    public Button Button(Transform parent, string name, Color face, float radius = 14)
    {
        bool transparent = face.a <= 0.01f;
        var box = Box(parent, name, face, radius);
        box.raycastTarget = true;
        var button = box.gameObject.AddComponent<Button>();
        button.targetGraphic = box;
        var colors = button.colors;
        colors.highlightedColor = transparent ? Color.white : new Color(1.06f, 1.06f, 1.06f);
        colors.selectedColor = Color.white;
        colors.pressedColor = transparent ? Color.white : new Color(.84f, .84f, .84f);
        colors.disabledColor = transparent ? Color.clear : CountryGovernmentTheme.DisabledFace;
        colors.fadeDuration = .08f;
        button.colors = colors;
        var motion = box.gameObject.AddComponent<UiButtonMotion>();
        motion.Configure(transparent, CountryGovernmentTheme.DisabledText);
        return button;
    }

    public TextMeshProUGUI Caption(Button button, string text, float size, Color color, bool bold = true)
    {
        var label = Label(button.transform, "Label", size, color, TextAlignmentOptions.Center, bold);
        Fill(label.rectTransform, 8, 0, 8, 0);
        label.text = text;
        return label;
    }

    public Image Portrait(Transform parent, string name, float diameter, out CountryCircleGraphic ring)
    {
        var root = Node(name, parent);
        root.sizeDelta = new Vector2(diameter, diameter);
        ring = root.gameObject.AddComponent<CountryCircleGraphic>();
        ring.color = CountryGovernmentTheme.Border; ring.raycastTarget = false;
        var clip = Fill(Node("Clip", root), 4, 4, 4, 4);
        var mask = clip.gameObject.AddComponent<CountryCircleGraphic>();
        mask.raycastTarget = false;
        clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var back = Fill(Node("Back", clip)).gameObject.AddComponent<Image>();
        back.color = CountryGovernmentTheme.Recess; back.raycastTarget = false;
        var icon = Fill(Node("Icon", clip)).gameObject.AddComponent<Image>();
        icon.preserveAspect = true; icon.raycastTarget = false;
        return icon;
    }

    public static Image WeaponBadge(Transform portrait)
    {
        var badge = Place(Node("Weapon", portrait), Vector2.zero, new Vector2(-8, -8), new Vector2(48, 48)).gameObject.AddComponent<Image>();
        badge.preserveAspect = true; badge.raycastTarget = false;
        return badge;
    }

    public Image Bar(Transform parent, string name, out Image fill, float height = 12)
    {
        var track = Box(parent, name, Track, height / 2);
        fill = Box(track.transform, "Fill", CountryGovernmentTheme.Face, height / 2);
        var rect = fill.rectTransform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, .5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return track;
    }

    public static void SetBar(Image fill, float ratio)
    {
        var rect = fill.rectTransform;
        rect.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1);
        rect.offsetMax = Vector2.zero;
        fill.enabled = ratio > 0;
    }

    public ScrollRect Scroll(Transform parent, string name, out RectTransform content, float spacing = 0)
    {
        var root = Node(name, parent);
        var scroll = root.gameObject.AddComponent<ScrollRect>();
        var viewport = Fill(Node("Viewport", root));
        viewport.gameObject.AddComponent<RectMask2D>();
        var hit = viewport.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        content = Node("Content", viewport);
        content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.pivot = new Vector2(.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = spacing; layout.childControlWidth = true; layout.childControlHeight = false;
        layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport; scroll.content = content;
        scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = UiScroll.Sensitivity;

        var bar = Node("Scrollbar", root);
        bar.anchorMin = new Vector2(1, 0); bar.anchorMax = Vector2.one; bar.pivot = new Vector2(1, .5f);
        bar.sizeDelta = new Vector2(16, 0);
        var track = Fill(Node("Track", bar)).gameObject.AddComponent<Image>();
        track.color = Track;
        var area = Fill(Node("Area", bar));
        var handle = Box(area, "Handle", CountryGovernmentTheme.Face, 8);
        handle.raycastTarget = true;
        handle.rectTransform.sizeDelta = Vector2.zero;
        var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = handle.rectTransform; scrollbar.targetGraphic = handle;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
        scroll.verticalScrollbarSpacing = 16;
        UiScrollEdgeFade.Attach(scroll, CountryGovernmentTheme.Background);
        return scroll;
    }

    public static string Signed(int value) => value > 0 ? $"+{value:N0}" : value == 0 ? "±0" : $"−{Mathf.Abs(value):N0}";
}
