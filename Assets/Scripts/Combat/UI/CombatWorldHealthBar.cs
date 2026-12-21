using System;
using UnityEngine;
using UnityEngine.UI;
using WarSimulation.Combat.Map;

public interface ICombatHealthSource
{
    int HP { get; }
    int MaxHP { get; }
    bool IsAlive { get; }
    event Action HealthChanged;
}

[DisallowMultipleComponent]
public sealed class CombatWorldHealthBar : MonoBehaviour
{
    [SerializeField] private Vector3 _localOffset = new Vector3(0f, 2.2f, 0f);
    [SerializeField, Min(0.1f)] private float _barWidth = 1f;
    [SerializeField, Min(0.02f)] private float _barHeight = 0.12f;
    [SerializeField] private Color _backgroundColor = new Color(0.1f, 0.1f, 0.1f, 0.85f);
    [SerializeField] private Color _fillColor = new Color(0.2f, 0.85f, 0.25f, 1f);

    private ICombatHealthSource _source;
    private Transform _barRoot;
    private Image _fillImage;
    private Image _delayFillImage;
    private Transform _cameraTransform;
    private Character _character;
    private CombatStatusIconRow _statusIcons;
    private float _targetRatio = 1f;
    private float _delayRatio = 1f;
    private float _statusRefreshTimer;
    private bool _hasRatio;

    public void Configure(ICombatHealthSource source, Vector3? localOffset = null, float? barWidth = null)
    {
        if (_source != null)
        {
            _source.HealthChanged -= Refresh;
        }

        _source = source;
        if (localOffset.HasValue) _localOffset = localOffset.Value;
        if (barWidth.HasValue) _barWidth = barWidth.Value;

        _character = GetComponent<Character>();
        if (_character != null)
        {
            _fillColor = _character.Team == CombatTeam.Ally ? CombatHudTheme.AllyBar : CombatHudTheme.EnemyBar;
        }
        else if (TryGetComponent<MagicStone>(out MagicStone stone))
        {
            _fillColor = stone.FeatureType == FeatureType.OwnMainStone ? CombatHudTheme.AllyBar : CombatHudTheme.EnemyBar;
        }

        EnsureBuilt();
        if (_fillImage != null) _fillImage.color = _fillColor;
        _hasRatio = false;
        if (_character != null && _statusIcons == null)
        {
            var icons = new GameObject("StatusEffects", typeof(RectTransform));
            RectTransform rect = icons.GetComponent<RectTransform>();
            rect.SetParent(_barRoot, false);
            float size = 28.6652f;
            rect.sizeDelta = new Vector2(_barWidth * 100f, size);
            rect.anchoredPosition = new Vector2(0f, _barHeight * 50f + size / 2f + 3f);
            _statusIcons = new CombatStatusIconRow(rect, size, 3f, TextAnchor.MiddleCenter);
        }
        _statusIcons?.Refresh(_character);
        Refresh();

        if (_source != null)
        {
            _source.HealthChanged += Refresh;
        }
    }

    private void OnDestroy()
    {
        if (_source != null)
        {
            _source.HealthChanged -= Refresh;
        }
    }

    private void LateUpdate()
    {
        if (_barRoot == null) return;

        float dt = Time.unscaledDeltaTime;
        _statusRefreshTimer += dt;
        if (_statusRefreshTimer >= 0.15f)
        {
            _statusRefreshTimer = 0f;
            _statusIcons?.Refresh(_character);
        }

        if (_fillImage != null)
        {
            if (!Mathf.Approximately(_fillImage.fillAmount, _targetRatio))
            {
                _fillImage.fillAmount = Mathf.MoveTowards(_fillImage.fillAmount, _targetRatio, dt * 8f);
            }
            if (_delayFillImage != null)
            {
                _delayRatio = _delayRatio > _targetRatio
                    ? Mathf.MoveTowards(_delayRatio, _targetRatio, dt * 1.4f)
                    : _targetRatio;
                if (!Mathf.Approximately(_delayFillImage.fillAmount, _delayRatio))
                {
                    _delayFillImage.fillAmount = _delayRatio;
                }
            }
        }

        _barRoot.position = transform.position + _localOffset;

        if (_cameraTransform == null && Camera.main != null)
        {
            _cameraTransform = Camera.main.transform;
        }

        if (_cameraTransform != null)
        {
            _barRoot.rotation = Quaternion.LookRotation(_barRoot.position - _cameraTransform.position);
        }
    }

