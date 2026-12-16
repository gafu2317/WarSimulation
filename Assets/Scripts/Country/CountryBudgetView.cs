using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = CountryUiKit;
using Theme = CountryGovernmentTheme;
using Center = TMPro.TextAlignmentOptions;

public sealed class CountryBudgetView : MonoBehaviour
{
    private const float HeadHeight = 96, LedgerWidth = 540, Gap = 40, RowHeight = 224, IconSize = 128, SliderLeft = 168, AmountWidth = 260;

    private static readonly Color[] FacilityPalette = {
        Theme.Accent,
        new Color32(118, 168, 214, 255),
        new Color32(150, 210, 168, 255),
        new Color32(138, 200, 198, 255),
        new Color32(214, 134, 108, 255),
        new Color32(174, 152, 214, 255),
        new Color32(182, 196, 214, 255),
    };

    private sealed class Row
    {
        public GameObject Root;
        public TextMeshProUGUI Title, Amount, Bonus, Minimum;
        public RectTransform Coin;
        public Slider Slider;
        public Image Lock;
        public CountrySliderScale Scale;
        public CountryGovernmentFacility Facility;
        public int DisplayedAmount;
    }

    private sealed class Segment { public RectTransform Rect; public Graphic Face; public Image Icon; }

    private Kit _kit;
    private CountryGovernmentData _data;
    private Row[] _rows;
    private Segment[] _segments;
    private TextMeshProUGUI _title, _taxCaption, _tax, _reserve, _basis, _spent, _flowCaption, _flow, _after, _switchState;
    private Image _reservePurse;
    private RectTransform _afterPurse, _bar, _reserveZone, _taxMark, _basisCoin, _thumb, _reserveRow, _lower;
    private CountrySlantGraphic _track, _thumbFace;
    private float _thumbT, _thumbTarget, _lastStepSoundAt = -1f;
    private float[] _segFrom, _segTo, _segTargetFrom, _segTargetTo;
    private bool _hasAnimated;

    public ScrollRect Scroll { get; private set; }

    public void Build(Kit kit, CountryGovernmentData data, RectTransform footer, Sprite coin, Sprite lockIcon, Sprite purse, Func<string, Sprite> icon, Action<int, int> funding, Action toggleTreasury)
    {
        _kit = kit; _data = data;
        var root = (RectTransform)transform;
        var ledger = Kit.Node("Ledger", root);
        ledger.anchorMin = Vector2.zero; ledger.anchorMax = new Vector2(0, 1); ledger.pivot = new Vector2(0, .5f);
        ledger.offsetMin = Vector2.zero; ledger.offsetMax = new Vector2(LedgerWidth, 0);
        BuildLedger(ledger, coin, purse, toggleTreasury);
        BuildShare(footer, purse, icon);

        Scroll = kit.Scroll(root, "Rows", out var content);
        Kit.Fill((RectTransform)Scroll.transform, LedgerWidth + Gap, 0, 0, 0);
        _rows = new Row[data.Facilities.Length];
        for (int i = 0; i < _rows.Length; i++)
        {
            int id = i;
            _rows[i] = BuildRow(content, data.Facilities[i], coin, lockIcon, icon(data.Facilities[i].Name));
            _rows[i].Slider.onValueChanged.AddListener(value =>
            {
                var current = _rows[id];
                if (!current.Slider.gameObject.activeInHierarchy || !current.Slider.interactable) return;
                int rounded = Mathf.RoundToInt(value / 10) * 10;
                if (rounded == current.DisplayedAmount)
                {
                    if (!Mathf.Approximately(value, current.DisplayedAmount)) current.Slider.SetValueWithoutNotify(current.DisplayedAmount);
                    return;
                }
                if (Time.unscaledTime - _lastStepSoundAt >= 0.05f)
                {
                    _lastStepSoundAt = Time.unscaledTime;
                    UiSoundPlayer.Play(UiSoundKind.Step);
                }
                funding(id, rounded);
            });
        }
    }

    private void OnEnable() { if (_bar != null) _bar.gameObject.SetActive(true); }
    private void OnDisable() { if (_bar != null) _bar.gameObject.SetActive(false); }

