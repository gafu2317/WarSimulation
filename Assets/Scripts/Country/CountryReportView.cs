using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = CountryUiKit;
using Theme = CountryGovernmentTheme;
using Align = TMPro.TextAlignmentOptions;

public sealed class CountryReportView : MonoBehaviour
{
    private const float Margin = 88, HeadHeight = 176, ColumnSplit = .4f, RowHeight = 76, EntryHeight = 112;
    private static readonly Color Ink = new Color32(47, 35, 24, 255), Muted = new Color32(107, 87, 64, 255),
        Rule = new Color32(154, 134, 102, 255), Border = new Color32(138, 114, 82, 255),
        PaperWash = new Color32(246, 238, 218, 255),
        Positive = new Color32(46, 94, 58, 255), Danger = new Color32(142, 50, 42, 255),
        Facility = new Color32(126, 82, 34, 255), Forge = new Color32(62, 78, 98, 255);

    public readonly struct Entry
    {
        public readonly string Tag, Title, Detail;
        public readonly Color Color;
        public readonly Action Open;
        public Entry(string tag, Color color, string title, string detail, Action open = null)
        { Tag = tag; Color = color; Title = title; Detail = detail; Open = open; }
    }

    private Kit _kit;
    private TextMeshProUGUI _date, _receipt, _count, _empty;
    private (TextMeshProUGUI Gain, TextMeshProUGUI Stock)[] _rows;
    private RectTransform _entries;
    private ScrollRect _scroll;

    public void Build(Kit kit, Texture2D paper, IReadOnlyList<Sprite> resources, Sprite seal = null)
    {
        _kit = kit;
        var sheet = Kit.Fill(Kit.Node("Sheet", transform), 40, 0, 40, 0);
        var surface = sheet.gameObject.AddComponent<CountryReportPaper>();
        surface.raycastTarget = false; surface.Configure(paper, 0);
        var frame = Kit.Fill(Kit.Node("Frame", sheet)).gameObject.AddComponent<CountryReportFrame>();
        frame.color = Border; frame.raycastTarget = false;

        _date = Text(sheet, "Date", 28, Muted);
        Kit.Place(_date.rectTransform, new Vector2(0, 1), new Vector2(Margin, -34), new Vector2(900, 40));
        var title = Text(sheet, "Title", 62, Ink, Align.MidlineLeft, true);
        Kit.Place(title.rectTransform, new Vector2(0, 1), new Vector2(Margin, -74), new Vector2(900, 88));
        title.text = "月次報告書"; title.characterSpacing = 22;
        BuildSeal(sheet, seal);
        Line(sheet, -HeadHeight, 3, Margin, Border); Line(sheet, -HeadHeight - 8, 1.2f, Margin, Border);
        Ornament(sheet, new Vector2(ColumnSplit, 1), new Vector2(14, -HeadHeight - 4), 10, Border);

        var left = Column(sheet, "Income", 0, ColumnSplit, Margin, 36);
        Heading(left, "一　収入", out _receipt);
        var captions = TopRow(left, "Captions", -72, 36);
        Cell(captions, "Gain", "受取額", 24, Muted, .3f, .66f);
        Cell(captions, "Stock", "現在の残高", 24, Muted, .66f, 1);
        string[] names = { "税収", "木材", "鉱石" };
        _rows = new (TextMeshProUGUI, TextMeshProUGUI)[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            var row = TopRow(left, names[i], -112 - i * RowHeight, RowHeight);
            var icon = Kit.Place(Kit.Node("Icon", row), new Vector2(0, .5f), new Vector2(0, 0), new Vector2(52, 52)).gameObject.AddComponent<Image>();
            icon.sprite = i < resources.Count ? resources[i] : null; icon.preserveAspect = true; icon.raycastTarget = false;
            var name = Text(row, "Name", 32, Ink);
            Kit.Fill(name.rectTransform, 68, 0, 0, 0); name.text = names[i];
            _rows[i] = (Cell(row, "Gain", "", 36, Positive, .3f, .66f, true), Cell(row, "Stock", "", 32, Ink, .66f, 1));
            Line(row, -RowHeight, 1, 0);
        }

        Divider(sheet);
        var right = Column(sheet, "Events", ColumnSplit, 1, 56, Margin);
        Heading(right, "二　今月の出来事", out _count);
        _scroll = kit.Scroll(right, "Entries", out _entries);
        Kit.Fill((RectTransform)_scroll.transform, 0, 64, 0, 68);
        var bar = _scroll.verticalScrollbar;
        ((RectTransform)bar.transform).sizeDelta = new Vector2(10, 0);
        _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        _scroll.verticalScrollbarSpacing = 12;
        bar.transform.Find("Track").GetComponent<Image>().color = new Color(Rule.r, Rule.g, Rule.b, .22f);
        bar.targetGraphic.color = new Color(Muted.r, Muted.g, Muted.b, .65f);
        UiScrollEdgeFade.Attach(_scroll, PaperWash);
        _empty = Text(right, "Empty", 30, Muted, Align.Center);
        Kit.Fill(_empty.rectTransform, 0, 64, 0, 68); _empty.text = "特記事項なし";

        var end = Text(sheet, "End", 30, Ink, Align.MidlineRight);
        Kit.Place(end.rectTransform, new Vector2(1, 0), new Vector2(-Margin, 34), new Vector2(200, 44));
        end.text = "以上";
    }

