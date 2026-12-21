using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = CountryUiKit;
using Theme = CountryGovernmentTheme;
using Center = TMPro.TextAlignmentOptions;

public sealed class CountryConstructionView : MonoBehaviour
{
    private const float ListWidth = 580, Gap = 40, BannerHeight = 80, ModeHeight = 96, HeadHeight = BannerHeight + 24 + ModeHeight + 16, RowHeight = 136, RowIcon = 100,
        HeroIcon = 116, TextLeft = HeroIcon + 24, LevelTop = 128, CostTop = 236, CostRowHeight = 84, EffectTop = 436, EffectHeight = 84;
    private const float InfoSplit = 0.46f, StageGap = 24f;

    public struct Change { public string Label, Before, After; }

    private sealed class Row
    {
        public GameObject Root;
        public CountrySlantGraphic Face;
        public Image Marker, Planned;
        public TextMeshProUGUI Level;
    }

    private sealed class Order
    {
        public Button Root;
        public TextMeshProUGUI Label;
        public Image Line;
    }

    private Kit _kit;
    private Func<string, Sprite> _icon;
    private Row[] _rows;
    private Order[] _orders;
    private TextMeshProUGUI _noPlan;
    private TextMeshProUGUI _title, _name, _level, _empty, _role, _previewBadge;
    private TextMeshProUGUI[] _costs;
    private TextMeshProUGUI[] _changeLabels, _changeValues;
    private Image _hero, _heroPlanned;
    private GameObject _detail, _previewStage, _previewBadgeRoot;
    private CountryBuildingPreview _preview;
    private Texture2D _backdropTexture;

    public ScrollRect Scroll { get; private set; }
    public RectTransform ModeSlot { get; private set; }
    public RectTransform Plan { get; private set; }

    public void Build(Kit kit, CountryGovernmentData data, RectTransform footer, Func<string, Sprite> icon, Sprite[] resources, Sprite hammer, Action<int> select, Action<int> openOrder)
    {
        _kit = kit; _icon = icon;
        var root = (RectTransform)transform;
        var list = Kit.Node("List", root);
        list.anchorMin = Vector2.zero; list.anchorMax = new Vector2(0, 1); list.pivot = new Vector2(0, .5f);
        list.offsetMin = Vector2.zero; list.offsetMax = new Vector2(ListWidth, 0);
        var banner = Kit.Slant(list, "Banner", Theme.Panel, 28, 0);
        Kit.Place(banner.rectTransform, new Vector2(0, 1), Vector2.zero, new Vector2(ListWidth, BannerHeight));
        _title = kit.Label(banner.transform, "Title", 36, Theme.Text, Center.MidlineLeft, true);
        Kit.Fill(_title.rectTransform, 24, 0, 0, 0);

        ModeSlot = Kit.Place(Kit.Node("Modes", list), new Vector2(0, 1), new Vector2(0, -(BannerHeight + 24)), new Vector2(ListWidth, ModeHeight));
        Scroll = kit.Scroll(list, "Facilities", out var content);
        Kit.Fill((RectTransform)Scroll.transform, 0, 0, 0, HeadHeight);
        _rows = new Row[data.Facilities.Length];
        for (int i = 0; i < _rows.Length; i++)
        {
            int id = i;
            _rows[i] = BuildRow(content, data.Facilities[i].Name, hammer, () => select(id));
        }

        var detail = Kit.Fill(Kit.Node("Detail", root), ListWidth + Gap, 0, 0, 0);
        _detail = detail.gameObject;
        BuildDetail(detail, resources, hammer);
        _empty = kit.Label(root, "Empty", 40, Theme.Muted, Center.Center);
        Kit.Fill(_empty.rectTransform, ListWidth + Gap, 0, 0, 0);
        BuildPlan(footer, data, hammer, openOrder);
    }

    private void OnEnable() { if (Plan != null) Plan.gameObject.SetActive(true); }
    private void OnDisable() { if (Plan != null) Plan.gameObject.SetActive(false); }

