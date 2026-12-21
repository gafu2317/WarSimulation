using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent, RequireComponent(typeof(Button))]
public sealed class UiButtonMotion : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
{
    private Button _button;
    private Image _overlay;
    private bool _transparentTarget;
    private float _pressedScale = 0.968f;
    private float _hoverScale = 1.015f;
    private UiSoundKind _soundKind = UiSoundKind.Click;
    private bool _hasSoundOverride;
    private bool _soundEnabled = true;
    private Color _overlayTint = Color.white;
    private Color _disabledTextColor = CountryGovernmentTheme.DisabledText;
    private readonly List<(TMP_Text Text, Color EnabledColor)> _trackedTexts = new();
    private bool _pressed;
    private bool _hovered;
    private bool _isDimmed;
    private bool _lastInteractable = true;
    private Vector3 _baseScale = Vector3.one;
    private float _pressAmount;
    private float _hoverAmount;
    private bool _initialized;

    public void Configure(
        bool transparentTarget,
        Color? disabledTextColor = null,
        UiSoundKind? soundOverride = null,
        Color? overlayTint = null)
    {
        _transparentTarget = transparentTarget;
        if (transparentTarget)
        {
            _pressedScale = 0.988f;
            _hoverScale = 1.0f;
        }
        else
        {
            _pressedScale = 0.968f;
            _hoverScale = 1.015f;
        }

        if (disabledTextColor.HasValue) _disabledTextColor = disabledTextColor.Value;
        if (soundOverride.HasValue)
        {
            _soundKind = soundOverride.Value;
            _hasSoundOverride = true;
        }
        if (overlayTint.HasValue) _overlayTint = overlayTint.Value;

        EnsureOverlay();
        RefreshDisabledState(force: true);
    }

    public void SetSoundEnabled(bool enabled) => _soundEnabled = enabled;

    private void Awake()
    {
        _button = GetComponent<Button>();
        _baseScale = transform.localScale;
        _initialized = true;
        EnsureOverlay();
        RefreshDisabledState(force: true);
    }

    private void OnEnable()
    {
        if (_button == null) _button = GetComponent<Button>();
        if (!_initialized)
        {
            _baseScale = transform.localScale;
            _initialized = true;
        }

        _pressed = false;
        _hovered = false;
        _pressAmount = 0f;
        _hoverAmount = 0f;
        transform.localScale = _baseScale;
        UpdateOverlayColor(0f, 0f);
        RefreshDisabledState(force: true);
    }