    private void BuildShare(RectTransform footer, Sprite purse, Func<string, Sprite> icon)
    {
        var bar = Theme.FooterStrip(_kit, footer, "BudgetShare");
        _bar = bar;
        var clip = Kit.Fill(_kit.Box(bar, "Clip", Color.white, 26).rectTransform, 6, 6, 6, 6);
        clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        _reserveZone = Kit.Node("Treasury", clip);
        _reserveZone.gameObject.AddComponent<Image>().color = new Color(Theme.Accent.r, Theme.Accent.g, Theme.Accent.b, .22f);
        _reservePurse = Icon(_reserveZone, purse, 40);
        _segments = new Segment[_data.Facilities.Length];
        _segFrom = new float[_segments.Length];
        _segTo = new float[_segments.Length];
        _segTargetFrom = new float[_segments.Length];
        _segTargetTo = new float[_segments.Length];
        for (int i = 0; i < _segments.Length; i++)
        {
            var face = Kit.Node(_data.Facilities[i].Name, clip).gameObject.AddComponent<Image>();
            face.color = FacilityPalette[i % FacilityPalette.Length]; face.raycastTarget = false;
            _segments[i] = new Segment { Rect = face.rectTransform, Face = face, Icon = Icon(face.rectTransform, icon(_data.Facilities[i].Name), 40) };
        }
        _taxMark = Kit.Node("TaxMark", clip);
        _taxMark.gameObject.AddComponent<Image>().color = Theme.Text;
        bar.gameObject.SetActive(isActiveAndEnabled);
    }

    private void BuildLedger(RectTransform root, Sprite coin, Sprite purse, Action toggleTreasury)
    {
        var banner = Kit.Slant(root, "Banner", Theme.Panel, 28, 0);
        Kit.Place(banner.rectTransform, new Vector2(0, 1), Vector2.zero, new Vector2(LedgerWidth, 80));
        _title = _kit.Label(banner.transform, "Title", 36, Theme.Text, Center.MidlineLeft, true);
        Kit.Fill(_title.rectTransform, 24, 0, 0, 0);

        _taxCaption = Text(root, "TaxCaption", 32, Theme.Muted, HeadHeight, 64);
        _tax = Text(root, "Tax", 44, Theme.Text, HeadHeight, 64, true, Center.MidlineRight);
        _reserveRow = Kit.Node("Treasury", root);
        _reserveRow.anchorMin = new Vector2(0, 1); _reserveRow.anchorMax = Vector2.one; _reserveRow.pivot = new Vector2(.5f, 1);
        _reserveRow.offsetMin = new Vector2(0, -HeadHeight - 128); _reserveRow.offsetMax = new Vector2(0, -HeadHeight - 64);
        Icon(Kit.Place(Kit.Node("Purse", _reserveRow), new Vector2(0, .5f), Vector2.zero, new Vector2(48, 48)), purse, 48);
        var reserveCaption = _kit.Label(_reserveRow, "Caption", 32, Theme.AccentText, Center.MidlineLeft);
        Kit.Fill(reserveCaption.rectTransform, 64, 0, 0, 0);
        reserveCaption.text = "国庫";
        _reserve = Text(_reserveRow, "Value", 44, Theme.AccentText, 0, 64, true, Center.MidlineRight);

        _lower = Kit.Node("Lower", root);
        _lower.anchorMin = new Vector2(0, 1); _lower.anchorMax = Vector2.one; _lower.pivot = new Vector2(.5f, 1);
        _lower.offsetMin = new Vector2(0, -520); _lower.offsetMax = Vector2.zero;
        root = _lower;
        Rule(root, 80);
        Text(root, "BasisCaption", 32, Theme.Text, 104, 88, true).text = "使える額";
        _basis = Text(root, "Basis", 72, Theme.Text, 104, 88, true, Center.MidlineRight);
        _basisCoin = Icon(_basis.rectTransform, coin, 56).rectTransform;
        _basisCoin.anchorMin = _basisCoin.anchorMax = _basisCoin.pivot = new Vector2(1, .5f);

        Text(root, "SpentCaption", 32, Theme.Muted, 208, 64).text = "施設へ配分";
        _spent = Text(root, "Spent", 44, Theme.Text, 208, 64, true, Center.MidlineRight);
        Rule(root, 288);
        _flowCaption = Text(root, "FlowCaption", 32, Theme.Text, 312, 72, true);
        _flow = Text(root, "Flow", 56, Kit.Gain, 312, 72, true, Center.MidlineRight);
        _after = Text(root, "After", 32, Theme.Muted, 392, 56, false, Center.MidlineRight);
        _afterPurse = Icon(_after.rectTransform, purse, 48).rectTransform;
        _afterPurse.anchorMin = _afterPurse.anchorMax = _afterPurse.pivot = new Vector2(1, .5f);
        root = (RectTransform)_lower.parent;

        var button = Kit.Node("UseTreasury", root);
        button.anchorMin = Vector2.zero; button.anchorMax = new Vector2(1, 0); button.pivot = new Vector2(.5f, 0);
        button.offsetMin = Vector2.zero; button.offsetMax = new Vector2(0, 120);
        var face = Kit.Slant(button, "Face", Theme.Panel, 24);
        Kit.Fill(face.rectTransform);
        face.raycastTarget = true;
        var toggle = button.gameObject.AddComponent<Button>();
        toggle.targetGraphic = face;
        Theme.Colors(toggle, Color.white);
        toggle.onClick.AddListener(() => toggleTreasury());
        var motion = button.gameObject.AddComponent<UiButtonMotion>();
        motion.Configure(transparentTarget: false, soundOverride: UiSoundKind.Tab);
        Icon(Kit.Place(Kit.Node("Purse", button), new Vector2(0, .5f), new Vector2(32, 0), new Vector2(80, 80)), purse, 80);
        var label = _kit.Label(button, "Label", 34, Theme.Text, Center.MidlineLeft, true);
        Kit.Fill(label.rectTransform, 128, 0, 176, 0);
        label.text = "国庫も使う";

        _track = Kit.Slant(button, "Switch", Theme.Recess, 12);
        Kit.Place(_track.rectTransform, new Vector2(1, .5f), new Vector2(-36, 0), new Vector2(136, 64));
        _switchState = _kit.Label(_track.transform, "State", 26, Theme.Muted, Center.Center, true);
        _switchState.rectTransform.sizeDelta = new Vector2(72, 64);
        _thumbFace = Kit.Slant(_track.transform, "Thumb", Theme.Face, 10);
        _thumb = _thumbFace.rectTransform;
        _thumb.sizeDelta = new Vector2(60, 52);
    }