    public void Refresh(CountryDate today, CountryIncomeReceipt receipt, int treasury, int wood, int ore, IReadOnlyList<Entry> entries)
    {
        _date.text = $"第{today.MonthIndex / 12 + 1}年　{today}";
        _receipt.text = receipt.Recorded ? $"{receipt.Month}月分を受領" : "受領した収入はない";
        int[] gains = { receipt.Tax, receipt.Wood, receipt.Ore }, stocks = { treasury, wood, ore };
        for (int i = 0; i < _rows.Length; i++)
        {
            _rows[i].Gain.text = receipt.Recorded ? $"+{CountryResourceDisplay.Format(gains[i])}" : "—";
            _rows[i].Stock.text = CountryResourceDisplay.Format(stocks[i]);
        }

        for (int i = _entries.childCount - 1; i >= 0; i--) Destroy(_entries.GetChild(i).gameObject);
        foreach (var entry in entries) BuildEntry(entry);
        _count.text = entries.Count > 0 ? $"{entries.Count}件" : string.Empty;
        _empty.gameObject.SetActive(entries.Count == 0);
        _scroll.verticalNormalizedPosition = 1;
    }

    public static Entry Classify(string report)
    {
        int split = report.IndexOf('　');
        if (split > 0) return new Entry("鍛冶", Forge, report[..split], report[(split + 1)..]);
        if (report.Contains("見送") || report.Contains("できなかった")) return new Entry("見送", Danger, report, string.Empty);
        return new Entry("施設", Facility, report, string.Empty);
    }

    public static Entry Expedition(CountryExpeditionState state, CountryExpeditionTrip trip, Action open)
    {
        bool won = trip.Won == true;
        return new Entry("遠征", won ? Positive : Danger, $"{state.Data.Regions[trip.Target].Name}の遠征から帰還",
            $"{(won ? "勝利・領地を獲得" : "敗北")}　{trip.Members.Count}人　{trip.Return}に帰還", open);
    }

    public static IReadOnlyList<Entry> Entries(CountryExpeditionState state, IEnumerable<string> reports, int month, Func<CountryExpeditionTrip, Action> open) =>
        state.Returned.Where(trip => trip.ReportMonth == month).Select(trip => Expedition(state, trip, open(trip)))
            .Concat(reports.Select(Classify)).ToArray();

    private void BuildEntry(Entry entry)
    {
        var row = Kit.Node("Entry", _entries);
        row.sizeDelta = new Vector2(0, EntryHeight);
        if (entry.Open != null)
        {
            var hit = row.gameObject.AddComponent<Image>();
            hit.color = Color.white;
            var button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = Color.clear;
            colors.highlightedColor = new Color(.38f, .32f, .24f, .1f);
            colors.pressedColor = new Color(.38f, .32f, .24f, .2f);
            button.colors = colors;
            button.onClick.AddListener(() => entry.Open());
            var motion = row.gameObject.AddComponent<UiButtonMotion>();
            motion.Configure(transparentTarget: true, soundOverride: UiSoundKind.Click);
            var more = Text(row, "More", 26, Muted, Align.MidlineRight);
            Kit.Place(more.rectTransform, new Vector2(1, .5f), new Vector2(-36, 0), new Vector2(132, 44));
            more.text = "〔詳 細〕";
            CombatHudTheme.EnsureBorderFrame(more.rectTransform, new Color(Border.r, Border.g, Border.b, .65f));
        }
        var tag = _kit.Box(row, "Tag", entry.Color, 0);
        Kit.Place(tag.rectTransform, new Vector2(0, .5f), new Vector2(0, 0), new Vector2(92, 46));
        var fill = _kit.Box(tag.transform, "Inner", Color.Lerp(PaperWash, entry.Color, .08f), 0);
        Kit.Fill(fill.rectTransform, 2, 2, 2, 2);
        var label = Text(tag.transform, "Label", 25, entry.Color, Align.Center, true);
        Kit.Fill(label.rectTransform, 2, 0, 0, 0); label.text = entry.Tag; label.characterSpacing = 4;

        float right = entry.Open != null ? 184 : 12;
        bool single = string.IsNullOrEmpty(entry.Detail);
        var title = Text(row, "Title", 34, Ink);
        Kit.Fill(title.rectTransform, 116, single ? 0 : EntryHeight / 2 - 6, right, single ? 0 : 6);
        title.text = entry.Title; title.overflowMode = TextOverflowModes.Ellipsis;
        if (!single)
        {
            var detail = Text(row, "Detail", 27, Muted);
            Kit.Fill(detail.rectTransform, 116, 8, right, EntryHeight / 2 + 2);
            detail.text = entry.Detail; detail.overflowMode = TextOverflowModes.Ellipsis;
        }
        Line(row, -EntryHeight, 1, 0);
    }

