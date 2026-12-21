using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CountryResourceHud : MonoBehaviour
{
    private const float FloatTime = 1.6f, PunchTime = .35f;
    [SerializeField] private TextMeshProUGUI _population, _taxIncome, _wood, _ore;
    private PlayDataManager _resources;
    private TextMeshProUGUI[] _labels;
    private readonly int[] _shown = new int[4];
    private readonly float[] _punch = { PunchTime, PunchTime, PunchTime, PunchTime };
    private readonly List<(RectTransform Rect, CanvasGroup Group, float Age)> _deltas = new();
    private bool _ready;

    private void Start()
    {
        _resources = PlayDataManager.Instance;
        if (_resources == null)
        {
            Debug.LogError("CountryResourceHud requires PlayDataManager.", this);
            enabled = false;
            return;
        }
        _labels = new[] { _population, _taxIncome, _wood, _ore };
        Subscribe();
    }

    private void OnEnable() { if (_resources != null) Subscribe(); }
    private void Subscribe()
    {
        _resources.OnResourcesChanged += Refresh;
        Refresh();
    }

    private void Refresh()
    {
        int[] values = { _resources.Population, _resources.Treasury, _resources.Wood, _resources.Ore };
        for (int i = 0; i < _labels.Length; i++)
        {
            _labels[i].text = CountryResourceDisplay.Format(values[i]);
            if (_ready && values[i] != _shown[i]) { ShowDelta(_labels[i], values[i] - _shown[i]); _punch[i] = 0; }
            _shown[i] = values[i];
        }
        _ready = true;
    }

    private void ShowDelta(TextMeshProUGUI label, int delta)
    {
        var rect = CountryUiKit.Node("Delta", label.transform);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0); rect.pivot = new Vector2(.5f, 1);
        rect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        var back = rect.gameObject.AddComponent<Image>();
        CombatHudTheme.ApplyRoundedFill(back, new Color(.06f, .09f, .14f, .90f), pill: true);
        back.raycastTarget = false;
        CombatHudTheme.EnsureBorderFrame(rect, new Color(.84f, .72f, .44f, .55f));
        var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(16, 16, 6, 6);
        layout.childControlWidth = layout.childControlHeight = true;
        var fitter = rect.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var text = CountryUiKit.Node("Value", rect).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = label.font; text.fontSharedMaterial = label.fontSharedMaterial; text.fontSize = label.fontSize * .8f; text.fontStyle = FontStyles.Bold;
        text.color = delta > 0 ? CountryUiKit.Gain : CountryUiKit.Loss;
        text.text = CountryUiKit.Signed(delta); text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        var group = rect.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        _deltas.Add((rect, group, 0));
        Move(rect, group, 0);
    }

    private static void Move(RectTransform rect, CanvasGroup group, float age)
    {
        float rise = 1 - Mathf.Pow(1 - Mathf.Clamp01(age / .5f), 3);
        rect.anchoredPosition = new Vector2(0, -6 - 26 * rise);
        group.alpha = Mathf.Clamp01(age / .12f) * Mathf.Clamp01((FloatTime - age) / .4f);
    }

    private void Update()
    {
        if (_labels == null) return;
        for (int i = _deltas.Count - 1; i >= 0; i--)
        {
            var (rect, group, age) = _deltas[i];
            age += Time.unscaledDeltaTime;
            if (rect == null || age >= FloatTime)
            {
                if (rect != null) Destroy(rect.gameObject);
                _deltas.RemoveAt(i);
                continue;
            }
            Move(rect, group, age);
            _deltas[i] = (rect, group, age);
        }
        for (int i = 0; i < _labels.Length; i++)
        {
            if (_punch[i] >= PunchTime) continue;
            _punch[i] = Mathf.Min(PunchTime, _punch[i] + Time.unscaledDeltaTime);
            float p = 1 - _punch[i] / PunchTime;
            _labels[i].transform.localScale = Vector3.one * (1 + .22f * p * p);
        }
    }

    private void OnDisable()
    {
        if (_resources != null) _resources.OnResourcesChanged -= Refresh;
    }
}