    private void Rule(RectTransform root, float top)
    {
        var rule = Kit.Node("Rule", root).gameObject.AddComponent<Image>();
        rule.color = Theme.Line; rule.raycastTarget = false;
        Kit.Place(rule.rectTransform, new Vector2(0, 1), new Vector2(0, -top), new Vector2(LedgerWidth, 2));
    }

    private static Image Icon(RectTransform parent, Sprite sprite, float size)
    {
        var image = Kit.Place(Kit.Node("Icon", parent), new Vector2(.5f, .5f), Vector2.zero, Vector2.one * size).gameObject.AddComponent<Image>();
        image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false;
        if (sprite != null)
        {
            var rect = sprite.rect.size;
            image.rectTransform.sizeDelta = rect * (size / Mathf.Sqrt(rect.x * rect.y));
        }
        return image;
    }

    private Row BuildRow(RectTransform content, CountryGovernmentFacility facility, Sprite coin, Sprite lockIcon, Sprite icon)
    {
        var root = Kit.Node(facility.Name, content);
        root.sizeDelta = new Vector2(0, RowHeight);
        var row = new Row { Root = root.gameObject, Facility = facility };

        var ribbon = Kit.Slant(root, "Ribbon", Theme.Panel, 28, 0);
        ribbon.rectTransform.anchorMin = new Vector2(0, 1); ribbon.rectTransform.anchorMax = Vector2.one; ribbon.rectTransform.pivot = new Vector2(.5f, 1);
        ribbon.rectTransform.offsetMin = new Vector2(64, -96); ribbon.rectTransform.offsetMax = new Vector2(0, -16);

        Icon(Kit.Place(Kit.Node("Symbol", root), new Vector2(0, 1), new Vector2(16, -8), new Vector2(IconSize, IconSize)), icon, 112);
        row.Minimum = _kit.Label(root, "Minimum", 26, Theme.Muted, Center.Center);
        row.Minimum.enableAutoSizing = true; row.Minimum.fontSizeMin = 18; row.Minimum.fontSizeMax = 26;
        Kit.Place(row.Minimum.rectTransform, new Vector2(0, 1), new Vector2(0, -144), new Vector2(SliderLeft, 40));

        row.Title = _kit.Label(root, "Title", 36, Theme.Text, Center.MidlineLeft, true);
        row.Title.overflowMode = TextOverflowModes.Ellipsis;
        var title = row.Title.rectTransform;
        title.anchorMin = new Vector2(0, 1); title.anchorMax = Vector2.one; title.pivot = new Vector2(0, 1);
        title.offsetMin = new Vector2(SliderLeft, -96); title.offsetMax = new Vector2(0, -16);

        row.Amount = _kit.Label(root, "Amount", 56, Theme.Text, Center.MidlineRight, true);
        Kit.Place(row.Amount.rectTransform, Vector2.one, new Vector2(-24, -16), new Vector2(AmountWidth, 80));
        row.Coin = Kit.Place(Kit.Node("Coin", root), Vector2.one, Vector2.zero, new Vector2(48, 48));
        var mark = row.Coin.gameObject.AddComponent<Image>(); mark.sprite = coin; mark.preserveAspect = true; mark.raycastTarget = false;

        row.Bonus = _kit.Label(root, "Bonus", 32, Kit.Gain, Center.MidlineRight, true);
        row.Bonus.rectTransform.sizeDelta = new Vector2(120, 80);
        row.Slider = Slider(root, coin, lockIcon, out row.Scale, out row.Lock);
        var divider = Kit.Node("Divider", root).gameObject.AddComponent<Image>();
        divider.color = Theme.Line; divider.raycastTarget = false;
        divider.rectTransform.anchorMin = Vector2.zero; divider.rectTransform.anchorMax = new Vector2(1, 0); divider.rectTransform.pivot = new Vector2(.5f, 0);
        divider.rectTransform.offsetMin = Vector2.zero; divider.rectTransform.offsetMax = new Vector2(0, 2);
        return row;
    }

