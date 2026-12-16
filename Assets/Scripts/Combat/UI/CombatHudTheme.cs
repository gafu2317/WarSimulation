using UnityEngine;
using UnityEngine.UI;
using TMPro;

public static class CombatHudTheme
{
    // Unified matte slate palette harmonized with CountryGovernmentTheme
    public static readonly Color Surface = new Color32(58, 69, 82, 232);
    public static readonly Color SurfaceRecess = new Color32(40, 49, 60, 238);
    public static readonly Color BorderQuiet = new Color32(138, 155, 174, 155);

    public static readonly Color TextPrimary = new Color32(244, 240, 230, 255);
    public static readonly Color TextSecondary = new Color32(196, 206, 218, 255);
    public static readonly Color TextParchment = new Color32(233, 221, 194, 255);
    public static readonly Color TextInk = new Color32(37, 51, 68, 255);

    public static readonly Color ButtonFace = new Color32(76, 90, 107, 245);
    public static readonly Color ButtonActiveFace = new Color32(214, 182, 108, 255);
    public static readonly Color ButtonActiveBorder = new Color32(238, 212, 146, 230);

    // Subtle, cohesive whole-card team tints (no partial stripes)
    public static readonly Color AllySurface = new Color32(52, 66, 84, 232);
    public static readonly Color EnemySurface = new Color32(76, 58, 63, 232);
    public static readonly Color AllyBar = new Color32(106, 158, 206, 255);
    public static readonly Color EnemyBar = new Color32(196, 102, 102, 255);

    // Reserved emphasis states
    public static readonly Color FocusSurface = new Color32(84, 79, 64, 244);
    public static readonly Color FocusBorder = new Color32(226, 189, 104, 235);
    public static readonly Color DefeatedSurface = new Color32(46, 52, 60, 175);
    public static readonly Color DefeatedBorder = new Color32(102, 114, 128, 100);

    // Calm desaturated semantic HP ramp
    public static readonly Color HpHealthy = new Color32(106, 178, 128, 255);
    public static readonly Color HpCaution = new Color32(214, 174, 92, 255);
    public static readonly Color HpCritical = new Color32(198, 96, 92, 255);

    private static Sprite _roundedFill;
    private static Sprite _roundedFrame;
    private static Sprite _pillFill;

    public static Sprite RoundedFillSprite => _roundedFill != null
        ? _roundedFill
        : (_roundedFill = CreateRoundedSprite(64, 10f, 0f));

    public static Sprite RoundedFrameSprite => _roundedFrame != null
        ? _roundedFrame
        : (_roundedFrame = CreateRoundedSprite(64, 10f, 1.5f));

    public static Sprite PillFillSprite => _pillFill != null
        ? _pillFill
        : (_pillFill = CreateRoundedSprite(32, 5f, 0f));

    public static void ApplyRoundedFill(Image image, Color color, bool pill = false)
    {
        if (image == null) return;
        image.sprite = pill ? PillFillSprite : RoundedFillSprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1f;
        image.color = color;
    }

    public static Image EnsureBorderFrame(Transform parent, Color color, string name = "Frame")
    {
        if (parent == null) return null;
        Transform existing = parent.Find(name);
        GameObject go = existing != null
            ? existing.gameObject
            : new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        RectTransform rect = go.GetComponent<RectTransform>();
        if (existing == null)
        {
            rect.SetParent(parent, false);
        }
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        LayoutElement le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
        le.ignoreLayout = true;

        Image img = go.GetComponent<Image>();
        img.sprite = RoundedFrameSprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    public static void EnsureShadow(GameObject go, float yOffset = -2f, float alpha = 0.35f)
    {
        if (go == null) return;
        Shadow shadow = go.GetComponent<Shadow>() ?? go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, alpha);
        shadow.effectDistance = new Vector2(0f, yOffset);
        shadow.useGraphicAlpha = true;
    }

    public static void StyleButton(Button button, bool active = false)
    {
        if (button == null) return;
        Color normalColor = active ? ButtonActiveFace : ButtonFace;
        Color borderColor = active ? ButtonActiveBorder : BorderQuiet;
        Color textColor = active ? TextInk : TextPrimary;

        Image img = button.GetComponent<Image>();
        if (img != null)
        {
            ApplyRoundedFill(img, Color.white);
        }

        ColorBlock cb = button.colors;
        cb.normalColor = normalColor;
        cb.highlightedColor = Color.Lerp(normalColor, Color.white, 0.10f);
        cb.pressedColor = Color.Lerp(normalColor, Color.black, 0.14f);
        cb.selectedColor = Color.Lerp(normalColor, Color.white, 0.06f);
        cb.disabledColor = new Color(normalColor.r * 0.65f, normalColor.g * 0.65f, normalColor.b * 0.65f, 0.65f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        button.transition = Selectable.Transition.ColorTint;
        button.colors = cb;

        EnsureBorderFrame(button.transform, borderColor);

        TMP_Text label = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
        if (label != null)
        {
            label.color = textColor;
            label.fontStyle = FontStyles.Bold;
        }

        UiButtonMotion motion = button.GetComponent<UiButtonMotion>() ?? button.gameObject.AddComponent<UiButtonMotion>();
        motion.Configure(transparentTarget: false, disabledTextColor: TextSecondary);
    }

    public static Color HpColor(float ratio)
    {
        if (ratio <= 0.25f) return HpCritical;
        if (ratio <= 0.5f) return HpCaution;
        return HpHealthy;
    }

    private static Sprite CreateRoundedSprite(int size, float radius, float borderThickness)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = borderThickness > 0f ? "CombatHudRoundedFrame" : "CombatHudRoundedFill",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave,
        };

        float half = size * 0.5f;
        float innerHalf = half - radius;
        Color32[] pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            float py = y + 0.5f - half;
            float dy = Mathf.Max(Mathf.Abs(py) - innerHalf, 0f);
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f - half;
                float dx = Mathf.Max(Mathf.Abs(px) - innerHalf, 0f);
                float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;

                float alpha;
                if (borderThickness <= 0f)
                {
                    alpha = Mathf.Clamp01(0.5f - dist);
                }
                else
                {
                    float outer = Mathf.Clamp01(0.5f - dist);
                    float inner = Mathf.Clamp01(0.5f - (dist + borderThickness));
                    alpha = Mathf.Clamp01(outer - inner);
                }

                byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        float border = Mathf.Ceil(radius + 2f);
        Sprite sprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(border, border, border, border));
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