    private void OnDisable()
    {
        _pressed = false;
        _hovered = false;
        if (_initialized) transform.localScale = _baseScale;
        UpdateOverlayColor(0f, 0f);
        if (_isDimmed)
        {
            RestoreEnabledColors();
            _isDimmed = false;
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (_button == null || !_button.IsInteractable() || !isActiveAndEnabled) return;

        _pressed = true;
        if (_soundEnabled)
        {
            UiSoundKind kind = _hasSoundOverride
                ? _soundKind
                : UiSoundPlayer.InferFromButton(name, GetComponentInChildren<TMP_Text>(true)?.text);
            UiSoundPlayer.Play(kind);
        }
    }

    public void OnPointerUp(PointerEventData eventData) => _pressed = false;
    public void OnPointerEnter(PointerEventData eventData) => _hovered = true;

    public void OnPointerExit(PointerEventData eventData)
    {
        _hovered = false;
        _pressed = false;
    }

    private void LateUpdate()
    {
        if (_button == null) return;

        bool interactable = _button.IsInteractable();
        if (!interactable)
        {
            _pressed = false;
            _hovered = false;
        }

        if (interactable != _lastInteractable)
        {
            RefreshDisabledState(force: true);
        }

        float dt = Time.unscaledDeltaTime;
        float targetPress = _pressed && interactable ? 1f : 0f;
        float targetHover = _hovered && interactable ? 1f : 0f;
        float nextPress = Mathf.MoveTowards(_pressAmount, targetPress, dt / (_pressed ? 0.055f : 0.12f));
        float nextHover = Mathf.MoveTowards(_hoverAmount, targetHover, dt / 0.1f);
        if (Mathf.Approximately(nextPress, _pressAmount) && Mathf.Approximately(nextHover, _hoverAmount)) return;

        _pressAmount = nextPress;
        _hoverAmount = nextHover;
        float easedPress = Mathf.SmoothStep(0f, 1f, _pressAmount);
        float easedHover = Mathf.SmoothStep(0f, 1f, _hoverAmount);
        float scale = Mathf.Lerp(Mathf.Lerp(1f, _hoverScale, easedHover), _pressedScale, easedPress);
        transform.localScale = _baseScale * scale;
        UpdateOverlayColor(easedHover, easedPress);
    }

    private void EnsureOverlay()
    {
        if (!_transparentTarget || _overlay != null) return;

        Transform existing = transform.Find("PointerOverlay");
        if (existing != null)
        {
            _overlay = existing.GetComponent<Image>();
            return;
        }

        var overlayObj = new GameObject("PointerOverlay", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var rect = overlayObj.GetComponent<RectTransform>();
        rect.SetParent(transform, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        overlayObj.GetComponent<LayoutElement>().ignoreLayout = true;

        _overlay = overlayObj.GetComponent<Image>();
        _overlay.raycastTarget = false;
        _overlay.color = Color.clear;
    }

    private void UpdateOverlayColor(float hover, float press)
    {
        if (_overlay == null) return;
        float alpha = Mathf.Max(hover * 0.06f, press * 0.14f);
        _overlay.color = new Color(_overlayTint.r, _overlayTint.g, _overlayTint.b, alpha);
    }

    private void CacheTrackedTexts()
    {
        _trackedTexts.Clear();
        TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text != null) _trackedTexts.Add((text, text.color));
        }
    }

    private void RestoreEnabledColors()
    {
        for (int i = 0; i < _trackedTexts.Count; i++)
        {
            var entry = _trackedTexts[i];
            if (entry.Text != null) entry.Text.color = entry.EnabledColor;
        }
    }

    private void RefreshDisabledState(bool force)
    {
        if (_button == null) return;
        bool interactable = _button.IsInteractable();
        if (!force && interactable == _lastInteractable) return;

        _lastInteractable = interactable;
        if (!interactable)
        {
            if (!_isDimmed)
            {
                CacheTrackedTexts();
                _isDimmed = true;
            }
            for (int i = 0; i < _trackedTexts.Count; i++)
            {
                var entry = _trackedTexts[i];
                if (entry.Text != null) entry.Text.color = _disabledTextColor;
            }
        }
        else if (_isDimmed)
        {
            RestoreEnabledColors();
            _isDimmed = false;
        }
    }
}

[DisallowMultipleComponent]
public sealed class UiScrollEdgeFade : MonoBehaviour
{
    private const float FadeHeight = 28f;
    private static Texture2D s_topTexture;
    private static Texture2D s_bottomTexture;
    private static Texture2D s_leftTexture;
    private static Texture2D s_rightTexture;

    private ScrollRect _scroll;
    private RawImage _topFade;
    private RawImage _bottomFade;
    private RawImage _leftFade;
    private RawImage _rightFade;
    private Color _fadeColor = CountryGovernmentTheme.Background;

    public static UiScrollEdgeFade Attach(ScrollRect scroll, Color? backgroundColor = null)
    {
        if (scroll == null || scroll.viewport == null) return null;

        UiScrollEdgeFade fade = scroll.GetComponent<UiScrollEdgeFade>() ?? scroll.gameObject.AddComponent<UiScrollEdgeFade>();
        fade._scroll = scroll;
        if (backgroundColor.HasValue) fade._fadeColor = backgroundColor.Value;
        fade.EnsureFades();
        fade.UpdateOpacity();
        return fade;
    }

    public void SetFadeColor(Color backgroundColor)
    {
        _fadeColor = backgroundColor;
        UpdateOpacity();
    }

    private bool IsHorizontalOnly => _scroll != null && _scroll.horizontal && !_scroll.vertical;

    private void EnsureFades()
    {
        if (_scroll == null || _scroll.viewport == null) return;

        if (IsHorizontalOnly)
        {
            if (_leftFade == null) _leftFade = CreateHorizontalEdge("LeftEdgeFade", left: true);
            if (_rightFade == null) _rightFade = CreateHorizontalEdge("RightEdgeFade", left: false);
            return;
        }

        if (_topFade == null) _topFade = CreateEdge("TopEdgeFade", top: true);
        if (_bottomFade == null) _bottomFade = CreateEdge("BottomEdgeFade", top: false);
    }

    private RawImage CreateHorizontalEdge(string name, bool left)
    {
        Transform existing = _scroll.viewport.Find(name);
        if (existing != null && existing.TryGetComponent(out RawImage found)) return found;

        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(_scroll.viewport, false);
        rect.SetAsLastSibling();
        rect.anchorMin = left ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
        rect.anchorMax = left ? new Vector2(0f, 1f) : new Vector2(1f, 1f);
        rect.pivot = left ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(FadeHeight, 0f);
        go.GetComponent<LayoutElement>().ignoreLayout = true;

        var image = go.GetComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = GetHorizontalGradientTexture(left);
        image.color = Color.clear;
        return image;
    }