    private void EnsureBuilt()
    {
        if (_barRoot != null) return;

        var root = new GameObject("HealthBar", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, worldPositionStays: true);
        _barRoot = root.transform;

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        RectTransform canvasRect = root.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(_barWidth * 100f, _barHeight * 100f);
        canvasRect.localScale = Vector3.one * 0.01f;

        Image border = CreateBarImage(root.transform, "Border", new Color(0.02f, 0.03f, 0.05f, 0.96f), Image.Type.Sliced, anchorMin: Vector2.zero, anchorMax: Vector2.one);
        border.sprite = CombatHudTheme.PillFillSprite;
        border.pixelsPerUnitMultiplier = 1f;
        border.rectTransform.offsetMin = new Vector2(-3f, -3f);
        border.rectTransform.offsetMax = new Vector2(3f, 3f);

        Image background = CreateBarImage(root.transform, "Background", new Color(0.06f, 0.08f, 0.11f, 0.92f), Image.Type.Sliced, anchorMin: Vector2.zero, anchorMax: Vector2.one);
        background.sprite = CombatHudTheme.PillFillSprite;
        background.pixelsPerUnitMultiplier = 1f;
        background.gameObject.AddComponent<Mask>().showMaskGraphic = true;

        _delayFillImage = CreateBarImage(background.transform, "DelayFill", new Color(0.98f, 0.85f, 0.42f, 0.92f), Image.Type.Filled, anchorMin: Vector2.zero, anchorMax: Vector2.one);
        _fillImage = CreateBarImage(background.transform, "Fill", _fillColor, Image.Type.Filled, anchorMin: Vector2.zero, anchorMax: Vector2.one);
    }

    private static Image CreateBarImage(
        Transform parent,
        string name,
        Color color,
        Image.Type imageType,
        Vector2 anchorMin,
        Vector2 anchorMax,
        int siblingIndex = -1)
    {
        var imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(parent, false);

        if (siblingIndex >= 0)
        {
            imageObject.transform.SetSiblingIndex(siblingIndex);
        }

        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = imageObject.GetComponent<Image>();
        image.sprite = GetWhiteSprite();
        image.type = imageType;
        image.raycastTarget = false;
        if (imageType == Image.Type.Filled)
        {
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)Image.OriginHorizontal.Left;
        }
        image.color = color;
        return image;
    }

    public void SetVisible(bool visible)
    {
        if (_barRoot != null)
        {
            _barRoot.gameObject.SetActive(visible);
        }
    }

    private void Refresh()
    {
        if (_fillImage == null || _source == null) return;

        int maxHp = Mathf.Max(1, _source.MaxHP);
        float ratio = Mathf.Clamp01(_source.HP / (float)maxHp);
        _targetRatio = ratio;
        if (!_hasRatio)
        {
            _hasRatio = true;
            _fillImage.fillAmount = ratio;
            _delayRatio = ratio;
            if (_delayFillImage != null) _delayFillImage.fillAmount = ratio;
        }
        else if (ratio > _delayRatio)
        {
            // Immediate fill update on heal prevents delay bar from poking out in front of healed HP
            _delayRatio = ratio;
            if (_delayFillImage != null) _delayFillImage.fillAmount = ratio;
        }

        if (_barRoot != null)
        {
            _barRoot.gameObject.SetActive(_source.IsAlive);
        }
    }

    private static Sprite s_whiteSprite;

    internal static Sprite GetWhiteSprite()
    {
        if (s_whiteSprite != null) return s_whiteSprite;

        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        s_whiteSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 100f);
        return s_whiteSprite;
    }
}
