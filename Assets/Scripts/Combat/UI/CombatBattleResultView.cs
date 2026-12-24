using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class CombatBattleResultView : MonoBehaviour
{
    private const float BannerY = 412f, ButtonY = -474f;
    private static readonly Vector2 CountryResultSize = new(1920f, 1080f);
    private static readonly Vector2 TitlePosition = new(0f, 312f), TitleSize = new(1760f, 64f);
    private static readonly Color Gold = new(1f, .84f, .42f), GoldDeep = new(.86f, .55f, .14f);
    private static readonly Color Crimson = new(.96f, .55f, .5f);

    private RectTransform _safeViewport, _scaledContent, _titleRect;
    private TMP_FontAsset _font;
    private Material _fontMaterial;
    private CombatCountryResultPanel _country;
    private RectTransform _banner, _bandRoot, _rays, _button;
    private RectTransform[] _sparks;
    private readonly List<Graphic> _bands = new(), _flashes = new(), _lines = new();
    private TextMeshProUGUI _outcome;
    private TMP_Text _title;
    private CanvasGroup _buttonGroup;
    private Image _shade;
    private float _titleSize, _shownAt = -1f;
    private bool _victory;
    private bool _built;

    public void EnsureBuilt()
    {
        if (_built) return;

        TMP_Text sourceText = GetComponentInChildren<TMP_Text>(includeInactive: true);
        if (sourceText == null)
        {
            Debug.LogWarning($"[{nameof(CombatBattleResultView)}] A TextMeshPro source is required.", this);
            return;
        }

        _font = sourceText.font;
        _fontMaterial = sourceText.fontSharedMaterial;
        _titleRect = transform.Find("ResultTitle") as RectTransform;
        _title = _titleRect != null ? _titleRect.GetComponent<TMP_Text>() : null;
        if (_title != null) _titleSize = _title.fontSize;

        _shade = Stretch(new GameObject("ResultShade", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(), transform)
            .GetComponent<Image>();
        _shade.transform.SetAsFirstSibling();
        _shade.color = Color.clear;
        _shade.raycastTarget = false;

        _safeViewport = new GameObject("Safe Content", typeof(RectTransform)).GetComponent<RectTransform>();
        _safeViewport.SetParent(transform, false);
        _safeViewport.anchorMin = Vector2.zero;
        _safeViewport.anchorMax = Vector2.one;
        _safeViewport.offsetMin = _safeViewport.offsetMax = Vector2.zero;
        CountrySafeArea.Track(_safeViewport);

        _scaledContent = new GameObject("Result Content", typeof(RectTransform)).GetComponent<RectTransform>();
        _scaledContent.SetParent(_safeViewport, false);
        _scaledContent.sizeDelta = CountryResultSize;

        BuildBanner();
        _country = new CombatCountryResultPanel(_scaledContent, _font, _fontMaterial);

        if (_titleRect != null)
        {
            _titleRect.SetParent(_scaledContent, false);
            _titleRect.anchoredPosition = TitlePosition;
        }

        _button = transform.Find("BackToSelectionButton") as RectTransform;
        if (_button != null)
        {
            _button.SetParent(_scaledContent, false);
            _button.anchoredPosition = new Vector2(0f, ButtonY);
            StyleButton();
        }

        _banner.gameObject.SetActive(false);
        _built = true;
    }

    public void RespectCountryBattleSafeArea()
    {
        EnsureBuilt();
    }

    internal void SetCountryTitleLayout(bool forMessage)
    {
        if (_titleRect == null) return;
        _titleRect.anchoredPosition = forMessage ? Vector2.zero : TitlePosition;
        _titleRect.sizeDelta = forMessage ? new Vector2(1440f, 220f) : TitleSize;
        if (forMessage) RestoreTitle();
    }

    private void LateUpdate()
    {
        ApplySafeScale();

        if (_shownAt >= 0f)
        {
            float elapsed = Time.unscaledTime - _shownAt;
            if (elapsed > 0.15f && elapsed < 1.35f && Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
            {
                _shownAt = Time.unscaledTime - 2.0f;
                elapsed = 2.0f;
            }
            Animate(elapsed);
        }
    }

    private void ApplySafeScale()
    {
        if (_safeViewport == null || _scaledContent == null) return;

        Vector2 size = _safeViewport.rect.size;
        float scale = Mathf.Min(1f, size.x / CountryResultSize.x, size.y / CountryResultSize.y);
        if (scale > 0f) _scaledContent.localScale = Vector3.one * scale;
    }

    public void Show(
        CombatBattleResult result,
        bool victory,
        CountryBattle battle = null,
        Func<WeaponKind, Sprite> resolveWeaponSprite = null)
    {
        EnsureBuilt();
        if (_country == null) return;

        _victory = victory;
        StyleOutcome();
        _banner.gameObject.SetActive(true);
        _country.Show(result, battle, victory, resolveWeaponSprite);
        if (_title != null)
        {
            _title.fontSize = 40f;
            _titleRect.sizeDelta = TitleSize;
        }

        if (_buttonGroup != null)
        {
            _buttonGroup.alpha = 0f;
            _buttonGroup.interactable = _buttonGroup.blocksRaycasts = false;
        }
        ApplySafeScale();
        _shownAt = Time.unscaledTime;
        Animate(0f);
    }

    public void Clear()
    {
        if (!_built) return;
        _banner.gameObject.SetActive(false);
        _country?.Hide();
        _shade.color = Color.clear;
        _shownAt = -1f;
        RestoreTitle();
        if (_button != null)
        {
            _button.localScale = Vector3.one;
            if (_buttonGroup != null)
            {
                _buttonGroup.alpha = 1f;
                _buttonGroup.interactable = _buttonGroup.blocksRaycasts = true;
            }
        }
    }

    private void RestoreTitle()
    {
        if (_title == null) return;
        _title.fontSize = _titleSize;
        _title.alpha = 1f;
    }

    public static int MvpIndex(IReadOnlyList<CombatBattleCharacterResult> characters)
    {
        int best = -1, bestScore = 0;
        for (int i = 0; i < characters.Count; i++)
        {
            var character = characters[i];
            int score = character.DamageDealt
                + character.MagicStoneDamage
                + character.HealingDone
                + character.DamagePrevented
                + (character.SupportSummary.BuffActivationCount + character.SupportSummary.DebuffActivationCount) * 25;
            if (score > bestScore)
            {
                best = i;
                bestScore = score;
            }
        }

        return best;
    }

    private void Animate(float time)
    {
        _shade.color = _victory
            ? new Color(0f, 0f, 0f, .52f * Out((time - .08f) / .40f))
            : new Color(.08f, .02f, .03f, .62f * Out((time - .08f) / .45f));
        _bandRoot.localScale = new Vector3(1f, Out((time - .22f) / .22f), 1f);
        float flash = time < .32f ? 0f : Mathf.Clamp01(1f - (time - .32f) / .42f);
        foreach (var graphic in _flashes) graphic.color = new Color(1f, 1f, 1f, .8f * flash);
        float pop = Mathf.Clamp01((time - .28f) / .40f);
        if (_victory)
        {
            _outcome.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(2f, 1f, Back(pop));
            _outcome.rectTransform.anchoredPosition = Vector2.zero;
            var rays = _rays.GetComponent<Graphic>();
            rays.color = new Color(Gold.r, Gold.g, Gold.b, .2f * Mathf.Clamp01((time - .35f) / .6f));
            _rays.localEulerAngles = new Vector3(0f, 0f, -time * 6f);
            for (int i = 0; i < _sparks.Length; i++)
            {
                float phase = Mathf.Repeat(time * .32f + i * .171f, 1f);
                var spark = _sparks[i];
                spark.anchoredPosition = new Vector2(spark.anchoredPosition.x, -40f + phase * 150f);
                spark.GetComponent<Graphic>().color = new Color(Gold.r, Gold.g, Gold.b, Mathf.Sin(phase * Mathf.PI) * Mathf.Clamp01((time - .45f) / .4f));
            }
        }
        else
        {
            float settled = Out(pop);
            _outcome.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.16f, 1f, settled);
            _outcome.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(22f, 0f, settled));
        }

        _outcome.alpha = Mathf.Clamp01(pop * 3f);
        if (_title != null) _title.alpha = Mathf.Clamp01((time - .45f) / .30f);
        _country?.Animate(time);
        if (_button == null) return;
        float press = Mathf.Clamp01((time - 1.05f) / .30f);
        _button.localScale = Vector3.one * Mathf.LerpUnclamped(.75f, 1f, Back(press));
        if (_buttonGroup != null)
        {
            _buttonGroup.alpha = press;
            bool ready = time >= 1.05f;
            _buttonGroup.interactable = ready;
            _buttonGroup.blocksRaycasts = ready;
        }
    }

    private static float Out(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t) * (1f - t);
    }

    private static float Back(float t)
    {
        t = Mathf.Clamp01(t) - 1f;
        return t * t * (2.7f * t + 1.7f) + 1f;
    }

    private void BuildBanner()
    {
        _banner = Node("OutcomeBanner", _scaledContent);
        _banner.anchoredPosition = new Vector2(0f, BannerY);
        _banner.sizeDelta = new Vector2(1920f, 180f);
        _rays = Node("Rays", _banner);
        _rays.sizeDelta = new Vector2(1500f, 1500f);
        _rays.gameObject.AddComponent<CountryRaysGraphic>().raycastTarget = false;
        _bandRoot = Node("Band", _banner);
        _bandRoot.sizeDelta = new Vector2(1920f, 132f);
        foreach (float side in new[] { -1f, 1f })
        {
            _bands.Add(Half(_bandRoot, "Face", side, 0f, 960f, 132f, 0f));
            _lines.Add(Half(_bandRoot, "TopLine", side, 66f, 900f, 4f, 0f));
            _lines.Add(Half(_bandRoot, "BottomLine", side, -66f, 900f, 4f, 0f));
            _flashes.Add(Half(_bandRoot, "Flash", side, 0f, 760f, 132f, 0f));
            _lines.Add(Half(_banner, "Rule", side, 0f, 300f, 3f, 230f));
            var gem = Node("Gem", _banner).gameObject.AddComponent<UiOrnamentGraphic>();
            gem.rectTransform.anchoredPosition = new Vector2(212f * side, 0f);
            gem.rectTransform.sizeDelta = new Vector2(22f, 22f);
            gem.Configure(UiOrnamentGraphic.OrnamentShape.FacetedDiamond);
            gem.raycastTarget = false;
            _lines.Add(gem);
        }

        _sparks = new RectTransform[14];
        for (int i = 0; i < _sparks.Length; i++)
        {
            var spark = Node("Spark", _banner).gameObject.AddComponent<UiOrnamentGraphic>();
            spark.Configure(UiOrnamentGraphic.OrnamentShape.FourPointStar);
            spark.raycastTarget = false;
            float size = 10f + (i * 7 % 5) * 3.5f;
            spark.rectTransform.sizeDelta = new Vector2(size, size);
            spark.rectTransform.anchoredPosition = new Vector2(-660f + 1320f * ((i * 0.618f) % 1f), 0f);
            _sparks[i] = spark.rectTransform;
        }

        _outcome = Node("Outcome", _banner).gameObject.AddComponent<TextMeshProUGUI>();
        _outcome.font = _font;
        _outcome.fontSharedMaterial = _fontMaterial;
        _outcome.rectTransform.sizeDelta = new Vector2(400f, 170f);
        _outcome.fontSize = 112f;
        _outcome.fontStyle = FontStyles.Bold;
        _outcome.characterSpacing = 24f;
        _outcome.alignment = TextAlignmentOptions.Center;
        _outcome.textWrappingMode = TextWrappingModes.NoWrap;
        _outcome.overflowMode = TextOverflowModes.Overflow;
        _outcome.enableVertexGradient = true;
        _outcome.raycastTarget = false;
    }

    private static Graphic Half(Transform parent, string name, float side, float y, float width, float height, float start)
    {
        var half = Node(name, parent);
        half.pivot = new Vector2(0f, .5f);
        half.anchoredPosition = new Vector2(start * side, y);
        half.sizeDelta = new Vector2(width, height);
        half.localScale = new Vector3(side, 1f, 1f);
        var graphic = half.gameObject.AddComponent<CountrySlantGraphic>();
        graphic.raycastTarget = false;
        graphic.Configure(0f, 0f);
        return graphic;
    }

    private void StyleOutcome()
    {
        _outcome.text = _victory ? "勝利" : "敗北";
        var light = _victory ? new Color(1f, .97f, .82f) : new Color(1f, .86f, .84f);
        var deep = _victory ? GoldDeep : Crimson;
        _outcome.colorGradient = new VertexGradient(light, light, deep, deep);
        var face = _victory ? new Color(.3f, .19f, .04f, .94f) : new Color(.24f, .05f, .07f, .94f);
        foreach (var band in _bands) band.color = face;
        foreach (var line in _lines) line.color = _victory ? Gold : Crimson;
        _rays.gameObject.SetActive(_victory);
        foreach (var spark in _sparks) spark.gameObject.SetActive(_victory);
    }

    private void StyleButton()
    {
        _button.sizeDelta = new Vector2(460f, 92f);
        _buttonGroup = _button.gameObject.GetComponent<CanvasGroup>() ?? _button.gameObject.AddComponent<CanvasGroup>();
        var button = _button.GetComponent<Button>();
        if (button != null)
        {
            CombatHudTheme.StyleButton(button, active: true);
            var colors = button.colors;
            colors.normalColor = new Color(.94f, .74f, .28f);
            colors.highlightedColor = new Color(1f, .84f, .42f);
            colors.pressedColor = new Color(.78f, .58f, .18f);
            colors.selectedColor = new Color(.98f, .80f, .36f);
            colors.disabledColor = new Color(.45f, .40f, .30f, .8f);
            button.colors = colors;
        }
        else
        {
            var face = _button.GetComponent<Image>();
            if (face != null) CombatHudTheme.ApplyRoundedFill(face, new Color(.94f, .74f, .28f));
        }

        CombatHudTheme.EnsureBorderFrame(_button, new Color(1f, .92f, .64f, .9f));
        CombatHudTheme.EnsureShadow(_button.gameObject, yOffset: -4f, alpha: 0.45f);
        var label = _button.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            label.fontSize = 36f;
            label.fontStyle = FontStyles.Bold;
            label.color = new Color(.20f, .11f, .02f);
        }

        CountryShine.Attach(_button);
    }

    private static RectTransform Node(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static RectTransform Stretch(RectTransform rect, Transform parent)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }
}
