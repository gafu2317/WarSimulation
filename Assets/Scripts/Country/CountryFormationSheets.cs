using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = CountryUiKit;
using Theme = CountryGovernmentTheme;

public abstract class CountryFormationSheet
{
    protected const float CompareWidth = 560, Margin = CountryFormationView.Margin, BarHeight = 88;
    private static readonly string[] StatNames = { "HP", "STR", "INT", "FAI", "AGI" };
    protected readonly CountryFormationView View;
    protected readonly Kit Ui;
    protected readonly RectTransform Content, Bar, CompareRoot;
    protected readonly TextMeshProUGUI Title;
    protected readonly Button Confirm;
    protected readonly TextMeshProUGUI ConfirmLabel;
    private readonly GameObject _overlay;
    private readonly RectTransform _safe;
    private readonly CountryRadarGraphic _radar;
    private readonly TextMeshProUGUI[] _radarLabels = new TextMeshProUGUI[5], _statLabels = new TextMeshProUGUI[6], _before = new TextMeshProUGUI[6], _after = new TextMeshProUGUI[6], _arrows = new TextMeshProUGUI[6];
    private readonly Image[] _bars = new Image[5];
    private double _lastClick;
    private object _lastTarget;
    public bool IsOpen => _overlay.activeSelf;
    public event Action Closed;

