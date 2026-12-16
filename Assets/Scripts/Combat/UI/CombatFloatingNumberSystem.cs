using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 戦闘中の被ダメージ・回復・防御無効化をキャラ頭上にポップアップ表示する軽量プールシステム。
/// </summary>
[DisallowMultipleComponent]
public sealed class CombatFloatingNumberSystem : MonoBehaviour
{
    private const int PoolSize = 18;
    private const float Duration = 0.78f;
    private const float WorldYOffset = 2.4f;
    private const float RisePixels = 58f;

    private static readonly Color AllyDamageColor = new(1f, 0.36f, 0.32f, 1f);
    private static readonly Color EnemyDamageColor = new(1f, 0.95f, 0.86f, 1f);
    private static readonly Color BigDamageColor = new(1f, 0.84f, 0.30f, 1f);
    private static readonly Color GuardColor = new(0.60f, 0.88f, 1f, 1f);
    private static readonly Color HealColor = new(0.42f, 0.96f, 0.58f, 1f);
    private static readonly Color ShadowColor = new(0.02f, 0.03f, 0.06f, 0.90f);

    private sealed class Entry
    {
        public GameObject Root;
        public RectTransform Rect;
        public TextMeshProUGUI Shadow;
        public TextMeshProUGUI Label;
        public Vector3 WorldAnchor;
        public Vector2 RandomOffset;
        public Color BaseColor;
        public float Elapsed;
        public bool Active;
    }

    private static CombatFloatingNumberSystem s_instance;

    private RectTransform _canvasRect;
    private TMP_FontAsset _font;
    private readonly Entry[] _pool = new Entry[PoolSize];
    private int _nextIndex;

