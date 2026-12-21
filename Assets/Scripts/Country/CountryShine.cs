using UnityEngine;
using UnityEngine.UI;

public sealed class CountryShine : MonoBehaviour
{
    private const float Sweep = .6f;
    private RectTransform _band;
    private Selectable _button;
    private float _period;

    public static CountryShine Attach(RectTransform target, float period = 2.8f)
    {
        var clip = CountryUiKit.Fill(CountryUiKit.Node("Shine", target));
        if (target.Find("Surface") is RectTransform surface
            && surface.anchorMin == Vector2.zero && surface.anchorMax == Vector2.one)
        {
            clip.offsetMin = surface.offsetMin;
            clip.offsetMax = surface.offsetMax;
        }
        clip.gameObject.AddComponent<RectMask2D>();
        var band = CountryUiKit.Slant(clip, "Band", new Color(1, 1, 1, .32f), 28).rectTransform;
        band.anchorMin = Vector2.zero; band.anchorMax = new Vector2(0, 1);
        band.pivot = new Vector2(.5f, .5f); band.sizeDelta = new Vector2(64, 0);
        band.gameObject.SetActive(false);
        var shine = target.gameObject.AddComponent<CountryShine>();
        shine._band = band; shine._period = period; shine._button = target.GetComponent<Selectable>();
        return shine;
    }

    private void Update()
    {
        float t = Mathf.Repeat(Time.unscaledTime, _period) / Sweep;
        bool visible = t < 1 && (_button == null || _button.IsInteractable());
        _band.gameObject.SetActive(visible);
        if (!visible) return;
        float width = ((RectTransform)_band.parent).rect.width;
        _band.anchoredPosition = new Vector2(Mathf.Lerp(-64, width + 64, t), 0);
    }
}