    private void BuildPlan(RectTransform footer, CountryGovernmentData data, Sprite hammer, Action<int> open)
    {
        Plan = Theme.FooterStrip(_kit, footer, "ConstructionPlan");
        Icon(Kit.Place(Kit.Node("Hammer", Plan), new Vector2(0, .5f), new Vector2(20, 0), new Vector2(56, 56)), hammer, 48);
        var items = Kit.Fill(Kit.Node("Orders", Plan), 88, 0, 16, 0);
        var layout = items.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 8; layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = false; layout.childForceExpandHeight = true;
        _noPlan = _kit.Label(Plan, "None", 28, Kit.Faint);
        Kit.Fill(_noPlan.rectTransform, 96, 0, 16, 0);
        _noPlan.text = "建設の計画はまだない";
        _orders = new Order[data.Facilities.Length];
        for (int i = 0; i < _orders.Length; i++)
        {
            int id = i;
            string name = data.Facilities[i].Name;
            var button = _kit.Button(items, name, Color.clear, 0);
            button.gameObject.AddComponent<LayoutElement>().preferredWidth = 176;
            button.onClick.AddListener(() => open(id));
            Icon(Kit.Place(Kit.Node("Symbol", button.transform), new Vector2(0, .5f), new Vector2(8, 0), new Vector2(56, 56)), _icon(name), 52);
            var label = _kit.Label(button.transform, "Level", 30, Theme.Text, Center.MidlineLeft, true);
            Kit.Fill(label.rectTransform, 76, 0, 4, 0);
            var line = Kit.Node("Selected", button.transform).gameObject.AddComponent<Image>();
            line.color = Theme.Accent; line.raycastTarget = false;
            line.rectTransform.anchorMin = new Vector2(0, 0); line.rectTransform.anchorMax = new Vector2(1, 0);
            line.rectTransform.offsetMin = new Vector2(8, 6); line.rectTransform.offsetMax = new Vector2(-8, 10);
            _orders[i] = new Order { Root = button, Label = label, Line = line };
        }
        Plan.gameObject.SetActive(isActiveAndEnabled);
    }

    private Row BuildRow(RectTransform content, string name, Sprite hammer, Action select)
    {
        var root = Kit.Node(name, content);
        root.sizeDelta = new Vector2(0, RowHeight);
        var row = new Row { Root = root.gameObject };
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        row.Face = Kit.Slant(root, "Face", Theme.Selected, 24, .2f);
        Kit.Fill(row.Face.rectTransform, 0, 8, 0, 8);
        row.Face.raycastTarget = false;
        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = hit;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => select());
        var motion = root.gameObject.AddComponent<UiButtonMotion>();
        motion.Configure(transparentTarget: true, soundOverride: UiSoundKind.Click);

        row.Marker = Kit.Node("Marker", root).gameObject.AddComponent<Image>();
        row.Marker.color = Theme.Accent; row.Marker.raycastTarget = false;
        row.Marker.rectTransform.anchorMin = Vector2.zero; row.Marker.rectTransform.anchorMax = new Vector2(0, 1);
        row.Marker.rectTransform.pivot = new Vector2(0, .5f);
        row.Marker.rectTransform.offsetMin = new Vector2(0, 16); row.Marker.rectTransform.offsetMax = new Vector2(8, -16);

        Icon(Kit.Place(Kit.Node("Symbol", root), new Vector2(0, .5f), new Vector2(24, 0), new Vector2(112, 112)), _icon(name), RowIcon);
        var label = _kit.Label(root, "Name", 36, Theme.Text, Center.MidlineLeft, true);
        Kit.Fill(label.rectTransform, 152, 0, 120, 0);
        label.text = name;
        row.Level = _kit.Label(root, "Level", 30, Theme.Muted, Center.MidlineRight);
        Kit.Fill(row.Level.rectTransform, 0, 0, 24, 0);
        row.Planned = Icon(Kit.Place(Kit.Node("Planned", root), new Vector2(1, .5f), new Vector2(-24, 0), new Vector2(64, 64)), hammer, 60);
        row.Planned.rectTransform.anchorMin = row.Planned.rectTransform.anchorMax = row.Planned.rectTransform.pivot = new Vector2(1, .5f);
        row.Planned.rectTransform.anchoredPosition = new Vector2(-24, 0);