    public static void EnsureActive(TMP_FontAsset font)
    {
        if (s_instance == null)
        {
            s_instance = FindAnyObjectByType<CombatFloatingNumberSystem>();
        }

        if (s_instance == null)
        {
            var host = new GameObject(
                "CombatFloatingNumberCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(CombatFloatingNumberSystem));
            Canvas canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -5;

            CanvasScaler scaler = host.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(2532f, 1170f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            s_instance = host.GetComponent<CombatFloatingNumberSystem>();
            s_instance._canvasRect = (RectTransform)host.transform;
        }

        if (font != null)
        {
            s_instance.SetFont(font);
        }
    }

    public static void ClearAll()
    {
        if (s_instance == null) return;
        for (int i = 0; i < s_instance._pool.Length; i++)
        {
            Entry entry = s_instance._pool[i];
            if (entry == null) continue;
            entry.Active = false;
            if (entry.Root != null) entry.Root.SetActive(false);
        }
    }

    private void Awake()
    {
        if (s_instance != null && s_instance != this)
        {
            Destroy(gameObject);
            return;
        }

        s_instance = this;
        _canvasRect = transform as RectTransform;
    }

    private void OnEnable()
    {
        CombatDamageEvents.Resolved -= OnDamageResolved;
        CombatDamageEvents.Resolved += OnDamageResolved;
        CombatHealingEvents.Resolved -= OnHealingResolved;
        CombatHealingEvents.Resolved += OnHealingResolved;
    }

    private void OnDisable()
    {
        CombatDamageEvents.Resolved -= OnDamageResolved;
        CombatHealingEvents.Resolved -= OnHealingResolved;
    }

    private void OnDestroy()
    {
        if (s_instance == this)
        {
            s_instance = null;
        }
    }

    private void SetFont(TMP_FontAsset font)
    {
        _font = font;
        for (int i = 0; i < _pool.Length; i++)
        {
            Entry entry = _pool[i];
            if (entry == null) continue;
            ApplyFont(entry.Shadow, font);
            ApplyFont(entry.Label, font);
        }
    }

    private void OnDamageResolved(CombatDamageEvent ev)
    {
        if (!CombatBattleFlow.IsRunning || ev.Target == null || _font == null) return;
        if (ev.WasPrevented)
        {
            Spawn(ev.Target.transform.position, "GUARD", GuardColor, 26f);
            return;
        }

        if (ev.Amount <= 0) return;
        Color color = ev.Target.Team == CombatTeam.Ally
            ? AllyDamageColor
            : (ev.Amount >= 40 ? BigDamageColor : EnemyDamageColor);
        float size = ev.Amount >= 40 ? 36f : 30f;
        Spawn(ev.Target.transform.position, ev.Amount.ToString(), color, size);
    }

    private void OnHealingResolved(CombatHealingEvent ev)
    {
        if (!CombatBattleFlow.IsRunning || ev.Target == null || ev.Amount <= 0 || _font == null) return;
        Spawn(ev.Target.transform.position, $"+{ev.Amount}", HealColor, 30f);
    }

    private void Spawn(Vector3 worldPos, string text, Color color, float fontSize)
    {
        if (_canvasRect == null || _font == null) return;
        Entry entry = GetOrCreateEntry(_nextIndex);
        _nextIndex = (_nextIndex + 1) % PoolSize;

        entry.Active = true;
        entry.Elapsed = 0f;
        entry.WorldAnchor = worldPos + Vector3.up * WorldYOffset;
        entry.RandomOffset = new Vector2(Random.Range(-22f, 22f), Random.Range(-6f, 12f));
        entry.BaseColor = color;
        entry.Shadow.text = text;
        entry.Shadow.fontSize = fontSize;
        entry.Label.text = text;
        entry.Label.fontSize = fontSize;
        entry.Root.SetActive(true);
        UpdateEntryVisual(entry, Camera.main);
    }

    private Entry GetOrCreateEntry(int index)
    {
        if (_pool[index] != null) return _pool[index];

        var root = new GameObject($"FloatingNum_{index}", typeof(RectTransform));
        root.transform.SetParent(_canvasRect, worldPositionStays: false);
        var rect = (RectTransform)root.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(180f, 52f);

        TextMeshProUGUI shadow = CreateText(root.transform, "Shadow", new Vector2(2f, -2f));
        TextMeshProUGUI label = CreateText(root.transform, "Label", Vector2.zero);
        root.SetActive(false);

        var entry = new Entry
        {
            Root = root,
            Rect = rect,
            Shadow = shadow,
            Label = label,
        };
        _pool[index] = entry;
        return entry;
    }

    private TextMeshProUGUI CreateText(Transform parent, string name, Vector2 offset)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, worldPositionStays: false);
        var rect = (RectTransform)obj.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = offset;
        rect.offsetMax = offset;

        var tmp = obj.GetComponent<TextMeshProUGUI>();
        ApplyFont(tmp, _font);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void ApplyFont(TextMeshProUGUI tmp, TMP_FontAsset font)
    {
        if (tmp == null || font == null) return;
        tmp.font = font;
        if (font.material != null)
        {
            tmp.fontSharedMaterial = font.material;
        }
    }

    private void LateUpdate()
    {
        bool running = CombatBattleFlow.IsRunning;
        Camera cam = Camera.main;
        float dt = Time.unscaledDeltaTime;

        for (int i = 0; i < _pool.Length; i++)
        {
            Entry entry = _pool[i];
            if (entry == null || !entry.Active) continue;

            entry.Elapsed += dt * (running ? 1f : 3f);
            if (entry.Elapsed >= Duration)
            {
                entry.Active = false;
                entry.Root.SetActive(false);
                continue;
            }

            UpdateEntryVisual(entry, cam);
        }
    }

    private void UpdateEntryVisual(Entry entry, Camera cam)
    {
        if (cam == null || _canvasRect == null)
        {
            entry.Root.SetActive(false);
            return;
        }

        Vector3 screenPoint = cam.WorldToScreenPoint(entry.WorldAnchor);
        if (screenPoint.z <= 0f)
        {
            entry.Root.SetActive(false);
            return;
        }

        if (!entry.Root.activeSelf) entry.Root.SetActive(true);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _canvasRect, screenPoint, null, out Vector2 localPoint))
        {
            entry.Root.SetActive(false);
            return;
        }

        float t = Mathf.Clamp01(entry.Elapsed / Duration);
        float easeOut = 1f - (1f - t) * (1f - t);
        entry.Rect.anchoredPosition = localPoint + entry.RandomOffset + Vector2.up * (RisePixels * easeOut);

        float scale = t < 0.14f
            ? Mathf.Lerp(0.62f, 1.24f, t / 0.14f)
            : (t < 0.28f ? Mathf.Lerp(1.24f, 1.0f, (t - 0.14f) / 0.14f) : 1.0f);
        entry.Rect.localScale = Vector3.one * scale;

        float alpha = t < 0.65f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.65f) / 0.35f);
        Color c = entry.BaseColor;
        c.a *= alpha;
        entry.Label.color = c;
        Color s = ShadowColor;
        s.a *= alpha;
        entry.Shadow.color = s;
    }
}