    private Slider Slider(RectTransform row, Sprite coin, Sprite lockIcon, out CountrySliderScale scale, out Image lockMark)
    {
        const float handle = 72, track = 16;
        var root = Kit.Node("Slider", row);
        root.anchorMin = new Vector2(0, 1); root.anchorMax = Vector2.one; root.pivot = new Vector2(.5f, .5f);
        root.offsetMin = new Vector2(SliderLeft, -128 - handle / 2); root.offsetMax = new Vector2(-40, -128 + handle / 2);
        var hit = root.gameObject.AddComponent<Image>(); hit.color = Color.clear;

        var groove = Kit.Node("Track", root).gameObject.AddComponent<Image>();
        groove.color = Theme.Recess; groove.raycastTarget = false;
        Bar(groove.rectTransform, handle / 2, track);
        var fillArea = Bar(Kit.Node("FillArea", root), handle / 2, track);
        var fill = Kit.Node("Fill", fillArea).gameObject.AddComponent<Image>();
        fill.color = Theme.Face; fill.raycastTarget = false;
        fill.rectTransform.sizeDelta = Vector2.zero;

        var scaleRect = Kit.Fill(Kit.Node("Scale", root), handle / 2, 0, handle / 2, 0);
        scale = scaleRect.gameObject.AddComponent<CountrySliderScale>();
        scale.raycastTarget = false;
        var labels = new TextMeshProUGUI[5];
        for (int i = 0; i < labels.Length; i++)
        {
            labels[i] = _kit.Label(scaleRect, "Label" + i, 26, Theme.Muted);
            labels[i].rectTransform.sizeDelta = new Vector2(120, 36);
        }

        var area = Kit.Fill(Kit.Node("HandleArea", root), handle / 2, 0, handle / 2, 0);
        var knob = Kit.Node("Handle", area).gameObject.AddComponent<Image>();
        knob.sprite = coin; knob.preserveAspect = true;
        knob.rectTransform.sizeDelta = new Vector2(handle, handle);
        lockMark = Kit.Place(Kit.Node("Lock", knob.rectTransform), new Vector2(.5f, .5f), Vector2.zero, new Vector2(42, 42)).gameObject.AddComponent<Image>();
        lockMark.sprite = lockIcon; lockMark.preserveAspect = true; lockMark.raycastTarget = false; lockMark.enabled = false;

        var slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform; slider.handleRect = knob.rectTransform; slider.targetGraphic = knob;
        slider.minValue = 0;
        Theme.Colors(slider, Color.white);
        scale.Configure(slider, labels);
        return slider;
    }

