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
        HeroIcon = 200, TextLeft = HeroIcon + 64, CostTop = 272, EffectTop = 440, EffectHeight = 96;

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
    private TextMeshProUGUI _title, _name, _level, _empty, _role;
    private TextMeshProUGUI[] _costs;
    private TextMeshProUGUI[] _changeLabels, _changeValues;
    private Image _hero, _heroPlanned;
    private GameObject _detail;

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
        _hero = Icon(Kit.Place(Kit.Node("Symbol", root), new Vector2(0, 1), new Vector2(8, -8), new Vector2(HeroIcon + 16, HeroIcon + 16)), null, HeroIcon);
        var ribbon = Kit.Slant(root, "Ribbon", Theme.Panel, 28, 0);
        ribbon.rectTransform.anchorMin = new Vector2(0, 1); ribbon.rectTransform.anchorMax = Vector2.one; ribbon.rectTransform.pivot = new Vector2(.5f, 1);
        ribbon.rectTransform.offsetMin = new Vector2(TextLeft - 32, -104); ribbon.rectTransform.offsetMax = new Vector2(0, -16);
        _name = _kit.Label(ribbon.transform, "Name", 52, Theme.Text, Center.MidlineLeft, true);
        Kit.Fill(_name.rectTransform, 32, 0, 120, 0);
        _heroPlanned = Icon(Kit.Place(Kit.Node("Planned", ribbon.transform), new Vector2(1, .5f), new Vector2(-24, 0), new Vector2(72, 72)), hammer, 68);
        _heroPlanned.rectTransform.anchorMin = _heroPlanned.rectTransform.anchorMax = _heroPlanned.rectTransform.pivot = new Vector2(1, .5f);
        _heroPlanned.rectTransform.anchoredPosition = new Vector2(-24, 0);
        _level = Text(root, "Level", 64, Theme.AccentText, 120, 104, TextLeft, true);

        Rule(root, CostTop - 24);
        _costs = new TextMeshProUGUI[4];
        for (int i = 0; i < _costs.Length; i++)
        {
            var cell = Kit.Node("Cost" + i, root);
            cell.anchorMin = new Vector2(i / 4f, 1); cell.anchorMax = new Vector2((i + 1) / 4f, 1); cell.pivot = new Vector2(.5f, 1);
            cell.offsetMin = new Vector2(0, -CostTop - 120); cell.offsetMax = new Vector2(0, -CostTop);
            var mark = Kit.Place(Kit.Node("Icon", cell), new Vector2(0, .5f), new Vector2(8, 0), new Vector2(72, 72));
            if (i < 3) Icon(mark, resources[i], 68);
            else
            {
                var clock = mark.gameObject.AddComponent<CountryFacilitySymbol>();
                clock.raycastTarget = false; clock.SetFacility("工期"); clock.color = Theme.Accent;
            }
            _costs[i] = _kit.Label(cell, "Value", 52, Theme.Text, Center.MidlineLeft, true);
            Kit.Fill(_costs[i].rectTransform, 96, 0, 0, 0);
        }
        Rule(root, EffectTop - 24);
        _changeLabels = new TextMeshProUGUI[2]; _changeValues = new TextMeshProUGUI[2];
        for (int i = 0; i < _changeLabels.Length; i++)
        {
            float top = EffectTop + i * EffectHeight;
            _changeLabels[i] = Text(root, "Change" + i, 32, Theme.Muted, top, EffectHeight, 8);
            _changeValues[i] = Text(root, "Value" + i, 56, Kit.Gain, top, EffectHeight, 420, true);
        }
        _role = Text(root, "Role", 34, Theme.Text, EffectTop, EffectHeight * 2, 8);
        _role.textWrappingMode = TextWrappingModes.Normal;
        _role.alignment = Center.TopLeft;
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
        if (selected < 0) return;

        var facility = data.Facilities[selected];
        bool ordered = draft.IsOrdered(selected);
        var cost = draft.Cost(selected, upgrade);
        SetIcon(_hero, _icon(facility.Name), HeroIcon);
        _name.text = facility.Name;
        _heroPlanned.enabled = ordered;
        string muted = ColorUtility.ToHtmlStringRGBA(Kit.Faint);
        int level = draft.Level(selected);
        string finish = $"<size=32><color=#{muted}>    {finishMonth}月完成</color></size>";
        _level.text = (upgrade ? $"<size=40><color=#{muted}>Lv.{level}  →  </color></size>Lv.{level + 1}" : "Lv.1") + finish;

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
            _changeValues[i].text = $"<size=40><color=#{muted}>{changes[i].Before}  →  </color></size>{changes[i].After}";
        }
        _role.gameObject.SetActive(count == 0);
        _role.text = role;
    }

    public string Role => _role.gameObject.activeSelf ? _role.text : "";

    private static void Cost(TextMeshProUGUI label, int cost, int forecast, bool ordered, string muted)
    {
        int owned = ordered ? forecast + cost : forecast;
        label.text = $"{CountryResourceDisplay.Format(cost)}<size=28><color=#{muted}> / {CountryResourceDisplay.Format(owned)}</color></size>";
        label.color = !ordered && cost > forecast ? Kit.Loss : Theme.Text;
    }
}
