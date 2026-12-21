using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CombatBattleMapView;

public sealed class CombatPlayerMagicCutInView : MonoBehaviour
{
    private CanvasGroup _group;
    private RectTransform _band;
    private TMP_Text _label;
    private CountrySlantGraphic _topLine;
    private CountrySlantGraphic _bottomLine;
    private UiOrnamentGraphic _leftGem;
    private UiOrnamentGraphic _rightGem;
    private float _age = -1;
    private const float Duration = 1.2f;
    public bool IsVisible => gameObject.activeSelf && _age >= 0;
    public string Caption => _label.text;

    public static CombatPlayerMagicCutInView Create(Transform parent, TMP_FontAsset font)
    {
        var root = Rect("PlayerMagicCutIn", parent);
        Stretch(root, Vector2.zero, Vector2.one);
        var view = root.gameObject.AddComponent<CombatPlayerMagicCutInView>();
        view._group = root.gameObject.AddComponent<CanvasGroup>();
        view._group.blocksRaycasts = view._group.interactable = false;

        view._band = Rect("Band", root);
        Stretch(view._band, new Vector2(0f, .5f), new Vector2(1f, .5f));
        view._band.sizeDelta = new Vector2(0, 168);

        var background = view._band.gameObject.AddComponent<CountrySlantGraphic>();
        background.color = new Color(.03f, .05f, .09f, .92f);
        background.Configure(48f, 0.2f);
        background.raycastTarget = false;

        view._topLine = CreateAccentLine(view._band, "TopAccent", new Vector2(0, 1), Vector2.one, 4f);
        view._bottomLine = CreateAccentLine(view._band, "BottomAccent", Vector2.zero, new Vector2(1, 0), 4f);
        view._leftGem = CreateGem(view._band, "LeftGem", -320f);
        view._rightGem = CreateGem(view._band, "RightGem", 320f);

        view._label = Label(view._band, "Caption", "", font, 54);
        view._label.fontStyle = FontStyles.Bold;
        view._label.characterSpacing = 12f;
        Stretch(view._label.rectTransform, Vector2.zero, Vector2.one);
        view.Clear();
        return view;
    }

    private static CountrySlantGraphic CreateAccentLine(RectTransform parent, string name, Vector2 min, Vector2 max, float height)
    {
        var line = Rect(name, parent).gameObject.AddComponent<CountrySlantGraphic>();
        Stretch(line.rectTransform, min, max);
        line.rectTransform.sizeDelta = new Vector2(0, height);
        line.Configure(48f, 0.2f);
        line.raycastTarget = false;
        return line;
    }

    private static UiOrnamentGraphic CreateGem(RectTransform parent, string name, float xOffset)
    {
        var gem = Rect(name, parent).gameObject.AddComponent<UiOrnamentGraphic>();
        gem.rectTransform.anchorMin = gem.rectTransform.anchorMax = new Vector2(.5f, .5f);
        gem.rectTransform.anchoredPosition = new Vector2(xOffset, 0);
        gem.rectTransform.sizeDelta = new Vector2(22, 22);
        gem.Configure(UiOrnamentGraphic.OrnamentShape.FacetedDiamond);
        gem.raycastTarget = false;
        return gem;
    }

    public void Show(SkillId id)
    {
        if (!CombatPlayerMagicSettings.IsPlayerMagic(id)) return;
        _label.text = CombatPlayerMagicSettings.Label(id) + "発動";
        float halfW = _label.GetPreferredValues(_label.text).x * 0.5f + 46f;
        _leftGem.rectTransform.anchoredPosition = new Vector2(-halfW, 0f);
        _rightGem.rectTransform.anchoredPosition = new Vector2(halfW, 0f);
        Color accentColor = Color.Lerp(SkillVfxArt.ColorFor(id), new Color(1f, 0.88f, 0.55f), 0.25f);
        _topLine.color = _bottomLine.color = _leftGem.color = _rightGem.color = accentColor;
        _label.color = Color.Lerp(SkillVfxArt.ColorFor(id), Color.white, 0.35f);
        _age = 0; _group.alpha = 0;
        gameObject.SetActive(true); transform.SetAsLastSibling();
        Animate();
    }

    public void Clear()
    {
        _age = -1; _group.alpha = 0; gameObject.SetActive(false);
    }

    private void OnDisable() => _age = -1;

    private void Update()
    {
        _age += Time.unscaledDeltaTime;
        if (_age >= Duration) { Clear(); return; }
        Animate();
    }

    private void Animate()
    {
        float enter = Mathf.SmoothStep(0, 1, Mathf.Clamp01(_age / .15f));
        _group.alpha = enter * Mathf.Clamp01((Duration - _age) / .2f);
        _band.anchoredPosition = new Vector2((1 - enter) * ((RectTransform)transform).rect.width * .12f, 0);
        float scale = Mathf.Lerp(0.96f, 1.02f, Mathf.Clamp01(_age / Duration));
        _label.rectTransform.localScale = new Vector3(scale, scale, 1f);
    }
}