    private void BuildSeal(RectTransform sheet, Sprite sealSprite)
    {
        var seal = Kit.Place(Kit.Node("Seal", sheet), Vector2.one, new Vector2(-Margin + 12, -16), new Vector2(150, 150));
        seal.localEulerAngles = new Vector3(0, 0, -4);
        var shadow = Kit.Fill(Kit.Node("Shadow", seal), 0, -4, 0, 0).gameObject.AddComponent<Image>();
        shadow.sprite = sealSprite; shadow.preserveAspect = true; shadow.raycastTarget = false;
        shadow.color = new Color(.14f, .08f, .04f, .24f); shadow.enabled = sealSprite != null;
        shadow.rectTransform.anchoredPosition = new Vector2(2, -4);
        var image = Kit.Fill(Kit.Node("Wax", seal)).gameObject.AddComponent<Image>();
        image.sprite = sealSprite; image.preserveAspect = true; image.raycastTarget = false;
        image.enabled = sealSprite != null;
    }

    private void Heading(RectTransform column, string text, out TextMeshProUGUI note)
    {
        Ornament(column, new Vector2(0, 1), new Vector2(7, -28), 11, Border);
        var heading = Text(column, "Heading", 38, Ink, Align.MidlineLeft, true);
        Kit.Place(heading.rectTransform, new Vector2(0, 1), new Vector2(26, 0), new Vector2(520, 56));
        heading.text = text;
        note = Text(column, "Note", 26, Muted, Align.MidlineRight);
        Kit.Place(note.rectTransform, Vector2.one, Vector2.zero, new Vector2(360, 56));
        Line(column, -56, 1, 0, new Color(Rule.r, Rule.g, Rule.b, .65f));
    }

    private void Ornament(RectTransform parent, Vector2 anchor, Vector2 position, float size, Color color)
    {
        var mark = Kit.Place(Kit.Node("Ornament", parent), anchor, position, Vector2.one * size);
        mark.pivot = Vector2.one * .5f;
        mark.localEulerAngles = new Vector3(0, 0, 45);
        var image = mark.gameObject.AddComponent<Image>();
        image.color = color; image.raycastTarget = false;
    }

    private RectTransform Column(RectTransform sheet, string name, float min, float max, float left, float right)
    {
        var column = Kit.Node(name, sheet);
        column.anchorMin = new Vector2(min, 0); column.anchorMax = new Vector2(max, 1);
        column.offsetMin = new Vector2(left, 72); column.offsetMax = new Vector2(-right, -HeadHeight - 34);
        return column;
    }

    private static RectTransform TopRow(RectTransform parent, string name, float y, float height)
    {
        var row = Kit.Node(name, parent);
        row.anchorMin = new Vector2(0, 1); row.anchorMax = Vector2.one; row.pivot = new Vector2(.5f, 1);
        row.anchoredPosition = new Vector2(0, y); row.sizeDelta = new Vector2(0, height);
        return row;
    }

    private TextMeshProUGUI Cell(RectTransform row, string name, string text, float size, Color color, float min, float max, bool bold = false)
    {
        var cell = Text(row, name, size, color, Align.MidlineRight, bold);
        cell.rectTransform.anchorMin = new Vector2(min, 0); cell.rectTransform.anchorMax = new Vector2(max, 1);
        cell.rectTransform.offsetMin = cell.rectTransform.offsetMax = Vector2.zero;
        cell.text = text;
        return cell;
    }

    private void Divider(RectTransform sheet)
    {
        var line = _kit.Box(sheet, "Divider", Rule, 0).rectTransform;
        line.anchorMin = new Vector2(ColumnSplit, 0); line.anchorMax = new Vector2(ColumnSplit, 1);
        line.offsetMin = new Vector2(14, 72); line.offsetMax = new Vector2(15.5f, -HeadHeight - 34);
    }

    private void Line(RectTransform parent, float y, float thickness, float inset = Margin, Color? color = null)
    {
        var line = _kit.Box(parent, "Rule", color ?? Rule, 0).rectTransform;
        line.anchorMin = new Vector2(0, 1); line.anchorMax = Vector2.one; line.pivot = new Vector2(.5f, 1);
        line.offsetMin = new Vector2(inset, y - thickness); line.offsetMax = new Vector2(-inset, y);
    }

    private TextMeshProUGUI Text(Transform parent, string name, float size, Color color, Align align = Align.MidlineLeft, bool bold = false)
        => _kit.Label(parent, name, size, color, align, bold);
}