        var divider = Kit.Node("Divider", root).gameObject.AddComponent<Image>();
        divider.color = Theme.Line; divider.raycastTarget = false;
        divider.rectTransform.anchorMin = Vector2.zero; divider.rectTransform.anchorMax = new Vector2(1, 0);
        divider.rectTransform.offsetMin = Vector2.zero; divider.rectTransform.offsetMax = new Vector2(0, 2);
        return row;
    }

    private void BuildDetail(RectTransform root, Sprite[] resources, Sprite hammer)
    {
        var info = Kit.Node("Info", root);
        info.anchorMin = Vector2.zero; info.anchorMax = new Vector2(InfoSplit, 1);
        info.offsetMin = Vector2.zero; info.offsetMax = new Vector2(-StageGap * 0.5f, 0);

        _hero = Icon(Kit.Place(Kit.Node("Symbol", info), new Vector2(0, 1), new Vector2(0, -4), new Vector2(HeroIcon + 8, HeroIcon + 8)), null, HeroIcon);
        var ribbon = Kit.Slant(info, "Ribbon", Theme.Panel, 24, 0);
        ribbon.rectTransform.anchorMin = new Vector2(0, 1); ribbon.rectTransform.anchorMax = Vector2.one; ribbon.rectTransform.pivot = new Vector2(.5f, 1);
        ribbon.rectTransform.offsetMin = new Vector2(TextLeft - 12, -104); ribbon.rectTransform.offsetMax = new Vector2(0, -16);
        _name = _kit.Label(ribbon.transform, "Name", 44, Theme.Text, Center.MidlineLeft, true);
        _name.enableAutoSizing = true; _name.fontSizeMin = 28; _name.fontSizeMax = 44;
        _name.overflowMode = TextOverflowModes.Ellipsis;
        Kit.Fill(_name.rectTransform, 28, 0, 92, 0);
        _heroPlanned = Icon(Kit.Place(Kit.Node("Planned", ribbon.transform), new Vector2(1, .5f), new Vector2(-16, 0), new Vector2(60, 60)), hammer, 56);
        _heroPlanned.rectTransform.anchorMin = _heroPlanned.rectTransform.anchorMax = _heroPlanned.rectTransform.pivot = new Vector2(1, .5f);
        _heroPlanned.rectTransform.anchoredPosition = new Vector2(-16, 0);

        _level = Text(info, "Level", 54, Theme.AccentText, LevelTop, 78, 4, true);
        _level.enableAutoSizing = true; _level.fontSizeMin = 28; _level.fontSizeMax = 54;
        _level.overflowMode = TextOverflowModes.Ellipsis;

        Rule(info, CostTop - 18);
        _costs = new TextMeshProUGUI[4];
        for (int i = 0; i < _costs.Length; i++)
        {
            int col = i % 2, row = i / 2;
            float top = CostTop + row * CostRowHeight;
            var cell = Kit.Node("Cost" + i, info);
            cell.anchorMin = new Vector2(col * 0.5f, 1); cell.anchorMax = new Vector2((col + 1) * 0.5f, 1); cell.pivot = new Vector2(.5f, 1);
            cell.offsetMin = new Vector2(col == 0 ? 4 : 8, -top - CostRowHeight);
            cell.offsetMax = new Vector2(col == 0 ? -8 : 0, -top);
            var mark = Kit.Place(Kit.Node("Icon", cell), new Vector2(0, .5f), new Vector2(0, 0), new Vector2(56, 56));
            if (i < 3) Icon(mark, resources[i], 52);
            else
            {
                var clock = mark.gameObject.AddComponent<CountryFacilitySymbol>();
                clock.raycastTarget = false; clock.SetFacility("工期"); clock.color = Theme.Accent;
            }
            _costs[i] = _kit.Label(cell, "Value", 40, Theme.Text, Center.MidlineLeft, true);
            Kit.Fill(_costs[i].rectTransform, 68, 0, 4, 0);
            _costs[i].enableAutoSizing = true; _costs[i].fontSizeMin = 22; _costs[i].fontSizeMax = 40;
            _costs[i].overflowMode = TextOverflowModes.Ellipsis;
        }

        Rule(info, EffectTop - 18);
        _changeLabels = new TextMeshProUGUI[2]; _changeValues = new TextMeshProUGUI[2];
        for (int i = 0; i < _changeLabels.Length; i++)
        {
            float top = EffectTop + i * EffectHeight;
            _changeLabels[i] = Text(info, "Change" + i, 30, Theme.Muted, top, EffectHeight, 4);
            _changeLabels[i].rectTransform.offsetMax = new Vector2(-230, -top);
            _changeValues[i] = Text(info, "Value" + i, 48, Kit.Gain, top, EffectHeight, 220, true);
            _changeValues[i].alignment = Center.MidlineRight;
            _changeValues[i].rectTransform.offsetMax = new Vector2(-8, -top);
        }
        _role = Text(info, "Role", 30, Theme.Text, EffectTop + 8, 220, 4);
        _role.textWrappingMode = TextWrappingModes.Normal;
        _role.alignment = Center.TopLeft;

        BuildPreviewStage(root);
    }

    private void BuildPreviewStage(RectTransform root)
    {
        var stage = Kit.Node("PreviewStage", root);
        stage.anchorMin = new Vector2(InfoSplit, 0); stage.anchorMax = Vector2.one;
        stage.offsetMin = new Vector2(StageGap * 0.5f, 8); stage.offsetMax = new Vector2(0, -12);
        _previewStage = stage.gameObject;

        var border = _kit.Box(stage, "Border", Theme.Line, 22);
        Kit.Fill(border.rectTransform);
        border.raycastTarget = false;

        var inner = _kit.Box(stage, "Frame", Theme.Recess, 20);
        Kit.Fill(inner.rectTransform, 2, 2, 2, 2);
        inner.raycastTarget = false;
        inner.gameObject.AddComponent<Mask>().showMaskGraphic = true;

        var backdrop = Kit.Node("Backdrop", inner.transform).gameObject.AddComponent<RawImage>();
        Kit.Fill(backdrop.rectTransform);
        _backdropTexture = CreateBackdropTexture();
        backdrop.texture = _backdropTexture;
        backdrop.raycastTarget = false;

        var accent = Kit.Node("TopAccent", inner.transform).gameObject.AddComponent<Image>();
        accent.color = new Color(Theme.Accent.r, Theme.Accent.g, Theme.Accent.b, 0.72f);
        accent.raycastTarget = false;
        accent.rectTransform.anchorMin = new Vector2(0.32f, 1); accent.rectTransform.anchorMax = new Vector2(0.68f, 1);
        accent.rectTransform.offsetMin = new Vector2(0, -3); accent.rectTransform.offsetMax = Vector2.zero;

        var viewRect = Kit.Fill(Kit.Node("ModelView", inner.transform), 4, 4, 4, 4);
        var raw = viewRect.gameObject.AddComponent<RawImage>();
        raw.color = Color.white;
        raw.raycastTarget = true;
        _preview = viewRect.gameObject.AddComponent<CountryBuildingPreview>();

        var badge = _kit.Box(inner.transform, "LevelBadge", new Color(Theme.Bar.r, Theme.Bar.g, Theme.Bar.b, 0.84f), 14);
        Kit.Place(badge.rectTransform, new Vector2(0, 1), new Vector2(20, -20), new Vector2(180, 44));
        badge.raycastTarget = false;
        _previewBadgeRoot = badge.gameObject;
        _previewBadge = _kit.Label(badge.transform, "Text", 24, Theme.AccentText, Center.Center, true);
        Kit.Fill(_previewBadge.rectTransform, 12, 0, 12, 0);

        var hintBg = _kit.Box(inner.transform, "RotateHint", new Color(Theme.Bar.r, Theme.Bar.g, Theme.Bar.b, 0.62f), 14);
        var hint = Kit.Place(hintBg.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(264, 40));
        hintBg.raycastTarget = false;
        var hintText = _kit.Label(hint, "Text", 22, Theme.Muted, Center.Center);
        Kit.Fill(hintText.rectTransform, 34, 0, 34, 0);
        hintText.text = "ドラッグで回転";
        AddChevron(hint, "LeftChevron", new Vector2(0, 0.5f), new Vector2(18, 0), 90f);
        AddChevron(hint, "RightChevron", new Vector2(1, 0.5f), new Vector2(-18, 0), -90f);
    }

    private static void AddChevron(RectTransform parent, string name, Vector2 anchor, Vector2 position, float angle)
    {
        var node = Kit.Place(Kit.Node(name, parent), anchor, position, new Vector2(14, 10));
        node.localEulerAngles = new Vector3(0, 0, angle);
        var glyph = node.gameObject.AddComponent<UiOrnamentGraphic>();
        glyph.Configure(UiOrnamentGraphic.OrnamentShape.Chevron);
        glyph.color = new Color(Theme.Accent.r, Theme.Accent.g, Theme.Accent.b, 0.85f);
        glyph.raycastTarget = false;
    }

    private static Texture2D CreateBackdropTexture()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.DontSave,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var edge = new Color32(43, 52, 65, 255);
        var glow = new Color32(94, 112, 134, 255);
        var warm = new Color32(126, 114, 92, 255);
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = y / (float)(size - 1);
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)(size - 1);
                float dx = (u - 0.5f) * 1.9f;
                float dy = (v - 0.44f) * 1.75f;
                float radial = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                radial = radial * radial * (3f - 2f * radial);
                float ground = Mathf.Clamp01(1f - Mathf.Abs(v - 0.24f) / 0.28f) * Mathf.Clamp01(1f - Mathf.Abs(u - 0.5f) / 0.48f);
                var c = Color.Lerp(edge, glow, radial * 0.85f);
                c = Color.Lerp(c, warm, ground * 0.22f);
                c.a = 1f;
                pixels[y * size + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private void OnDestroy()
    {
        if (_backdropTexture == null) return;
        if (Application.isPlaying) Destroy(_backdropTexture);
        else DestroyImmediate(_backdropTexture);
    }

    private void Rule(RectTransform root, float top)
    {
        var rule = Kit.Node("Rule", root).gameObject.AddComponent<Image>();
        rule.color = Theme.Line; rule.raycastTarget = false;
        rule.rectTransform.anchorMin = new Vector2(0, 1); rule.rectTransform.anchorMax = Vector2.one; rule.rectTransform.pivot = new Vector2(.5f, 1);
        rule.rectTransform.offsetMin = new Vector2(0, -top - 2); rule.rectTransform.offsetMax = new Vector2(0, -top);
    }

    private TextMeshProUGUI Text(RectTransform root, string name, float size, Color color, float top, float height, float left, bool bold = false)
    {
        var label = _kit.Label(root, name, size, color, Center.MidlineLeft, bold);
        var rect = label.rectTransform;
        rect.anchorMin = new Vector2(0, 1); rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, 1);
        rect.offsetMin = new Vector2(left, -top - height); rect.offsetMax = new Vector2(0, -top);
        return label;
    }

    private static Image Icon(RectTransform parent, Sprite sprite, float size)
    {
        var image = Kit.Place(Kit.Node("Icon", parent), new Vector2(.5f, .5f), Vector2.zero, Vector2.one * size).gameObject.AddComponent<Image>();
        image.preserveAspect = true; image.raycastTarget = false;
        SetIcon(image, sprite, size);
        return image;
    }

    private static void SetIcon(Image image, Sprite sprite, float size)
    {
        image.sprite = sprite;
        if (sprite == null) return;
        var rect = sprite.rect.size;
        image.rectTransform.sizeDelta = rect * Mathf.Min(size / Mathf.Sqrt(rect.x * rect.y), size * 1.12f / Mathf.Max(rect.x, rect.y));
    }

    public void Refresh(CountryGovernmentDraft draft, CountryGovernmentData data, string title, bool upgrade, int selected, int finishMonth, Change[] changes, string role)
    {
        _title.text = title;
        for (int i = 0; i < _rows.Length; i++)
        {
            var row = _rows[i];
            bool visible = draft.IsCandidate(i, upgrade), planned = draft.IsOrdered(i), current = i == selected;
            row.Root.SetActive(visible);
            row.Face.enabled = current;
            row.Marker.enabled = current;
            row.Planned.enabled = planned;
            row.Level.text = planned || !upgrade ? "" : $"Lv.{draft.Level(i)}";
            var order = _orders[i];
            order.Root.gameObject.SetActive(planned);
            int built = draft.Level(i);
            order.Root.interactable = draft.IsCandidate(i, built > 0);
            order.Label.text = built > 0 ? $"Lv.{built + 1}" : "新築";
            order.Label.color = current ? Theme.AccentText : Theme.Text;
            order.Line.enabled = current;
        }
        _noPlan.gameObject.SetActive(draft.OrderCount == 0);
        _detail.SetActive(selected >= 0);
        _empty.gameObject.SetActive(selected < 0);
        _empty.text = upgrade ? "強化できる施設はない" : "新築できる施設はない";
        if (selected < 0)
        {
            _preview?.Show(null);
            return;
        }

        var facility = data.Facilities[selected];
        bool ordered = draft.IsOrdered(selected);
        var cost = draft.Cost(selected, upgrade);
        SetIcon(_hero, _icon(facility.Name), HeroIcon);
        _name.text = facility.Name;
        _heroPlanned.enabled = ordered;
        string muted = ColorUtility.ToHtmlStringRGBA(Kit.Faint);
        int level = draft.Level(selected);
        int targetLevel = upgrade ? Math.Min(5, level + 1) : 1;
        string finish = $"<size=28><color=#{muted}>   {finishMonth}月完成</color></size>";
        _level.text = (upgrade ? $"<size=34><color=#{muted}>Lv.{level}  →  </color></size>Lv.{targetLevel}" : "Lv.1") + finish;

        Cost(_costs[0], cost.Money, draft.TreasuryForecast, ordered, muted);
        Cost(_costs[1], cost.Wood, draft.WoodForecast, ordered, muted);
        Cost(_costs[2], cost.Ore, draft.OreForecast, ordered, muted);
        _costs[3].text = $"{cost.Months}か月";

        int count = changes?.Length ?? 0;
        for (int i = 0; i < _changeLabels.Length; i++)
        {
            bool shown = i < count;
            _changeLabels[i].gameObject.SetActive(shown);
            _changeValues[i].gameObject.SetActive(shown);
            if (!shown) continue;
            _changeLabels[i].text = changes[i].Label;
            _changeValues[i].text = $"<size=34><color=#{muted}>{changes[i].Before}  →  </color></size>{changes[i].After}";
        }
        _role.gameObject.SetActive(count == 0);
        _role.text = role;

        var previewPrefab = facility.PreviewPrefabFor(targetLevel);
        bool hasPreview = previewPrefab != null;
        _previewStage.SetActive(hasPreview);
        bool multiLevel = facility.PreviewPrefabs != null && facility.PreviewPrefabs.Length > 1;
        _previewBadgeRoot.SetActive(hasPreview && multiLevel);
        if (hasPreview && multiLevel) _previewBadge.text = $"Lv.{targetLevel} 外観";
        _preview.Show(previewPrefab, resetAngle: _preview.CurrentPrefab != previewPrefab);
    }

    public string Role => _role.gameObject.activeSelf ? _role.text : "";

    private static void Cost(TextMeshProUGUI label, int cost, int forecast, bool ordered, string muted)
    {
        int owned = ordered ? forecast + cost : forecast;
        label.text = $"{CountryResourceDisplay.Format(cost)}<size=60%><color=#{muted}> / {CountryResourceDisplay.Format(owned)}</color></size>";
        label.color = !ordered && cost > forecast ? Kit.Loss : Theme.Text;
    }
}