    private static RectTransform Bar(RectTransform rect, float inset, float height)
    {
        rect.anchorMin = new Vector2(0, .5f); rect.anchorMax = new Vector2(1, .5f);
        rect.offsetMin = new Vector2(inset, -height / 2); rect.offsetMax = new Vector2(-inset, height / 2);
        return rect;
    }

    public void Refresh(CountryGovernmentDraft draft, string title, string taxCaption, Func<int, string> effect)
    {
        if (_bar != null && gameObject.activeInHierarchy && !_bar.gameObject.activeSelf)
        {
            _bar.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_bar);
        }
        bool on = draft.UseTreasury, borrow = draft.TreasuryUsed > 0;
        string extra = "+" + CountryResourceDisplay.Format(draft.TreasuryExtra);
        _title.text = title;
        _taxCaption.text = taxCaption;
        _tax.text = Mono(CountryResourceDisplay.Format(draft.Tax));
        _reserve.text = Mono(extra);
        _reserveRow.gameObject.SetActive(on);
        _lower.anchoredPosition = new Vector2(0, -HeadHeight - (on ? 64 : 0));
        _basis.text = Mono(CountryResourceDisplay.Format(draft.FundingBasis));
        _basisCoin.anchoredPosition = new Vector2(-_basis.GetPreferredValues(_basis.text).x - 16, 0);
        _spent.text = Mono("−" + CountryResourceDisplay.Format(draft.FundingTotal));
        _flowCaption.text = borrow ? "国庫から補填" : "国庫へ";
        _flow.text = Mono(borrow ? "−" + CountryResourceDisplay.Format(draft.TreasuryUsed) : "+" + CountryResourceDisplay.Format(draft.RemainingTax));
        _flow.color = borrow ? Kit.Loss : Kit.Gain;
        _after.text = Mono(CountryResourceDisplay.Format(draft.TreasuryForecast));
        _afterPurse.anchoredPosition = new Vector2(-_after.GetPreferredValues(_after.text).x - 12, 0);
        _switchState.text = on ? "ON" : "OFF";
        _switchState.color = on ? Theme.Ink : Theme.Muted;
        Kit.Place(_switchState.rectTransform, new Vector2(on ? 0 : 1, .5f), Vector2.zero, _switchState.rectTransform.sizeDelta);
        bool snap = !Application.isPlaying || !_hasAnimated;
        _thumbTarget = on ? 1f : 0f;
        if (snap) { _thumbT = _thumbTarget; ApplyThumb(_thumbT); }

