using UnityEngine;
using UnityEngine.UI;

public sealed class CountryPopIn : MonoBehaviour
{
    private const float Duration = .28f;
    private RectTransform _card;
    private CanvasGroup _group;
    private Graphic _dim;
    private float _dimAlpha, _time = Duration;

    public static void Attach(GameObject window, RectTransform card, Graphic dim, bool addTrim = true)
    {
        if (window == null || card == null) return;
        var pop = window.GetComponent<CountryPopIn>() ?? window.AddComponent<CountryPopIn>();
        pop._card = card; pop._dim = dim;
        pop._dimAlpha = dim != null ? dim.color.a : 0;
        pop._group = card.TryGetComponent(out CanvasGroup group) ? group : card.gameObject.AddComponent<CanvasGroup>();
        if (addTrim) Trim(card);
    }

    private static void Trim(RectTransform card)
    {
        var glow = CountryUiKit.Slant(card, "Glow", new Color(.89f, .74f, .41f, .16f), 0, 0).rectTransform;
        glow.anchorMin = new Vector2(0, 1); glow.anchorMax = Vector2.one; glow.pivot = new Vector2(.5f, 1);
        glow.offsetMin = new Vector2(0, -120); glow.offsetMax = Vector2.zero;
        var surface = card.Find("Frame") ?? card.Find("Face");
        glow.SetSiblingIndex(surface != null ? surface.GetSiblingIndex() + 1 : 0);
        var trim = CountryUiKit.Node("Trim", card);
        trim.anchorMin = new Vector2(0, 1); trim.anchorMax = Vector2.one; trim.pivot = new Vector2(.5f, 1);
        trim.offsetMin = new Vector2(16, -6); trim.offsetMax = new Vector2(-16, 0);
        foreach (float side in new[] { -1f, 1f })
        {
            var line = CountryUiKit.Slant(trim, "Line", CountryGovernmentTheme.Accent, 0, 0).rectTransform;
            line.anchorMin = new Vector2(side < 0 ? 0f : .5f, .5f);
            line.anchorMax = new Vector2(side < 0 ? .5f : 1f, .5f);
            line.pivot = new Vector2(.5f, .5f);
            line.offsetMin = new Vector2(side < 0 ? 0f : 14f, -2f);
            line.offsetMax = new Vector2(side < 0 ? -14f : 0f, 2f);
            line.localScale = new Vector3(side, 1, 1);
        }
        var gem = CountryUiKit.Place(CountryUiKit.Node("Gem", trim), new Vector2(.5f, .5f), Vector2.zero, new Vector2(22, 22)).gameObject.AddComponent<UiOrnamentGraphic>();
        gem.Configure(UiOrnamentGraphic.OrnamentShape.FacetedDiamond, new Color(0.18f, 0.14f, 0.08f, 0.9f));
        gem.color = CountryGovernmentTheme.AccentText; gem.raycastTarget = false;
    }

    private void OnEnable() { _time = 0; Apply(); }

    private void Update()
    {
        if (_time >= Duration) return;
        _time += Time.unscaledDeltaTime;
        Apply();
    }

    private void Apply()
    {
        if (_card == null) return;
        float t = Mathf.Clamp01(_time / Duration), back = t - 1;
        _card.localScale = Vector3.one * Mathf.LerpUnclamped(.86f, 1, back * back * (2.7f * back + 1.7f) + 1);
        _group.alpha = Mathf.Clamp01(t * 3);
        if (_dim == null) return;
        var color = _dim.color; color.a = _dimAlpha * Mathf.Clamp01(t * 2.5f); _dim.color = color;
    }
}