    protected CountryFormationSheet(CountryFormationView view, Transform window, string name)
    {
        View = view; Ui = view.UiKit;
        var overlay = Ui.Box(window, name, Theme.Background, 0);
        overlay.raycastTarget = true;
        _overlay = overlay.gameObject;
        Kit.Fill(overlay.rectTransform);
        _safe = Kit.Fill(Kit.Node("SafeArea", overlay.transform));
        CountrySafeArea.Track(_safe);
        var panel = Kit.Fill(Kit.Node("Panel", _safe), 0, Margin, 0, Margin);
        CompareRoot = Kit.Node("Compare", panel);
        CompareRoot.anchorMin = new Vector2(1, 0); CompareRoot.anchorMax = Vector2.one; CompareRoot.pivot = new Vector2(1, .5f);
        CompareRoot.offsetMin = new Vector2(-CompareWidth, 0); CompareRoot.offsetMax = Vector2.zero;
        var back = Ui.Box(CompareRoot, "Back", Theme.Recess, 0);
        Kit.Fill(back.rectTransform, 0, -2000, -2000, -2000);
        var edge = Ui.Box(CompareRoot, "Edge", Theme.Line, 0).rectTransform;
        edge.anchorMin = Vector2.zero; edge.anchorMax = new Vector2(0, 1);
        edge.offsetMin = new Vector2(0, -2000); edge.offsetMax = new Vector2(2, 2000);
        Content = Kit.Fill(Kit.Node("Content", panel), Margin, 0, CompareWidth + Margin, 0);
        Bar = Kit.Node("Bar", Content);
        Bar.anchorMin = new Vector2(0, 1); Bar.anchorMax = Vector2.one; Bar.pivot = new Vector2(.5f, 1);
        Bar.offsetMin = new Vector2(0, -BarHeight); Bar.offsetMax = Vector2.zero;
        Title = Ui.Label(Bar, "Title", 40, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
        Kit.Fill(Title.rectTransform, 0, 0, 200, 0);
        var close = Ui.Button(Bar, "Close", Theme.Face);
        Kit.Place((RectTransform)close.transform, new Vector2(1, .5f), Vector2.zero, new Vector2(160, BarHeight));
        Ui.Caption(close, "閉じる", 32, Theme.Ink);
        close.onClick.AddListener(Close);

        var radar = Kit.Place(Kit.Node("Radar", CompareRoot), new Vector2(.5f, 1), new Vector2(0, -180), new Vector2(172, 172));
        _radar = radar.gameObject.AddComponent<CountryRadarGraphic>();
        _radar.color = new Color(1, 1, 1, .28f); _radar.raycastTarget = false;
        for (int i = 0; i < 5; i++)
        {
            var label = Ui.Label(radar, StatNames[i], 26, Kit.Faint, TextAlignmentOptions.Center);
            label.text = StatNames[i];
            Kit.Place(label.rectTransform, new Vector2(.5f, .5f), CountryRadarGraphic.Point(new Rect(-86, -86, 172, 172), i, 1.25f), new Vector2(96, 32));
            _radarLabels[i] = label;
        }
        CountryFormationView.CreateRadarLegend(Ui, CompareRoot, new Vector2(.5f, 1), new Vector2(0, -390));
        for (int i = 0; i < 6; i++)
        {
            float y = -424 - i * 42;
            var stat = Ui.Label(CompareRoot, "Stat" + i, 28, Kit.Faint);
            Kit.Place(stat.rectTransform, new Vector2(0, 1), new Vector2(Margin, y), new Vector2(88, 48));
            stat.text = i < 5 ? StatNames[i] : "戦力";
            _statLabels[i] = stat;
            if (i < 5)
            {
                var track = Ui.Bar(CompareRoot, "Bar" + i, out _bars[i]);
                Kit.Place(track.rectTransform, new Vector2(0, 1), new Vector2(120, y - 18), new Vector2(180, 12));
            }
            _before[i] = Ui.Label(CompareRoot, "Before" + i, 28, Kit.Faint, TextAlignmentOptions.MidlineRight);
            Kit.Place(_before[i].rectTransform, new Vector2(0, 1), new Vector2(312, y), new Vector2(84, 48));
            _arrows[i] = Ui.Label(CompareRoot, "Arrow" + i, 28, Kit.Faint, TextAlignmentOptions.Center);
            Kit.Place(_arrows[i].rectTransform, new Vector2(0, 1), new Vector2(396, y), new Vector2(32, 48));
            _after[i] = Ui.Label(CompareRoot, "After" + i, i < 5 ? 32 : 40, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
            Kit.Place(_after[i].rectTransform, new Vector2(0, 1), new Vector2(428, y), new Vector2(108, 48));
        }
        Confirm = Ui.Button(CompareRoot, "Confirm", Theme.Accent);
        var confirm = (RectTransform)Confirm.transform;
        confirm.anchorMin = Vector2.zero; confirm.anchorMax = new Vector2(1, 0); confirm.pivot = new Vector2(.5f, 0);
        confirm.offsetMin = new Vector2(Margin, 0); confirm.offsetMax = new Vector2(-Margin, BarHeight);
        ConfirmLabel = Ui.Caption(Confirm, "", 32, Theme.Ink);
        Confirm.onClick.AddListener(Apply);
        _overlay.SetActive(false);
    }

    protected Image Slot(Button button, float size, out Graphic frame)
    {
        var face = Ui.Box(button.transform, "Face", Theme.Recess, 8);
        Kit.Place(face.rectTransform, new Vector2(.5f, 1), new Vector2(0, -8), new Vector2(size, size));
        frame = Ui.Box(face.transform, "Frame", Theme.Accent, 10);
        Kit.Fill(frame.rectTransform, -6, -6, -6, -6);
        frame.transform.SetAsFirstSibling();
        var hole = Ui.Box(face.transform, "Hole", Theme.Recess, 8);
        Kit.Fill(hole.rectTransform);
        hole.transform.SetSiblingIndex(1);
        face.color = Color.clear;
        button.targetGraphic = hole;
        return hole;
    }

    protected void OpenSheet()
    {
        _overlay.transform.SetAsLastSibling();
        _overlay.SetActive(true);
        _lastTarget = null;
    }

    public void Close()
    {
        if (!_overlay.activeSelf) return;
        _overlay.SetActive(false);
        Closed?.Invoke();
    }

    protected abstract void Apply();

    protected void ShowComparison(CountrySoldierStats? before, CountrySoldierStats after, WeaponKind? targetWeapon = null, WeaponKind? beforeWeapon = null, int radarSoldier = -1, int radarWeapon = -2)
    {
        _radar.Show(radarSoldier >= 0
            ? View.BuildRadarSeries(radarSoldier, radarWeapon)
            : new[] { new CountryRadarGraphic.Series(View.Normalized(after), Color.clear, new Color(Kit.Ally.r, Kit.Ally.g, Kit.Ally.b, .78f)) });
        var next = CountryFormationView.Values(after);
        var previous = before.HasValue ? CountryFormationView.Values(before.Value) : null;
        var normalized = View.Normalized(after);
        var afterKind = targetWeapon ?? WeaponKind.Unarmed;
        var priorKind = beforeWeapon ?? afterKind;
        bool afterArmed = !targetWeapon.HasValue || afterKind != WeaponKind.Unarmed;
        bool beforeArmed = before.HasValue && priorKind != WeaponKind.Unarmed;
        for (int i = 0; i < 6; i++)
        {
            bool used = i == 5 || !targetWeapon.HasValue || CountryFormationView.UsesStat(afterKind, i);
            if (i < 5) _radarLabels[i].color = used ? Kit.Faint : Kit.Unused;
            int? value = i < 5 ? next[i] : afterArmed ? CountryCombatPower.Of(after, afterKind) : null;
            int? old = previous == null ? null : i < 5 ? previous[i] : beforeArmed ? CountryCombatPower.Of(before.Value, priorKind) : null;
            _statLabels[i].color = used ? Kit.Faint : Kit.Unused;
            _before[i].text = previous == null ? "" : old?.ToString() ?? "-";
            _before[i].color = used ? Kit.Faint : Kit.Unused;
            _arrows[i].text = previous != null ? "›" : "";
            _arrows[i].color = used ? Kit.Faint : Kit.Unused;
            _after[i].text = value?.ToString() ?? "-";
            _after[i].color = old.HasValue && value.HasValue && old != value ? (value > old ? Kit.Gain : Kit.Loss)
                : (used && (i < 5 || afterArmed) ? Theme.Text : Kit.Unused);
            if (i < 5)
            {
                Kit.SetBar(_bars[i], normalized[i]);
                _bars[i].color = old.HasValue && value.HasValue && value > old ? Kit.Gain : (used ? Theme.Face : Kit.Track);
            }
        }
    }

    protected bool IsDoubleClick(object target)
    {
        double now = Time.unscaledTimeAsDouble;
        bool result = Equals(_lastTarget, target) && now - _lastClick <= .3d;
        _lastTarget = result ? null : target; _lastClick = now;
        return result;
    }

    protected ScrollRect Scroll(string name, out RectTransform content)
    {
        var scroll = Ui.Scroll(Content, name, out content, Margin);
        Kit.Fill((RectTransform)scroll.transform, 0, 0, 0, BarHeight + Margin);
        var layout = content.GetComponent<VerticalLayoutGroup>();
        layout.childControlHeight = true; layout.padding = new RectOffset(0, 0, 8, (int)Margin);
        return scroll;
    }

    protected static RectTransform Grid(RectTransform content, string name, Vector2 cell)
    {
        var rect = Kit.Node(name, content);
        var grid = rect.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = cell; grid.spacing = new Vector2(Margin, Margin);
        return rect;
    }

    protected Graphic Tag(Transform parent, string name, Color face, Color ink)
    {
        var tag = Kit.Slant(parent, name, face, 10);
        Kit.Place(tag.rectTransform, new Vector2(0, 1), new Vector2(-6, 6), new Vector2(140, 40));
        var label = Ui.Label(tag.transform, "Label", 28, ink, TextAlignmentOptions.Center, true);
        Kit.Fill(label.rectTransform, 8, 0, 8, 0);
        return tag;
    }

    protected static void SetTag(Graphic tag, string text, Color face, Color ink)
    {
        tag.gameObject.SetActive(text.Length > 0);
        if (text.Length == 0) return;
        tag.color = face;
        var label = tag.GetComponentInChildren<TextMeshProUGUI>();
        label.text = text; label.color = ink;
        tag.rectTransform.sizeDelta = new Vector2(label.GetPreferredValues(text).x + 32, 40);
    }

    protected Graphic DeltaBadge(Transform parent, out TextMeshProUGUI label)
    {
        var badge = Kit.Slant(parent, "Delta", new Color(Theme.Ink.r, Theme.Ink.g, Theme.Ink.b, .85f), 10);
        Kit.Place(badge.rectTransform, Vector2.one, new Vector2(6, 6), new Vector2(96, 40));
        label = Ui.Label(badge.transform, "Label", 28, Theme.Text, TextAlignmentOptions.Center, true);
        Kit.Fill(label.rectTransform);
        return badge;
    }

    protected static void SetDelta(Graphic badge, TextMeshProUGUI label, int delta, bool shown)
    {
        badge.gameObject.SetActive(shown && delta != 0);
        label.text = Kit.Signed(delta);
        label.color = delta > 0 ? Kit.Gain : Kit.Loss;
    }
}

public sealed class CountryWeaponSheet : CountryFormationSheet
{
    private const float SlotSize = 160;
    private readonly CountryRoster _roster;
    private readonly Image _portrait;
    private readonly List<(Button Button, Graphic Line)> _filters = new();
    private readonly List<Card> _cards = new();
    private readonly RectTransform _free, _used, _divider;
    private readonly ScrollRect _scroll;
    private readonly Button _remove;
    private readonly TextMeshProUGUI _emptyMessage;
    private WeaponKind _filter;
    private int _soldier = -1, _weapon = -1;
    public event Action<int, int> Equip;

    private sealed class Card
    {
        public Button Button;
        public Graphic Frame, Tag, Delta;
        public Image Face, Icon, OwnerIcon, Durability;
        public TextMeshProUGUI Name, DeltaLabel;
        public int Weapon;
    }

    public CountryWeaponSheet(CountryFormationView view, Transform window) : base(view, window, "WeaponSheet")
    {
        _roster = view.Roster;
        _portrait = Ui.Portrait(CompareRoot, "Portrait", 112, out var ring);
        ring.color = Theme.Accent;
        Kit.Place((RectTransform)_portrait.transform.parent.parent, new Vector2(.5f, 1), new Vector2(0, -Margin), new Vector2(112, 112));
        _remove = Ui.Button(Bar, "Remove", Theme.Selected);
        Kit.Place((RectTransform)_remove.transform, new Vector2(1, .5f), new Vector2(-(160 + Margin), 0), new Vector2(160, BarHeight));
        Ui.Caption(_remove, "外す", 32, Theme.Error);
        _remove.onClick.AddListener(() => { Equip?.Invoke(_soldier, -1); Close(); });
        var tabs = Kit.Fill(Kit.Node("Filters", Bar), 0, 0, 2 * (160 + Margin), 0);
        var layout = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 8; layout.childControlWidth = layout.childControlHeight = false; layout.childForceExpandWidth = false;
        layout.childAlignment = TextAnchor.MiddleLeft;
        foreach (WeaponKind kind in Enum.GetValues(typeof(WeaponKind)))
        {
            var filter = kind;
            var button = Ui.Button(tabs, kind.ToString(), Color.clear, 0);
            ((RectTransform)button.transform).sizeDelta = new Vector2(104, BarHeight);
            if (kind == WeaponKind.Unarmed) Ui.Caption(button, "全", 36, Theme.Text);
            else
            {
                var icon = Kit.Place(Kit.Node("Icon", button.transform), new Vector2(.5f, .5f), new Vector2(0, 4), new Vector2(64, 64)).gameObject.AddComponent<Image>();
                icon.sprite = view.WeaponIcon(kind); icon.raycastTarget = false;
            }
            var line = Ui.Box(button.transform, "Selected", Theme.Accent, 0);
            line.rectTransform.anchorMin = Vector2.zero; line.rectTransform.anchorMax = new Vector2(1, 0);
            line.rectTransform.offsetMin = new Vector2(8, 0); line.rectTransform.offsetMax = new Vector2(-8, 6);
            button.onClick.AddListener(() => { _filter = filter; Refresh(); _scroll.verticalNormalizedPosition = 1; });
            _filters.Add((button, line));
        }
        _scroll = Scroll("Weapons", out var content);
        var cell = new Vector2(SlotSize + 16, SlotSize + 56);
        _free = Grid(content, "Free", cell);
        _divider = Kit.Node("Divider", content);
        _divider.gameObject.AddComponent<LayoutElement>().preferredHeight = 48;
        _used = Grid(content, "Used", cell);
        var rule = Ui.Box(_divider, "Line", Theme.Line, 0);
        rule.rectTransform.anchorMin = new Vector2(0, .5f); rule.rectTransform.anchorMax = new Vector2(1, .5f);
        rule.rectTransform.offsetMin = new Vector2(0, -1); rule.rectTransform.offsetMax = new Vector2(0, 1);
        var caption = Ui.Label(_divider, "Label", 28, Kit.Faint, TextAlignmentOptions.MidlineLeft);
        Kit.Fill(caption.rectTransform); caption.text = "ほかの兵士が装備中";
        var back = Ui.Box(_divider, "Back", Theme.Background, 0);
        Kit.Place(back.rectTransform, new Vector2(0, .5f), Vector2.zero, new Vector2(caption.GetPreferredValues().x + Margin, 40));
        caption.transform.SetAsLastSibling();
        _emptyMessage = Ui.Label(_scroll.transform, "Empty", 34, Kit.Faint, TextAlignmentOptions.Center);
        Kit.Fill(_emptyMessage.rectTransform);
        _emptyMessage.text = "条件に合う武器がない";
        Title.gameObject.SetActive(false);
    }

    public void Open(int soldier)
    {
        _soldier = soldier; _filter = WeaponKind.Unarmed;
        _weapon = CountryCombatPower.Recommended(_roster, soldier);
        OpenSheet();
        Refresh();
        _scroll.verticalNormalizedPosition = 1;
    }

    private void Refresh()
    {
        if (!IsOpen) return;
        _portrait.sprite = View.Data.Soldiers[_soldier].Icon;
        for (int i = 0; i < _filters.Count; i++) _filters[i].Line.enabled = (WeaponKind)i == _filter;
        int current = _roster.EquippedWeapon(_soldier);
        int recommended = CountryCombatPower.Recommended(_roster, _soldier);
        int basePower = CountryCombatPower.Of(_roster, _soldier, current);
        var visible = Enumerable.Range(0, _roster.WeaponCount)
            .Where(id => _roster.IsUsableWeapon(id) && (_filter == WeaponKind.Unarmed || _roster.Weapon(id).Kind == _filter)).ToArray();
        var free = visible.Where(id => _roster.WeaponOwner(id) < 0 || id == current)
            .OrderByDescending(id => id == current).ThenByDescending(id => CountryCombatPower.Of(_roster, _soldier, id)).ToArray();
        var used = visible.Where(id => _roster.WeaponOwner(id) >= 0 && id != current)
            .OrderBy(id => _roster.Soldiers[_roster.WeaponOwner(id)].Expedition != null)
            .ThenByDescending(id => CountryCombatPower.Of(_roster, _soldier, id)).ToArray();
        var order = free.Concat(used).ToArray();
        while (_cards.Count < order.Length) _cards.Add(CreateCard());
        for (int i = 0; i < _cards.Count; i++)
        {
            var card = _cards[i];
            card.Button.gameObject.SetActive(i < order.Length);
            if (i >= order.Length) continue;
            card.Button.transform.SetParent(i < free.Length ? _free : _used, false);
            card.Button.transform.SetSiblingIndex(i < free.Length ? i : i - free.Length);
            FillCard(card, order[i], current, recommended, basePower);
        }
        _divider.gameObject.SetActive(used.Length > 0);
        _used.gameObject.SetActive(used.Length > 0);
        _emptyMessage.gameObject.SetActive(order.Length == 0);
        if (!order.Contains(_weapon)) _weapon = order.Length > 0 ? order[0] : -1;
        int owner = _roster.WeaponOwner(_weapon);
        bool locked = owner >= 0 && _roster.Soldiers[owner].Expedition != null;
        bool usable = _roster.IsUsableWeapon(_weapon) && _weapon != current && !locked;
        Confirm.interactable = usable;
        ConfirmLabel.text = locked ? "遠征中" : _weapon == current ? "装備中" : owner >= 0 ? "付け替える" : "装備する";
        _remove.gameObject.SetActive(current >= 0);
        var before = _roster.BattleStats(_soldier, current);
        bool preview = _roster.IsUsableWeapon(_weapon);
        var currentKind = _roster.IsUsableWeapon(current) ? _roster.Weapon(current).Kind : WeaponKind.Unarmed;
        ShowComparison(before, preview ? _roster.BattleStats(_soldier, _weapon) : before,
            preview ? _roster.Weapon(_weapon).Kind : WeaponKind.Unarmed, currentKind, _soldier, preview ? _weapon : -1);
    }

    private Card CreateCard()
    {
        var card = new Card { Button = Ui.Button(_free, "Weapon", Color.clear, 0) };
        card.Face = Slot(card.Button, SlotSize, out card.Frame);
        var face = card.Face.transform;
        card.Icon = Kit.Place(Kit.Node("Icon", face), new Vector2(.5f, .5f), new Vector2(0, 8), new Vector2(120, 120)).gameObject.AddComponent<Image>();
        card.Icon.raycastTarget = false;
        var durability = Ui.Bar(face, "Durability", out card.Durability);
        Kit.Place(durability.rectTransform, new Vector2(.5f, 0), new Vector2(0, 12), new Vector2(128, 12));
        card.OwnerIcon = Ui.Portrait(face, "Owner", 64, out _);
        Kit.Place((RectTransform)card.OwnerIcon.transform.parent.parent, Vector2.zero, new Vector2(-8, -8), new Vector2(64, 64));
        card.Tag = Tag(face, "Tag", Theme.Accent, Theme.Ink);
        card.Delta = DeltaBadge(face, out card.DeltaLabel);
        card.Name = Ui.Label(card.Button.transform, "Name", 28, Theme.Text, TextAlignmentOptions.Center, true);
        card.Name.enableAutoSizing = true; card.Name.fontSizeMin = 20; card.Name.fontSizeMax = 28;
        card.Name.overflowMode = TextOverflowModes.Ellipsis;
        Kit.Place(card.Name.rectTransform, new Vector2(.5f, 0), Vector2.zero, new Vector2(SlotSize + 16, 40));
        card.Button.onClick.AddListener(() =>
        {
            bool twice = IsDoubleClick(card.Weapon);
            _weapon = card.Weapon; Refresh();
            if (twice && Confirm.interactable) Apply();
        });
        return card;
    }

    private void FillCard(Card card, int weapon, int current, int recommended, int basePower)
    {
        card.Weapon = weapon;
        var definition = _roster.Weapon(weapon);
        int owner = _roster.WeaponOwner(weapon);
        bool used = owner >= 0 && weapon != current;
        card.Frame.enabled = weapon == _weapon;
        card.Face.color = weapon == _weapon ? Theme.Selected : Theme.Recess;
        float alpha = used ? .5f : 1;
        card.Icon.sprite = View.WeaponIcon(definition.Kind); card.Icon.color = new Color(1, 1, 1, alpha);
        card.Name.text = definition.Name; card.Name.alpha = alpha;
        CountryFormationView.Durability(card.Durability, _roster.Durability(weapon), definition.MaxDurability);
        SetDelta(card.Delta, card.DeltaLabel, CountryCombatPower.Of(_roster, _soldier, weapon) - basePower,
            !used && weapon != current && _roster.IsUsableWeapon(current));
        card.OwnerIcon.transform.parent.parent.gameObject.SetActive(used);
        if (used)
        {
            card.OwnerIcon.sprite = View.Data.Soldiers[owner].Icon;
            card.OwnerIcon.color = _roster.Soldiers[owner].Expedition != null ? new Color(1, 1, 1, .4f) : Color.white;
        }
        if (weapon == current) SetTag(card.Tag, "装備中", Theme.PositiveFace, Theme.Text);
        else SetTag(card.Tag, weapon == recommended ? "おすすめ" : "", Theme.Accent, Theme.Ink);
    }

    protected override void Apply()
    {
        if (!Confirm.interactable) return;
        Equip?.Invoke(_soldier, _weapon);
        Close();
    }
}

public sealed class CountryMemberSheet : CountryFormationSheet
{
    private const float PortraitSize = 136;
    private readonly CountryRoster _roster;
    private readonly List<Tile> _tiles = new();
    private readonly RectTransform _grid;
    private readonly ScrollRect _scroll;
    private readonly Image _from, _to;
    private readonly TextMeshProUGUI _swap, _fromPersonality, _toPersonality, _personalityArrow, _personalityCaption, _emptyMessage;
    private int _replace = -1, _candidate = -1, _capacity;
    private float _capNoticeUntil;
    private readonly List<int> _picked = new();
    private Func<int, string> _reason;
    private IReadOnlyList<int> _members;
    public event Action<int, int> Chosen;

    private sealed class Tile
    {
        public Button Button;
        public Image Icon, Badge;
        public CountryCircleGraphic Ring;
        public Graphic Number;
        public TextMeshProUGUI Name, Power, Personality;
        public int Soldier;
    }

    public CountryMemberSheet(CountryFormationView view, Transform window) : base(view, window, "MemberSheet")
    {
        _roster = view.Roster;
        _from = Ui.Portrait(CompareRoot, "From", 112, out var fromRing);
        fromRing.color = Theme.Border;
        Kit.Place((RectTransform)_from.transform.parent.parent, new Vector2(.5f, 1), new Vector2(-136, -Margin), new Vector2(112, 112));
        _swap = Ui.Label(CompareRoot, "Swap", 48, Theme.AccentText, TextAlignmentOptions.Center, true);
        Kit.Place(_swap.rectTransform, new Vector2(.5f, 1), new Vector2(0, -Margin - 28), new Vector2(88, 56));
        _swap.text = "⇄";
        _to = Ui.Portrait(CompareRoot, "To", 112, out var toRing);
        toRing.color = Theme.Accent;
        Kit.Place((RectTransform)_to.transform.parent.parent, new Vector2(.5f, 1), new Vector2(136, -Margin), new Vector2(112, 112));
        _personalityCaption = Ui.Label(CompareRoot, "PersonalityCaption", 28, Kit.Faint);
        Kit.Place(_personalityCaption.rectTransform, new Vector2(0, 1), new Vector2(Margin, -694), new Vector2(88, 48));
        _personalityCaption.text = "性格";
        _fromPersonality = view.PersonalityTag(CompareRoot);
        ConfigurePersonalityTag(_fromPersonality);
        Kit.Place((RectTransform)_fromPersonality.transform.parent, new Vector2(0, 1), new Vector2(120, -698), new Vector2(160, 40));
        _personalityArrow = Ui.Label(CompareRoot, "PersonalityArrow", 28, Kit.Faint, TextAlignmentOptions.Center);
        Kit.Place(_personalityArrow.rectTransform, new Vector2(0, 1), new Vector2(300, -694), new Vector2(28, 48));
        _personalityArrow.text = "›";
        _toPersonality = view.PersonalityTag(CompareRoot);
        ConfigurePersonalityTag(_toPersonality);
        Kit.Place((RectTransform)_toPersonality.transform.parent, new Vector2(0, 1), new Vector2(344, -698), new Vector2(160, 40));
        _scroll = Scroll("Soldiers", out var content);
        _grid = Grid(content, "Grid", new Vector2(184, 288));
        _emptyMessage = Ui.Label(_scroll.transform, "Empty", 34, Kit.Faint, TextAlignmentOptions.Center);
        Kit.Fill(_emptyMessage.rectTransform);
        _emptyMessage.text = "追加できる兵士がいない";
    }

    public void Open(IReadOnlyList<int> members, int replace, Func<int, string> reason, int capacity = CountryFormationView.MaxMembers)
    {
        _members = members; _replace = replace; _reason = reason; _candidate = -1;
        _capacity = capacity - members.Count; _picked.Clear(); _capNoticeUntil = 0f;
        OpenSheet();
        Refresh();
        _scroll.verticalNormalizedPosition = 1;
    }

    private void Refresh()
    {
        if (!IsOpen) return;
        if (_replace >= 0)
        {
            Title.text = $"⇄ {View.Data.Soldiers[_replace].Name}";
        }
        else
        {
            string count = $"  <size=28><color=#{ColorUtility.ToHtmlStringRGBA(Kit.Faint)}>({_members.Count + _picked.Count} / {_members.Count + _capacity} 人)</color></size>";
            string capNote = Time.unscaledTime < _capNoticeUntil
                ? $"  <size=26><color=#{ColorUtility.ToHtmlStringRGB(Kit.Loss)}>定員に達した</color></size>"
                : "";
            Title.text = $"＋ メンバー{count}{capNote}";
        }
        int basePower = _replace >= 0 ? CountryCombatPower.Of(_roster, _replace, _roster.EquippedWeapon(_replace)) : 0;
        var order = Enumerable.Range(0, _roster.Soldiers.Count).Where(id => !_members.Contains(id))
            .OrderBy(id => _reason(id).Length > 0).ThenByDescending(id => CountryCombatPower.Of(_roster, id, _roster.EquippedWeapon(id))).ToArray();
        _emptyMessage.gameObject.SetActive(order.Length == 0);
        if (_replace >= 0 && (_candidate < 0 || !order.Contains(_candidate))) _candidate = order.Where(id => _reason(id).Length == 0).DefaultIfEmpty(-1).First();
        while (_tiles.Count < order.Length) _tiles.Add(CreateTile());
        for (int i = 0; i < _tiles.Count; i++)
        {
            var tile = _tiles[i];
            tile.Button.gameObject.SetActive(i < order.Length);
            if (i < order.Length) FillTile(tile, order[i], basePower);
        }
        _from.transform.parent.parent.gameObject.SetActive(_replace >= 0);
        _swap.gameObject.SetActive(_replace >= 0);
        var to = (RectTransform)_to.transform.parent.parent;
        to.anchoredPosition = new Vector2(_replace >= 0 ? 136 : 0, to.anchoredPosition.y);
        if (_replace >= 0) _from.sprite = View.Data.Soldiers[_replace].Icon;
        to.gameObject.SetActive(_candidate >= 0);
        if (_candidate >= 0) _to.sprite = View.Data.Soldiers[_candidate].Icon;
        Confirm.interactable = _replace >= 0 ? _candidate >= 0 : _picked.Count > 0;
        ConfirmLabel.text = _replace >= 0 ? "⇄ 入れ替える" : _picked.Count > 0 ? $"＋ {_picked.Count}人を加える" : "＋ 加える";
        int shown = _candidate >= 0 ? _candidate : _replace;
        int shownWeapon = shown >= 0 ? _roster.EquippedWeapon(shown) : -1;
        var shownKind = _roster.IsUsableWeapon(shownWeapon) ? _roster.Weapon(shownWeapon).Kind : WeaponKind.Unarmed;
        int replaceWeapon = _replace >= 0 ? _roster.EquippedWeapon(_replace) : -1;
        var replaceKind = _roster.IsUsableWeapon(replaceWeapon) ? _roster.Weapon(replaceWeapon).Kind : WeaponKind.Unarmed;
        if (_candidate >= 0) ShowComparison(_replace >= 0 ? Stats(_replace) : null, Stats(_candidate), shownKind, replaceKind, _candidate, shownWeapon);
        else if (_replace >= 0) ShowComparison(null, Stats(_replace), shownKind, null, _replace, shownWeapon);
        bool both = _replace >= 0 && _candidate >= 0;
        _fromPersonality.transform.parent.gameObject.SetActive(both);
        _personalityArrow.gameObject.SetActive(both);
        _toPersonality.transform.parent.gameObject.SetActive(shown >= 0);
        _personalityCaption.gameObject.SetActive(shown >= 0);
        float maxWidth = CompareWidth - 120f - Margin;
        float x = 120f;
        if (both)
        {
            CountryFormationView.SetPersonality(_fromPersonality, _roster.Soldiers[_replace].Personality);
            CountryFormationView.SetPersonality(_toPersonality, _roster.Soldiers[shown].Personality);
            var fromRect = (RectTransform)_fromPersonality.transform.parent;
            var toRect = (RectTransform)_toPersonality.transform.parent;
            float availablePair = maxWidth - 28f;
            if (fromRect.sizeDelta.x + toRect.sizeDelta.x > availablePair)
            {
                float capped = availablePair * 0.5f;
                if (fromRect.sizeDelta.x > capped && toRect.sizeDelta.x > capped)
                {
                    fromRect.sizeDelta = new Vector2(capped, fromRect.sizeDelta.y);
                    toRect.sizeDelta = new Vector2(capped, toRect.sizeDelta.y);
                }
                else if (fromRect.sizeDelta.x > capped)
                {
                    fromRect.sizeDelta = new Vector2(availablePair - toRect.sizeDelta.x, fromRect.sizeDelta.y);
                }
                else
                {
                    toRect.sizeDelta = new Vector2(availablePair - fromRect.sizeDelta.x, toRect.sizeDelta.y);
                }
            }
            fromRect.anchoredPosition = new Vector2(x, -698);
            x += fromRect.sizeDelta.x;
            _personalityArrow.rectTransform.anchoredPosition = new Vector2(x, -694);
            x += 28f;
            toRect.anchoredPosition = new Vector2(x, -698);
        }
        else if (shown >= 0)
        {
            CountryFormationView.SetPersonality(_toPersonality, _roster.Soldiers[shown].Personality);
            var toRect = (RectTransform)_toPersonality.transform.parent;
            if (toRect.sizeDelta.x > maxWidth)
            {
                toRect.sizeDelta = new Vector2(maxWidth, toRect.sizeDelta.y);
            }
            toRect.anchoredPosition = new Vector2(x, -698);
        }
    }

    private static void ConfigurePersonalityTag(TextMeshProUGUI tag)
    {
        tag.enableAutoSizing = true;
        tag.fontSizeMin = 18;
        tag.fontSizeMax = 28;
        tag.overflowMode = TextOverflowModes.Ellipsis;
    }

    private CountrySoldierStats Stats(int soldier) => _roster.BattleStats(soldier, _roster.EquippedWeapon(soldier));

    private Tile CreateTile()
    {
        var tile = new Tile { Button = Ui.Button(_grid, "Soldier", Color.clear, 0) };
        var face = (RectTransform)tile.Button.transform;
        tile.Icon = Ui.Portrait(face, "Portrait", PortraitSize, out tile.Ring);
        var portrait = Kit.Place((RectTransform)tile.Icon.transform.parent.parent, new Vector2(.5f, 1), new Vector2(0, -8), new Vector2(PortraitSize, PortraitSize));
        ((RectTransform)tile.Icon.transform.parent).offsetMin = new Vector2(6, 6);
        ((RectTransform)tile.Icon.transform.parent).offsetMax = new Vector2(-6, -6);
        tile.Badge = Kit.WeaponBadge(portrait);
        tile.Number = Tag(portrait, "Number", Theme.Accent, Theme.Ink);
        tile.Name = Ui.Label(face, "Name", 28, Theme.Text, TextAlignmentOptions.Center, true);
        Kit.Place(tile.Name.rectTransform, new Vector2(.5f, 0), new Vector2(0, 96), new Vector2(184, 40));
        tile.Personality = View.PersonalityTag(face);
        Kit.Place((RectTransform)tile.Personality.transform.parent, new Vector2(.5f, 0), new Vector2(0, 52), new Vector2(160, 40));
        tile.Power = Ui.Label(face, "Power", 28, Kit.Faint, TextAlignmentOptions.Center);
        Kit.Place(tile.Power.rectTransform, new Vector2(.5f, 0), new Vector2(0, 4), new Vector2(184, 40));
        tile.Button.onClick.AddListener(() =>
        {
            if (_reason(tile.Soldier).Length > 0) return;
            bool twice = IsDoubleClick(tile.Soldier);
            if (_replace < 0 && !_picked.Remove(tile.Soldier))
            {
                if (_picked.Count < _capacity) _picked.Add(tile.Soldier);
                else
                {
                    UiSoundPlayer.Play(UiSoundKind.Alert);
                    _capNoticeUntil = Time.unscaledTime + 1.8f;
                }
            }
            _candidate = tile.Soldier; Refresh();
            if (twice && _replace >= 0) Apply();
        });
        return tile;
    }

    private void FillTile(Tile tile, int soldier, int basePower)
    {
        tile.Soldier = soldier;
        string reason = _reason(soldier);
        bool available = reason.Length == 0;
        bool chosen = _replace >= 0 ? soldier == _candidate : _picked.Contains(soldier);
        tile.Ring.color = chosen ? Theme.Accent : Theme.Border;
        float alpha = available ? 1 : .45f;
        tile.Icon.sprite = View.Data.Soldiers[soldier].Icon; tile.Icon.color = new Color(1, 1, 1, alpha);
        int weapon = _roster.EquippedWeapon(soldier);
        bool armed = _roster.IsUsableWeapon(weapon);
        tile.Badge.enabled = armed;
        if (armed) tile.Badge.sprite = View.WeaponIcon(_roster.Weapon(weapon).Kind);
        tile.Name.text = View.Data.Soldiers[soldier].Name;
        tile.Name.color = chosen ? Theme.AccentText : Theme.Text; tile.Name.alpha = alpha;
        CountryFormationView.SetPersonality(tile.Personality, _roster.Soldiers[soldier].Personality);
        tile.Personality.transform.parent.GetComponent<Graphic>().color = new Color(Theme.Paper.r, Theme.Paper.g, Theme.Paper.b, alpha);
        bool baseArmed = _replace >= 0 && _roster.IsUsableWeapon(_roster.EquippedWeapon(_replace));
        int power = armed ? CountryCombatPower.Of(_roster, soldier, weapon) : 0;
        int delta = power - basePower;
        string powerText = armed ? power.ToString() : "-";
        string change = _replace >= 0 && armed && baseArmed && delta != 0
            ? $"  <color=#{ColorUtility.ToHtmlStringRGB(delta > 0 ? Kit.Gain : Kit.Loss)}>{Kit.Signed(delta)}</color>" : "";
        tile.Power.text = available ? $"戦力 <b><color=#{ColorUtility.ToHtmlStringRGB(Theme.Text)}>{powerText}</color></b>{change}" : reason;
        tile.Power.color = available ? Kit.Faint : Kit.Loss;
        SetTag(tile.Number, _picked.Contains(soldier) ? (_picked.IndexOf(soldier) + 1).ToString() : "", Theme.Accent, Theme.Ink);
    }

    protected override void Apply()
    {
        if (_replace >= 0 && _candidate >= 0) Chosen?.Invoke(_replace, _candidate);
        foreach (int soldier in _picked) Chosen?.Invoke(-1, soldier);
        Close();
    }
}