    private RawImage CreateEdge(string name, bool top)
    {
        Transform existing = _scroll.viewport.Find(name);
        if (existing != null && existing.TryGetComponent(out RawImage found)) return found;

        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(_scroll.viewport, false);
        rect.SetAsLastSibling();
        rect.anchorMin = top ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
        rect.anchorMax = top ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
        rect.pivot = top ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(0f, FadeHeight);
        go.GetComponent<LayoutElement>().ignoreLayout = true;

        var image = go.GetComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = GetGradientTexture(top);
        image.color = Color.clear;
        return image;
    }

    private void LateUpdate()
    {
        UpdateOpacity();
    }

    private void UpdateOpacity()
    {
        if (_scroll == null || _scroll.viewport == null || _scroll.content == null) return;
        EnsureFades();

        if (IsHorizontalOnly)
        {
            if (_leftFade == null || _rightFade == null) return;
            _leftFade.transform.SetAsLastSibling();
            _rightFade.transform.SetAsLastSibling();

            float contentWidth = _scroll.content.rect.width;
            float viewWidth = _scroll.viewport.rect.width;
            float overflow = contentWidth - viewWidth;
            if (overflow <= 4f)
            {
                _leftFade.color = Color.clear;
                _rightFade.color = Color.clear;
                return;
            }

            float pos = Mathf.Clamp01(_scroll.horizontalNormalizedPosition);
            float leftAlpha = Mathf.Clamp01(pos * (overflow / 24f));
            float rightAlpha = Mathf.Clamp01((1f - pos) * (overflow / 24f));
            _leftFade.color = new Color(_fadeColor.r, _fadeColor.g, _fadeColor.b, leftAlpha * 0.92f);
            _rightFade.color = new Color(_fadeColor.r, _fadeColor.g, _fadeColor.b, rightAlpha * 0.92f);
            return;
        }

        if (_topFade == null || _bottomFade == null) return;

        _topFade.transform.SetAsLastSibling();
        _bottomFade.transform.SetAsLastSibling();

        float contentHeight = _scroll.content.rect.height;
        float viewHeight = _scroll.viewport.rect.height;
        float vOverflow = contentHeight - viewHeight;
        if (vOverflow <= 4f)
        {
            _topFade.color = Color.clear;
            _bottomFade.color = Color.clear;
            return;
        }

        float vPos = Mathf.Clamp01(_scroll.verticalNormalizedPosition);
        float topAlpha = Mathf.Clamp01((1f - vPos) * (vOverflow / 24f));
        float bottomAlpha = Mathf.Clamp01(vPos * (vOverflow / 24f));
        _topFade.color = new Color(_fadeColor.r, _fadeColor.g, _fadeColor.b, topAlpha * 0.92f);
        _bottomFade.color = new Color(_fadeColor.r, _fadeColor.g, _fadeColor.b, bottomAlpha * 0.92f);
    }

    private static Texture2D GetHorizontalGradientTexture(bool left)
    {
        if (left && s_leftTexture != null) return s_leftTexture;
        if (!left && s_rightTexture != null) return s_rightTexture;

        const int width = 32;
        var tex = new Texture2D(width, 1, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave,
        };
        for (int x = 0; x < width; x++)
        {
            float t = x / (float)(width - 1);
            float alpha = left ? 1f - t : t;
            tex.SetPixel(x, 0, new Color(1f, 1f, 1f, alpha * alpha));
        }

        tex.Apply();
        if (left) s_leftTexture = tex;
        else s_rightTexture = tex;
        return tex;
    }

    private static Texture2D GetGradientTexture(bool top)
    {
        if (top && s_topTexture != null) return s_topTexture;
        if (!top && s_bottomTexture != null) return s_bottomTexture;

        const int height = 32;
        var tex = new Texture2D(1, height, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave,
        };
        for (int y = 0; y < height; y++)
        {
            float t = y / (float)(height - 1);
            float alpha = top ? t : 1f - t;
            tex.SetPixel(0, y, new Color(1f, 1f, 1f, alpha * alpha));
        }

        tex.Apply();
        if (top) s_topTexture = tex;
        else s_bottomTexture = tex;
        return tex;
    }
}