        float scale = Mathf.Max(1, Mathf.Max(draft.FundingBasis, draft.FundingTotal));
        float start = 0;
        for (int i = 0; i < _rows.Length; i++)
        {
            var row = _rows[i];
            bool built = draft.Level(i) > 0;
            row.Root.SetActive(built);
            float width = built ? draft.Funding(i) / scale : 0;
            var segment = _segments[i];
            _segTargetFrom[i] = start;
            _segTargetTo[i] = start + width;
            if (snap)
            {
                _segFrom[i] = _segTargetFrom[i];
                _segTo[i] = _segTargetTo[i];
                Span(segment.Rect, _segFrom[i], _segTo[i]);
            }
            segment.Face.enabled = width > 0;
            segment.Icon.enabled = width * _bar.rect.width >= 72;
            start += width;
            if (built) RefreshRow(row, draft, i, effect(i));
        }
        _hasAnimated = true;
        float tax = draft.Tax / scale;
        float remaining = Mathf.Max(0, 1f - start);
        Span(_reserveZone, start, 1f);
        _reserveZone.gameObject.SetActive(remaining > .001f);
        _reservePurse.enabled = remaining * _bar.rect.width >= 48;
        _taxMark.anchorMin = new Vector2(tax, 0); _taxMark.anchorMax = new Vector2(tax, 1);
        _taxMark.sizeDelta = new Vector2(4, 0); _taxMark.anchoredPosition = Vector2.zero;
        _taxMark.gameObject.SetActive(on && draft.TreasuryExtra > 0);
    }

    private void Update()
    {
        if (!Application.isPlaying || !_hasAnimated) return;

        float dt = Time.unscaledDeltaTime * 12f;
        if (!Mathf.Approximately(_thumbT, _thumbTarget))
        {
            _thumbT = Mathf.MoveTowards(_thumbT, _thumbTarget, dt);
            ApplyThumb(_thumbT);
        }

        if (_segments == null) return;
        float segLerp = Mathf.Clamp01(dt);
        for (int i = 0; i < _segments.Length; i++)
        {
            if (Mathf.Approximately(_segFrom[i], _segTargetFrom[i]) && Mathf.Approximately(_segTo[i], _segTargetTo[i])) continue;
            _segFrom[i] = Mathf.Abs(_segTargetFrom[i] - _segFrom[i]) < 0.001f ? _segTargetFrom[i] : Mathf.Lerp(_segFrom[i], _segTargetFrom[i], segLerp);
            _segTo[i] = Mathf.Abs(_segTargetTo[i] - _segTo[i]) < 0.001f ? _segTargetTo[i] : Mathf.Lerp(_segTo[i], _segTargetTo[i], segLerp);
            Span(_segments[i].Rect, _segFrom[i], _segTo[i]);
        }
    }

    private void ApplyThumb(float t)
    {
        _track.color = Color.Lerp(Theme.Recess, Theme.Accent, t);
        _thumbFace.color = Color.Lerp(Theme.Face, Theme.Text, t);
        _thumb.anchorMin = _thumb.anchorMax = _thumb.pivot = new Vector2(t, .5f);
        _thumb.anchoredPosition = new Vector2(Mathf.Lerp(6f, -6f, t), 0f);
    }

    private static string Mono(string text) => $"<mspace=0.56em>{text}</mspace>";

    private static void Span(RectTransform rect, float from, float to)
    {
        rect.anchorMin = new Vector2(from, 0); rect.anchorMax = new Vector2(to, 1);
        rect.offsetMin = Vector2.zero; rect.offsetMax = new Vector2(-4, 0);
    }

    private static void RefreshRow(Row row, CountryGovernmentDraft draft, int id, string effect)
    {
        var facility = row.Facility;
        int amount = draft.Funding(id), maximum = draft.MaximumFunding(id), basis = draft.FundingBasis;
        string muted = ColorUtility.ToHtmlStringRGB(Theme.Muted);
        row.Title.text = $"{facility.Name}<size=28><color=#{muted}>  {effect}</color></size>";
        bool locked = !(basis > 0 && (maximum > facility.Minimum || amount > facility.Minimum));
        row.Minimum.text = locked
            ? $"最低 {CountryResourceDisplay.Format(facility.Minimum)} (固定)"
            : $"最低 {CountryResourceDisplay.Format(facility.Minimum)}";
        row.Amount.text = Mono(CountryResourceDisplay.Format(amount));
        row.Amount.color = amount < facility.Minimum ? Kit.Loss : Theme.Text;
        float left = -24 - row.Amount.GetPreferredValues(row.Amount.text).x - 12;
        Kit.Place(row.Coin, Vector2.one, new Vector2(left, -32), row.Coin.sizeDelta);
        row.Bonus.text = amount > facility.Minimum ? Mono(Kit.Signed(amount - facility.Minimum)) : "";
        Kit.Place(row.Bonus.rectTransform, Vector2.one, new Vector2(left - 64, -16), row.Bonus.rectTransform.sizeDelta);
        float bonus = row.Bonus.text.Length > 0 ? row.Bonus.GetPreferredValues(row.Bonus.text).x + 24 : 0;
        row.Title.rectTransform.offsetMax = new Vector2(left - 64 - bonus - 24, row.Title.rectTransform.offsetMax.y);
        row.DisplayedAmount = amount;
        row.Slider.maxValue = Mathf.Max(0, basis);
        row.Slider.SetValueWithoutNotify(amount);
        row.Scale.SetRange(facility.Minimum, maximum);
        row.Slider.interactable = !locked;
        row.Lock.enabled = locked;
    }

    private TextMeshProUGUI Text(RectTransform root, string name, float size, Color color, float top, float height, bool bold = false, TextAlignmentOptions alignment = Center.MidlineLeft)
    {
        var label = _kit.Label(root, name, size, color, alignment, bold);
        var rect = label.rectTransform;
        rect.anchorMin = new Vector2(0, 1); rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, 1);
        rect.offsetMin = new Vector2(0, -top - height); rect.offsetMax = new Vector2(0, -top);
        return label;
    }
}
