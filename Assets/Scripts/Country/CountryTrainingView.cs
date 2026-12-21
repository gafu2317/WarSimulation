using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = CountryUiKit;
using Theme = CountryGovernmentTheme;

public sealed class CountryTrainingView : MonoBehaviour
{
    [SerializeField] private CountryFormationView _view;
    public CountryFormationView View => _view;
    [SerializeField] private Button[] _schools;
    [SerializeField] private TextMeshProUGUI _schoolName;
    [SerializeField] private CountryRosterConfirm _confirmation;
    private CountryRoster _roster;
    private List<int>[] _drafts;
    private CountryMemberSheet _picker;
    private CountryWeaponSheet _weapons;
    private sealed class SchoolSeats { public RectTransform Seats; public TextMeshProUGUI Count; public Image Line; }
    private sealed class MemberChip
    {
        public GameObject Root;
        public Button Button;
        public CountryCircleGraphic Ring;
        public Image Portrait, Weapon, Dot;
        public TextMeshProUGUI Name;
    }
    private SchoolSeats[] _seats;
    public RectTransform Footer { get; private set; }
    private const float LeftWidth = 520, Gap = 40, SchoolTab = 248;
    private const float StripHeight = 128, ChipWidth = 112, ChipPortrait = 82, InfoSplit = 0.52f;
    private static readonly string[] StatNames = { "HP", "STR", "INT", "FAI", "AGI" };
    private TextMeshProUGUI _title, _level, _period;
    private RectTransform _lessons;
    private readonly List<(GameObject Root, TextMeshProUGUI Value)> _growth = new();
    private readonly List<GameObject> _skillItems = new();
    private (int, int) _lessonKey = (-1, -1);
    private readonly List<int> _members = new();
    private int _school, _selectedSoldier = -1;

    private RectTransform _memberContent, _gainedContent;
    private readonly List<MemberChip> _chips = new();
    private readonly List<GameObject> _gainedItems = new();
    private GameObject _addChip, _detailRoot, _emptyPrompt, _artPlaceholder, _weaponChangeBadge;
    private Image _art, _cpFill, _weaponIcon, _durabilityFill;
    private RawImage _artFade;
    private CountryCircleGraphic _emptyWeaponRing;
    private Button _weaponButton, _swapButton, _removeButton;
    private TextMeshProUGUI _name, _situation, _power, _cp, _personality, _weaponName, _weaponBonus, _gainedBadge;
    private CountryRadarGraphic _radar;
    private readonly TextMeshProUGUI[] _statLabels = new TextMeshProUGUI[5];
    private readonly TextMeshProUGUI[] _statValues = new TextMeshProUGUI[5];
    private (int, int, int) _gainedKey = (-1, -1, -1);

    public CountryRosterData Data => _view.Data;
    internal CountryDate StartDate => _roster.Today.PlanningStart;
    public bool CanStart => _roster != null && _drafts[_school].Count > 0 && _drafts[_school].Count + _roster.TrainingCount(_school) <= _roster.Capacity(_school);
    public bool ConfirmationOpen => _confirmation.IsOpen || (_picker?.IsOpen ?? false) || (_weapons?.IsOpen ?? false);
    public event Action Changed;

    public void Initialize(CountryRoster roster, RectTransform footer)
    {
        if (_roster != null) return;
        _roster = roster;
        _drafts = Enumerable.Range(0, Data.Schools.Length).Select(_ => new List<int>()).ToArray();
        for (int i = 0; i < _schools.Length; i++)
        {
            int id = i;
            _schools[i].onClick.AddListener(() => SelectSchool(id));
        }
        _view.Initialize(roster);
        _view.ShowTop(true, false);
        _view.Compact = true;
        _view.Projection = Projection;
        _view.Situation = Situation;
        var window = GetComponentInParent<Canvas>().transform;
        _picker = new CountryMemberSheet(_view, window);
        _picker.Chosen += Choose;
        _weapons = new CountryWeaponSheet(_view, window);
        _weapons.Equip += (soldier, weapon) => _roster.TryEquip(soldier, weapon);
        BuildSchoolStrip();
        BuildFooter(footer);
        BuildLessons();
        BuildRightArea();
        _view.Body.gameObject.SetActive(false);
        if (isActiveAndEnabled) _roster.Changed += RosterChanged;
        Refresh();
    }

    private void BuildSchoolStrip()
    {
        var schools = (RectTransform)_schools[0].transform.parent;
        schools.SetParent(_view.Top, false);
        Kit.Fill(schools);
        _schoolName.gameObject.SetActive(false);
        for (int i = 0; i < _schools.Length; i++)
            Kit.Place((RectTransform)_schools[i].transform, new Vector2(0, .5f), new Vector2(i * (SchoolTab + 16), 0), new Vector2(SchoolTab, 96));
    }

    private void BuildFooter(RectTransform footer)
    {
        var kit = _view.UiKit;
        Footer = Theme.FooterStrip(kit, footer, "TrainingSeats");
        var items = Kit.Fill(Kit.Node("Schools", Footer), 16, 0, 16, 0);
        var layout = items.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 8;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = true;
        _seats = new SchoolSeats[_schools.Length];
        for (int i = 0; i < _schools.Length; i++)
        {
            int id = i;
            var button = kit.Button(items, Data.Schools[i].Name, Color.clear, 0);
            button.onClick.AddListener(() => SelectSchool(id));
            var icon = Kit.Place(Kit.Node("Icon", button.transform), new Vector2(0, .5f), new Vector2(12, 0), new Vector2(52, 52)).gameObject.AddComponent<Image>();
            icon.sprite = _schools[i].transform.Find("Icon").GetComponent<Image>().sprite;
            icon.preserveAspect = true; icon.raycastTarget = false;
            var seats = Kit.Place(Kit.Node("Seats", button.transform), new Vector2(0, .5f), new Vector2(72, 0), new Vector2(148, 36));
            var count = kit.Label(button.transform, "Count", 30, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
            count.enableAutoSizing = true; count.fontSizeMin = 22; count.fontSizeMax = 30;
            Kit.Place(count.rectTransform, new Vector2(0, .5f), Vector2.zero, new Vector2(64, 48));
            var line = Kit.Node("Selected", button.transform).gameObject.AddComponent<Image>();
            line.color = Theme.Accent; line.raycastTarget = false;
            line.rectTransform.anchorMin = Vector2.zero; line.rectTransform.anchorMax = new Vector2(1, 0);
            line.rectTransform.offsetMin = new Vector2(8, 6); line.rectTransform.offsetMax = new Vector2(-8, 10);
            _seats[i] = new SchoolSeats { Seats = seats, Count = count, Line = line };
        }
        Footer.gameObject.SetActive(isActiveAndEnabled);
    }

    private void SelectSchool(int id) { _school = id; _gainedKey = (-1, -1, -1); Refresh(); Changed?.Invoke(); }

    private void BuildLessons()
    {
        var kit = _view.UiKit;
        _view.InsetBody(LeftWidth + Gap);
        var root = Kit.Node("Lessons", _view.transform);
        root.anchorMin = Vector2.zero; root.anchorMax = new Vector2(0, 1); root.pivot = new Vector2(0, .5f);
        root.offsetMin = Vector2.zero; root.offsetMax = new Vector2(LeftWidth, _view.Body.offsetMax.y);
        var banner = Kit.Slant(root, "Banner", Theme.Panel, 28, 0);
        Kit.Place(banner.rectTransform, new Vector2(0, 1), Vector2.zero, new Vector2(LeftWidth, 80));
        _title = kit.Label(banner.transform, "Title", 36, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
        Kit.Fill(_title.rectTransform, 24, 0, 0, 0);
        _level = kit.Label(banner.transform, "Level", 40, Theme.AccentText, TextAlignmentOptions.MidlineRight, true);
        Kit.Fill(_level.rectTransform, 0, 0, 48, 0);
        _period = kit.Label(root, "Period", 32, Theme.Muted);
        Kit.Place(_period.rectTransform, new Vector2(0, 1), new Vector2(24, -88), new Vector2(LeftWidth - 24, 52));

        var scroll = kit.Scroll(root, "Lessons", out _lessons);
        Kit.Fill((RectTransform)scroll.transform, 0, 0, 0, 160);
        Caption("伸びる能力");
        var cells = Line(96);
        var layout = cells.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(24, 16, 0, 0); layout.spacing = 12;
        layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = true;
        for (int i = 0; i < StatNames.Length; i++)
        {
            var cell = Kit.Node(StatNames[i], cells);
            var cellLayout = cell.gameObject.AddComponent<LayoutElement>();
            cellLayout.minWidth = 88; cellLayout.preferredWidth = 112;
            var name = kit.Label(cell, "Stat", 28, Kit.Faint);
            Kit.Fill(name.rectTransform, 0, 54, 0, 0); name.text = StatNames[i];
            var value = kit.Label(cell, "Value", 44, Kit.Gain, TextAlignmentOptions.MidlineLeft, true);
            value.enableAutoSizing = true; value.fontSizeMin = 24; value.fontSizeMax = 44;
            value.overflowMode = TextOverflowModes.Ellipsis;
            Kit.Fill(value.rectTransform, 0, 0, 0, 42);
            _growth.Add((cell.gameObject, value));
        }
        Line(16);
        Caption("覚える技");

        void Caption(string text)
        {
            var label = kit.Label(Line(48), "Caption", 28, Kit.Faint);
            Kit.Fill(label.rectTransform, 24, 0, 0, 0); label.text = text;
        }
    }

    private void BuildRightArea()
    {
        var kit = _view.UiKit;
        var area = Kit.Node("TrainingRight", _view.transform);
        area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one; area.pivot = new Vector2(.5f, .5f);
        area.offsetMin = new Vector2(LeftWidth + Gap, 0);
        area.offsetMax = new Vector2(0, _view.Body.offsetMax.y);

        var strip = Kit.Node("MemberStrip", area);
        strip.anchorMin = new Vector2(0, 1); strip.anchorMax = Vector2.one; strip.pivot = new Vector2(.5f, 1);
        strip.offsetMin = new Vector2(0, -StripHeight); strip.offsetMax = Vector2.zero;

        var scrollGo = Kit.Node("Scroll", strip);
        Kit.Fill(scrollGo, 0, 4, 0, 0);
        var hit = scrollGo.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        var scroll = scrollGo.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = true; scroll.vertical = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = UiScroll.Sensitivity;
        var viewport = Kit.Fill(Kit.Node("Viewport", scrollGo));
        viewport.gameObject.AddComponent<RectMask2D>();
        _memberContent = Kit.Node("Content", viewport);
        _memberContent.anchorMin = Vector2.zero; _memberContent.anchorMax = new Vector2(0, 1); _memberContent.pivot = new Vector2(0, .5f);
        _memberContent.anchoredPosition = Vector2.zero; _memberContent.sizeDelta = Vector2.zero;
        var hLayout = _memberContent.gameObject.AddComponent<HorizontalLayoutGroup>();
        hLayout.padding = new RectOffset(8, 8, 2, 2); hLayout.spacing = 14;
        hLayout.childAlignment = TextAnchor.MiddleLeft;
        hLayout.childControlWidth = hLayout.childControlHeight = false;
        hLayout.childForceExpandWidth = hLayout.childForceExpandHeight = false;
        var fitter = _memberContent.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
        scroll.viewport = viewport; scroll.content = _memberContent;

        BuildAddChip();

        var divider = _kitBox(strip, "Divider", Theme.Line, 0).rectTransform;
        divider.anchorMin = Vector2.zero; divider.anchorMax = new Vector2(1, 0); divider.pivot = new Vector2(.5f, 0);
        divider.offsetMin = Vector2.zero; divider.offsetMax = new Vector2(0, 2);

        var detail = Kit.Fill(Kit.Node("MemberDetail", area), 0, 0, 0, StripHeight + 10);
        _detailRoot = detail.gameObject;
        BuildDetailLeft(detail);
        var midLine = _kitBox(detail, "SplitLine", Theme.Line, 0).rectTransform;
        midLine.anchorMin = new Vector2(InfoSplit, 0); midLine.anchorMax = new Vector2(InfoSplit, 1);
        midLine.offsetMin = new Vector2(-1, 10); midLine.offsetMax = new Vector2(1, -10);
        BuildGainedSkills(detail);

        _emptyPrompt = kit.Label(area, "EmptyPrompt", 32, Kit.Faint, TextAlignmentOptions.Center).gameObject;
        Kit.Fill((RectTransform)_emptyPrompt.transform, 0, 0, 0, StripHeight + 10);
        _emptyPrompt.GetComponent<TextMeshProUGUI>().text = "「+ 追加」から訓練する兵士を選ぶ";
    }

    private void BuildAddChip()
    {
        var kit = _view.UiKit;
        var root = Kit.Node("Add", _memberContent);
        root.sizeDelta = new Vector2(ChipWidth, 116);
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = hit; button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => _picker.Open(_members, -1, SelectionReason, _roster.Capacity(_school)));
        root.gameObject.AddComponent<UiButtonMotion>().Configure(transparentTarget: true);
        var ring = Kit.Place(Kit.Node("Ring", root), new Vector2(.5f, 1), new Vector2(0, -4), new Vector2(ChipPortrait, ChipPortrait)).gameObject.AddComponent<CountryCircleGraphic>();
        ring.Configure(3f, true); ring.color = Theme.Border; ring.raycastTarget = false;
        var plus = kit.Label(ring.transform, "Plus", 44, Theme.Text, TextAlignmentOptions.Center, true);
        Kit.Fill(plus.rectTransform); plus.text = "+";
        var label = kit.Label(root, "Label", 22, Kit.Faint, TextAlignmentOptions.Center);
        Kit.Place(label.rectTransform, new Vector2(.5f, 0), new Vector2(0, 2), new Vector2(ChipWidth, 26));
        label.text = "追加";
        _addChip = root.gameObject;
    }

    private MemberChip CreateMemberChip()
    {
        var kit = _view.UiKit;
        var root = Kit.Node("Member", _memberContent);
        root.sizeDelta = new Vector2(ChipWidth, 116);
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = hit; button.transition = Selectable.Transition.None;
        root.gameObject.AddComponent<UiButtonMotion>().Configure(transparentTarget: true, soundOverride: UiSoundKind.Click);

        var portrait = kit.Portrait(root, "Portrait", ChipPortrait, out var ring);
        var ringGo = (RectTransform)ring.transform;
        Kit.Place(ringGo, new Vector2(.5f, 1), new Vector2(0, -4), new Vector2(ChipPortrait, ChipPortrait));

        var weapon = Kit.Place(Kit.Node("Weapon", ringGo), new Vector2(1, 0), new Vector2(6, -2), new Vector2(30, 30)).gameObject.AddComponent<Image>();
        weapon.preserveAspect = true; weapon.raycastTarget = false;

        var dotGo = Kit.Place(Kit.Node("StatusDot", ringGo), new Vector2(0, 1), new Vector2(-2, 2), new Vector2(20, 20));
        var dot = dotGo.gameObject.AddComponent<Image>();
        dot.sprite = _view.Rounded; dot.type = Image.Type.Sliced; dot.pixelsPerUnitMultiplier = 2f;
        dot.raycastTarget = false;

        var name = kit.Label(root, "Name", 22, Theme.Text, TextAlignmentOptions.Center, true);
        name.enableAutoSizing = true; name.fontSizeMin = 16; name.fontSizeMax = 22;
        name.overflowMode = TextOverflowModes.Ellipsis;
        Kit.Place(name.rectTransform, new Vector2(.5f, 0), new Vector2(0, 2), new Vector2(ChipWidth + 4, 26));

        return new MemberChip { Root = root.gameObject, Button = button, Ring = ring, Portrait = portrait, Weapon = weapon, Dot = dot, Name = name };
    }

    private void BuildDetailLeft(RectTransform detail)
    {
        var kit = _view.UiKit;
        var left = Kit.Node("InfoCol", detail);
        left.anchorMin = Vector2.zero; left.anchorMax = new Vector2(InfoSplit, 1);
        left.offsetMin = Vector2.zero; left.offsetMax = new Vector2(-20, 0);

        var profile = Kit.Node("Profile", left);
        profile.anchorMin = new Vector2(0, 1); profile.anchorMax = Vector2.one; profile.pivot = new Vector2(.5f, 1);
        profile.offsetMin = new Vector2(0, -152); profile.offsetMax = new Vector2(0, -4);

        var artFrame = Kit.Node("ArtFrame", profile);
        artFrame.anchorMin = new Vector2(1, 0); artFrame.anchorMax = Vector2.one; artFrame.pivot = new Vector2(1, .5f);
        artFrame.offsetMin = new Vector2(-156, 0); artFrame.offsetMax = Vector2.zero;
        artFrame.gameObject.AddComponent<RectMask2D>();
        _art = Kit.Node("StandingArt", artFrame).gameObject.AddComponent<Image>();
        _art.raycastTarget = false;
        var placeholder = Kit.Place(Kit.Node("Placeholder", artFrame), new Vector2(.5f, .5f), Vector2.zero, new Vector2(104, 104));
        var pRing = placeholder.gameObject.AddComponent<CountryCircleGraphic>();
        pRing.Configure(3f, true); pRing.color = Theme.Line; pRing.raycastTarget = false;
        var pLabel = kit.Label(placeholder, "Label", 20, Kit.Faint, TextAlignmentOptions.Center);
        Kit.Fill(pLabel.rectTransform); pLabel.text = "立絵なし";
        _artPlaceholder = placeholder.gameObject;
        _artFade = Kit.Node("BottomFade", artFrame).gameObject.AddComponent<RawImage>();
        _artFade.rectTransform.anchorMin = Vector2.zero; _artFade.rectTransform.anchorMax = new Vector2(1, 0);
        _artFade.rectTransform.pivot = new Vector2(.5f, 0);
        _artFade.rectTransform.anchoredPosition = Vector2.zero; _artFade.rectTransform.sizeDelta = new Vector2(0, 32);
        _artFade.color = Theme.Background; _artFade.texture = CountryFormationView.GetArtFadeTexture(); _artFade.raycastTarget = false;

        var info = Kit.Fill(Kit.Node("Info", profile), 0, 0, 164, 0);
        _name = kit.Label(info, "Name", 40, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
        _name.enableAutoSizing = true; _name.fontSizeMin = 26; _name.fontSizeMax = 40;
        _name.overflowMode = TextOverflowModes.Ellipsis;
        Kit.Place(_name.rectTransform, new Vector2(0, 1), new Vector2(4, 0), new Vector2(360, 44));

        _situation = kit.Label(info, "Situation", 22, Theme.AccentText, TextAlignmentOptions.MidlineLeft);
        _situation.enableAutoSizing = true; _situation.fontSizeMin = 18; _situation.fontSizeMax = 22;
        _situation.overflowMode = TextOverflowModes.Ellipsis;
        Kit.Place(_situation.rectTransform, new Vector2(0, 1), new Vector2(4, -44), new Vector2(390, 26));

        var pCaption = kit.Label(info, "PowerCaption", 24, Kit.Faint, TextAlignmentOptions.MidlineLeft);
        Kit.Place(pCaption.rectTransform, new Vector2(0, 1), new Vector2(4, -74), new Vector2(54, 40));
        pCaption.text = "戦力";
        _power = kit.Label(info, "Power", 42, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
        _power.enableAutoSizing = true; _power.fontSizeMin = 24; _power.fontSizeMax = 42;
        _power.overflowMode = TextOverflowModes.Ellipsis;
        Kit.Place(_power.rectTransform, new Vector2(0, 1), new Vector2(60, -70), new Vector2(216, 46));

        _personality = _view.PersonalityTag(info);
        Kit.Place((RectTransform)_personality.transform.parent, new Vector2(0, 1), new Vector2(284, -76), new Vector2(126, 36));

        _cp = kit.Label(info, "CP", 24, Kit.Faint, TextAlignmentOptions.MidlineLeft);
        Kit.Place(_cp.rectTransform, new Vector2(0, 1), new Vector2(4, -118), new Vector2(146, 28));
        var cpBar = kit.Bar(info, "CPBar", out _cpFill);
        Kit.Place(cpBar.rectTransform, new Vector2(0, 1), new Vector2(154, -126), new Vector2(148, 12));

        var stats = Kit.Node("Stats", left);
        stats.anchorMin = Vector2.zero; stats.anchorMax = Vector2.one; stats.pivot = new Vector2(.5f, .5f);
        stats.offsetMin = new Vector2(0, 74); stats.offsetMax = new Vector2(0, -152);

        var radar = Kit.Place(Kit.Node("Radar", stats), new Vector2(0, .5f), new Vector2(96, 12), new Vector2(102, 102));
        _radar = radar.gameObject.AddComponent<CountryRadarGraphic>();
        _radar.color = new Color(1, 1, 1, .28f); _radar.raycastTarget = false;
        for (int i = 0; i < 5; i++)
        {
            var label = kit.Label(radar, StatNames[i], 20, Kit.Faint, TextAlignmentOptions.Center);
            label.text = StatNames[i];
            var point = CountryRadarGraphic.Point(new Rect(-51, -51, 102, 102), i, 1.48f);
            Kit.Place(label.rectTransform, new Vector2(.5f, .5f), point + new Vector2(0, i is 2 or 3 ? 2 : 10), new Vector2(88, 22));
            _statLabels[i] = label;
            _statValues[i] = kit.Label(label.transform, "Value", 22, Theme.Text, TextAlignmentOptions.Center, true);
            Kit.Place(_statValues[i].rectTransform, new Vector2(.5f, 0), new Vector2(0, -21), new Vector2(88, 24));
        }
        CountryFormationView.CreateRadarLegend(kit, stats, new Vector2(0, 0), new Vector2(12, 2), 20, 19);

        _weaponButton = kit.Button(stats, "WeaponSlot", Color.clear, 0);
        var slot = (RectTransform)_weaponButton.transform;
        slot.anchorMin = new Vector2(1, 0); slot.anchorMax = Vector2.one; slot.pivot = new Vector2(1, .5f);
        slot.offsetMin = new Vector2(-232, 0); slot.offsetMax = Vector2.zero;
        var wFrame = kit.Box(slot, "Frame", Theme.Recess, 10).rectTransform;
        Kit.Place(wFrame, new Vector2(.5f, 1), new Vector2(0, -14), new Vector2(106, 106));
        _emptyWeaponRing = Kit.Fill(Kit.Node("Empty", wFrame), 14, 14, 14, 14).gameObject.AddComponent<CountryCircleGraphic>();
        _emptyWeaponRing.Configure(3f, true); _emptyWeaponRing.color = Theme.Border; _emptyWeaponRing.raycastTarget = false;
        _weaponIcon = Kit.Place(Kit.Node("Icon", wFrame), new Vector2(.5f, .5f), Vector2.zero, new Vector2(82, 82)).gameObject.AddComponent<Image>();
        _weaponIcon.preserveAspect = true; _weaponIcon.raycastTarget = false;
        var change = Kit.Slant(wFrame, "Change", Theme.Face, 8).rectTransform;
        Kit.Place(change, new Vector2(1, 0), new Vector2(8, -8), new Vector2(44, 34));
        var arrow = kit.Label(change, "Label", 22, Theme.Ink, TextAlignmentOptions.Center, true);
        Kit.Fill(arrow.rectTransform); arrow.text = "⇄";
        _weaponChangeBadge = change.gameObject;
        _weaponName = kit.Label(slot, "Name", 25, Theme.Text, TextAlignmentOptions.Center, true);
        _weaponName.enableAutoSizing = true; _weaponName.fontSizeMin = 18; _weaponName.fontSizeMax = 25;
        Kit.Place(_weaponName.rectTransform, new Vector2(.5f, 1), new Vector2(0, -128), new Vector2(220, 32));
        _weaponBonus = kit.Label(slot, "Bonus", 21, Kit.Faint, TextAlignmentOptions.Center);
        _weaponBonus.enableAutoSizing = true; _weaponBonus.fontSizeMin = 16; _weaponBonus.fontSizeMax = 21;
        Kit.Place(_weaponBonus.rectTransform, new Vector2(.5f, 1), new Vector2(0, -162), new Vector2(220, 28));
        var durability = kit.Bar(slot, "Durability", out _durabilityFill, 12);
        Kit.Place(durability.rectTransform, new Vector2(.5f, 1), new Vector2(0, -196), new Vector2(150, 12));
        _weaponButton.onClick.AddListener(() => { if (_selectedSoldier >= 0) _weapons.Open(_selectedSoldier); });

        var actions = Kit.Node("Actions", left);
        actions.anchorMin = Vector2.zero; actions.anchorMax = new Vector2(1, 0); actions.pivot = new Vector2(.5f, 0);
        actions.offsetMin = new Vector2(4, 6); actions.offsetMax = new Vector2(0, 66);
        var aLayout = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
        aLayout.spacing = 16; aLayout.childControlWidth = aLayout.childControlHeight = true;
        aLayout.childForceExpandWidth = aLayout.childForceExpandHeight = true;
        _swapButton = kit.Button(actions, "Primary", Theme.Face);
        kit.Caption(_swapButton, "⇄ 入れ替え", 28, Theme.Ink);
        _swapButton.onClick.AddListener(() => { if (_selectedSoldier >= 0) _picker.Open(_members, _selectedSoldier, SelectionReason, _roster.Capacity(_school)); });
        _removeButton = kit.Button(actions, "Secondary", Theme.Selected);
        kit.Caption(_removeButton, "外す", 28, Theme.Error);
        _removeButton.onClick.AddListener(() => { if (_selectedSoldier >= 0) { _drafts[_school].Remove(_selectedSoldier); Refresh(); Changed?.Invoke(); } });
    }

    private void BuildGainedSkills(RectTransform detail)
    {
        var kit = _view.UiKit;
        var right = Kit.Node("SkillsCol", detail);
        right.anchorMin = new Vector2(InfoSplit, 0); right.anchorMax = Vector2.one;
        right.offsetMin = new Vector2(20, 0); right.offsetMax = Vector2.zero;

        var head = Kit.Node("Header", right);
        head.anchorMin = new Vector2(0, 1); head.anchorMax = Vector2.one; head.pivot = new Vector2(.5f, 1);
        head.offsetMin = new Vector2(0, -52); head.offsetMax = new Vector2(0, -6);
        var caption = kit.Label(head, "Title", 28, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
        Kit.Fill(caption.rectTransform, 0, 0, 148, 0);
        caption.text = "今回の訓練で覚えるスキル";

        var badgeBg = kit.Box(head, "CountBadge", new Color(Kit.Gain.r, Kit.Gain.g, Kit.Gain.b, 0.22f), 12);
        Kit.Place(badgeBg.rectTransform, new Vector2(1, .5f), new Vector2(-18, 0), new Vector2(132, 36));
        _gainedBadge = kit.Label(badgeBg.transform, "Text", 22, Kit.Gain, TextAlignmentOptions.Center, true);
        Kit.Fill(_gainedBadge.rectTransform, 8, 0, 8, 0);

        var scroll = kit.Scroll(right, "SkillsList", out _gainedContent);
        Kit.Fill((RectTransform)scroll.transform, 0, 8, 0, 56);
    }

    private Image _kitBox(Transform parent, string name, Color color, float radius)
        => _view.UiKit.Box(parent, name, color, radius);

    private RectTransform Line(float height)
    {
        var line = Kit.Node("Line", _lessons);
        line.sizeDelta = new Vector2(0, height);
        return line;
    }

    private void RefreshLessons(CountrySchoolDefinition school, int level)
    {
        var start = StartDate;
        _title.text = $"{(start.MonthIndex == _roster.Today.MonthIndex ? "今月" : "来月")} {start.Month}月の訓練";
        _level.text = $"Lv.{level}";
        _period.text = $"{start} → <color=#{ColorUtility.ToHtmlStringRGB(Theme.AccentText)}>{start.AddMonths(2)} 完了</color>";
        var bonus = CountryFormationView.Values(school.BonusAt(level));
        for (int i = 0; i < _growth.Count; i++)
        {
            _growth[i].Root.SetActive(bonus[i] > 0);
            _growth[i].Value.text = $"+{bonus[i]}<size=64%>%</size>";
        }
        if (_lessonKey == (_school, level)) return;
        _lessonKey = (_school, level);
        foreach (var item in _skillItems) { item.SetActive(false); if (Application.isPlaying) Destroy(item); else DestroyImmediate(item); }
        _skillItems.Clear();
        Weapon(school.FirstWeapon, school.FirstSkills);
        Weapon(school.SecondWeapon, school.SecondSkills);

        void Weapon(WeaponKind kind, SkillId[] skills)
        {
            var kit = _view.UiKit;
            var head = Line(48);
            _skillItems.Add(head.gameObject);
            var icon = Kit.Place(Kit.Node("Icon", head), new Vector2(0, .5f), new Vector2(24, 0), new Vector2(48, 48)).gameObject.AddComponent<Image>();
            icon.sprite = _view.WeaponIcon(kind); icon.preserveAspect = true; icon.raycastTarget = false;
            var name = kit.Label(head, "Weapon", 32, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
            Kit.Fill(name.rectTransform, 88, 0, 0, 0); name.text = CountryRoster.WeaponName(kind);
            for (int i = 0; i < skills.Length; i++)
            {
                var id = skills[i];
                if (id == SkillId.None) continue;
                bool open = i < level;
                var button = kit.Button(_lessons, "Skill", Color.clear, 0);
                ((RectTransform)button.transform).sizeDelta = new Vector2(0, 68);
                _skillItems.Add(button.gameObject);
                var mark = Kit.Slant(button.transform, "Mark", open ? Theme.Accent : Kit.Track, 8);
                Kit.Place(mark.rectTransform, new Vector2(0, .5f), new Vector2(88, 0), new Vector2(12, 44));
                var skill = kit.Label(button.transform, "Name", 32, open ? Theme.Text : Kit.Faint);
                Kit.Fill(skill.rectTransform, 120, 0, 152, 0); skill.overflowMode = TextOverflowModes.Ellipsis; skill.text = Data.SkillName(id);
                var state = kit.Label(button.transform, "State", 28, open ? Theme.AccentText : Kit.Faint, TextAlignmentOptions.MidlineRight);
                Kit.Fill(state.rectTransform, 0, 0, 40, 0); state.text = open ? "›" : $"学校Lv.{i + 1}";
                button.onClick.AddListener(() => ShowSkill(id));
            }
        }
    }

    private void ShowSkill(SkillId id)
    {
        var ability = CombatSkillFactory.Create(id);
        _confirmation.ShowDetails(Data.SkillName(id), $"{ability?.EffectDescription}\n{ability?.PowerDescription}");
    }

    public void Refresh()
    {
        if (_roster == null) return;
        for (int i = 0; i < _schools.Length; i++) Theme.SelectTab(_schools[i], i == _school);
        var school = Data.Schools[_school];
        int level = _roster.SchoolLevel(_school);
        _members.Clear();
        _members.AddRange(Enumerable.Range(0, _roster.Soldiers.Count).Where(id => _roster.Soldiers[id].Training?.School == _school));
        _members.AddRange(_drafts[_school]);
        if (!_members.Contains(_selectedSoldier)) _selectedSoldier = _members.Count > 0 ? _members[0] : -1;
        int capacity = _roster.Capacity(_school);
        _view.CanAdd = _members.Count < capacity;
        RefreshMemberStrip(capacity);
        RefreshMemberDetail(level);
        RefreshSeats();
        RefreshLessons(school, level);
        RefreshActions();
    }

    private void RefreshMemberStrip(int capacity)
    {
        while (_chips.Count < _members.Count) _chips.Add(CreateMemberChip());
        for (int i = 0; i < _chips.Count; i++)
        {
            bool shown = i < _members.Count;
            _chips[i].Root.SetActive(shown);
            if (!shown) continue;
            int soldier = _members[i];
            var def = Data.Soldiers[soldier];
            var chip = _chips[i];
            bool selected = soldier == _selectedSoldier;
            chip.Portrait.sprite = def.Icon;
            chip.Name.text = def.Name;
            chip.Name.color = selected ? Theme.AccentText : Theme.Text;
            chip.Ring.color = selected ? Theme.Accent : Theme.Border;
            int weapon = _roster.EquippedWeapon(soldier);
            bool armed = _roster.IsUsableWeapon(weapon);
            chip.Weapon.enabled = armed;
            chip.Weapon.sprite = armed ? _view.WeaponIcon(_roster.Weapon(weapon).Kind) : null;
            var training = _roster.Soldiers[soldier].Training;
            bool fixedTraining = training != null;
            chip.Dot.enabled = fixedTraining;
            if (fixedTraining) chip.Dot.color = _roster.IsTraining(soldier) ? Kit.Ally : Theme.Accent;
            chip.Button.onClick.RemoveAllListeners();
            chip.Button.onClick.AddListener(() => { _selectedSoldier = soldier; Refresh(); });
            chip.Root.transform.SetSiblingIndex(i);
        }
        _addChip.SetActive(_members.Count < capacity);
        _addChip.transform.SetAsLastSibling();
    }

    private void RefreshMemberDetail(int level)
    {
        bool hasSelection = _selectedSoldier >= 0;
        _detailRoot.SetActive(hasSelection);
        _emptyPrompt.SetActive(!hasSelection);
        if (!hasSelection) return;

        int soldier = _selectedSoldier;
        var def = Data.Soldiers[soldier];
        var state = _roster.Soldiers[soldier];
        ShowArt(def);
        _name.text = def.Name;
        string situation = Situation(soldier);
        _situation.gameObject.SetActive(!string.IsNullOrEmpty(situation));
        _situation.text = situation ?? "";
        CountryFormationView.SetPersonality(_personality, state.Personality);
        int maxCP = _roster.MaxCP(soldier);
        _cp.text = $"CP {state.CP}/{maxCP}";
        Kit.SetBar(_cpFill, maxCP > 0 ? state.CP / (float)maxCP : 0);

        int weapon = _roster.EquippedWeapon(soldier);
        bool armed = _roster.IsUsableWeapon(weapon);
        var kind = armed ? _roster.Weapon(weapon).Kind : WeaponKind.Unarmed;
        var stats = _roster.BattleStats(soldier, weapon);
        var projection = Projection(soldier);
        if (!armed) _power.text = "-";
        else
        {
            int power = CountryCombatPower.Of(stats, kind);
            _power.text = projection is { } after && CountryCombatPower.Of(after, kind) != power
                ? $"{power}<size=28><color=#{ColorUtility.ToHtmlStringRGBA(Kit.Faint)}>→</color></size><color=#{ColorUtility.ToHtmlStringRGB(Kit.Gain)}>{CountryCombatPower.Of(after, kind)}</color>"
                : power.ToString();
        }

        var values = CountryFormationView.Values(stats);
        var series = new List<CountryRadarGraphic.Series>(_view.BuildRadarSeries(soldier));
        if (projection.HasValue)
            series.Add(new CountryRadarGraphic.Series(_view.Normalized(projection.Value), Kit.Gain, Color.clear, true));
        _radar.Show(series.ToArray());
        var projected = projection.HasValue ? CountryFormationView.Values(projection.Value) : null;
        for (int i = 0; i < 5; i++)
        {
            bool used = CountryFormationView.UsesStat(kind, i);
            bool changed = projected != null && projected[i] != values[i];
            _statLabels[i].color = used ? Kit.Faint : Kit.Unused;
            _statValues[i].color = used ? Theme.Text : Kit.Unused;
            _statValues[i].text = !changed ? values[i].ToString()
                : $"<color=#{ColorUtility.ToHtmlStringRGB(Kit.Gain)}>{projected[i]}</color>";
        }

        _weaponButton.gameObject.SetActive(true);
        _weaponButton.interactable = state.Expedition == null;
        _weaponButton.transform.Find("Frame").GetComponent<Graphic>().color = _weaponButton.interactable ? Theme.Recess : new Color(Theme.Recess.r, Theme.Recess.g, Theme.Recess.b, .72f);
        _weaponChangeBadge.SetActive(_weaponButton.interactable);
        _emptyWeaponRing.enabled = !armed;
        _weaponIcon.sprite = armed ? _view.WeaponIcon(kind) : null;
        _weaponIcon.enabled = armed;
        _weaponName.text = armed ? _roster.Weapon(weapon).Name : "武器なし";
        _weaponName.color = armed ? Theme.Text : Kit.Loss;
        _weaponBonus.text = armed ? CountryFormationView.Bonus(_roster.Weapon(weapon).Bonus) : "";
        _durabilityFill.transform.parent.gameObject.SetActive(armed);
        if (armed) CountryFormationView.Durability(_durabilityFill, _roster.Durability(weapon), _roster.Weapon(weapon).MaxDurability);

        var training = state.Training;
        int skillSchool = training?.School ?? _school;
        int skillLevel = training?.Level ?? level;
        RefreshGainedSkills(soldier, skillSchool, skillLevel);
    }

    private void ShowArt(CountrySoldierDefinition definition)
    {
        var art = definition.StandingArt;
        _art.enabled = art != null;
        _artPlaceholder.SetActive(art == null);
        _artFade.enabled = art != null;
        if (art == null) return;
        _art.sprite = art;
        var bounds = definition.StandingArtBounds.width > 0 ? definition.StandingArtBounds : new Rect(0, 0, 1, 1);
        float width = Mathf.Min(320f, 148f / bounds.width);
        float height = width * art.rect.height / art.rect.width;
        Kit.Place(_art.rectTransform, new Vector2(.5f, 1),
            new Vector2((.5f - bounds.center.x) * width, (1f - bounds.yMax) * height - 4f), new Vector2(width, height));
    }

    private void RefreshGainedSkills(int soldier, int schoolIndex, int schoolLevel)
    {
        var state = _roster.Soldiers[soldier];
        var school = Data.Schools[schoolIndex];
        var allSkills = new List<SkillId>();
        AddSkills(school.FirstSkills);
        AddSkills(school.SecondSkills);

        void AddSkills(SkillId[] slots)
        {
            for (int i = 0; i < Math.Min(schoolLevel, slots.Length); i++)
            {
                var id = slots[i];
                if (id != SkillId.None && !allSkills.Contains(id) && Data.Skills != null && Data.Skills.TryGetDefinition(id, out _))
                    allSkills.Add(id);
            }
        }

        var newlyLearned = allSkills.Where(id => !state.Learned.Contains(id)).ToList();
        var alreadyLearned = allSkills.Where(id => state.Learned.Contains(id)).ToList();
        _gainedBadge.text = newlyLearned.Count > 0 ? $"+{newlyLearned.Count} 習得" : "習得増なし";
        _gainedBadge.color = newlyLearned.Count > 0 ? Kit.Gain : Kit.Faint;
        _gainedBadge.transform.parent.GetComponent<Graphic>().color = newlyLearned.Count > 0
            ? new Color(Kit.Gain.r, Kit.Gain.g, Kit.Gain.b, 0.22f)
            : new Color(1f, 1f, 1f, 0.08f);

        var key = (soldier, schoolIndex, schoolLevel);
        if (_gainedKey == key) return;
        _gainedKey = key;

        foreach (var item in _gainedItems) { item.SetActive(false); item.transform.SetParent(null, false); if (Application.isPlaying) Destroy(item); else DestroyImmediate(item); }
        _gainedItems.Clear();

        var kit = _view.UiKit;
        if (newlyLearned.Count == 0)
        {
            var empty = kit.Label(AddGainedNode(56), "None", 24, Kit.Faint, TextAlignmentOptions.MidlineLeft);
            Kit.Fill(empty.rectTransform, 8, 0, 8, 0);
            empty.text = "新しく覚えるスキルはない";
        }
        else
        {
            foreach (var id in newlyLearned) AddNewSkillCard(id);
        }

        if (alreadyLearned.Count > 0)
        {
            var cap = kit.Label(AddGainedNode(40), "LearnedCaption", 22, Kit.Faint, TextAlignmentOptions.MidlineLeft);
            Kit.Fill(cap.rectTransform, 4, 4, 0, 0);
            cap.text = $"習得済み（{alreadyLearned.Count}）";
            foreach (var id in alreadyLearned) AddLearnedSkillRow(id);
        }
    }

    private RectTransform AddGainedNode(float height)
    {
        var node = Kit.Node("SkillItem", _gainedContent);
        node.sizeDelta = new Vector2(0, height);
        node.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        _gainedItems.Add(node.gameObject);
        return node;
    }

    private void AddNewSkillCard(SkillId id)
    {
        var kit = _view.UiKit;
        Data.Skills.TryGetDefinition(id, out var def);
        var ability = CombatSkillFactory.Create(id);
        string desc = ability?.EffectDescription ?? "";
        string power = ability?.PowerDescription ?? "";
        string summary = !string.IsNullOrEmpty(desc) && !string.IsNullOrEmpty(power) ? $"{desc}（{power}）" : desc + power;
        float height = string.IsNullOrEmpty(summary) ? 64 : 102;

        var card = AddGainedNode(height);
        var bg = kit.Box(card, "Face", Theme.Panel, 10);
        Kit.Fill(bg.rectTransform, 0, 3, 18, 3);
        bg.raycastTarget = true;
        var button = card.gameObject.AddComponent<Button>();
        button.targetGraphic = bg; button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => ShowSkill(id));
        card.gameObject.AddComponent<UiButtonMotion>().Configure(transparentTarget: false);

        var accent = kit.Box(bg.transform, "Accent", Kit.Gain, 3).rectTransform;
        accent.anchorMin = Vector2.zero; accent.anchorMax = new Vector2(0, 1); accent.pivot = new Vector2(0, .5f);
        accent.offsetMin = new Vector2(0, 8); accent.offsetMax = new Vector2(6, -8);

        var icon = Kit.Place(Kit.Node("Icon", bg.transform), new Vector2(0, 1), new Vector2(18, -10), new Vector2(38, 38)).gameObject.AddComponent<Image>();
        icon.sprite = _view.WeaponIcon(def.RequiredWeaponKind); icon.preserveAspect = true; icon.raycastTarget = false;

        var name = kit.Label(bg.transform, "Name", 26, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
        name.enableAutoSizing = true; name.fontSizeMin = 20; name.fontSizeMax = 26;
        name.overflowMode = TextOverflowModes.Ellipsis;
        Kit.Place(name.rectTransform, new Vector2(0, 1), new Vector2(64, -10), new Vector2(340, 36));
        name.text = Data.SkillName(id);

        var pill = kit.Box(bg.transform, "NewBadge", new Color(Kit.Gain.r, Kit.Gain.g, Kit.Gain.b, 0.22f), 8);
        Kit.Place(pill.rectTransform, new Vector2(1, 1), new Vector2(-12, -13), new Vector2(80, 28));
        var pillLabel = kit.Label(pill.transform, "Text", 18, Kit.Gain, TextAlignmentOptions.Center, true);
        Kit.Fill(pillLabel.rectTransform); pillLabel.text = "+習得";

        if (!string.IsNullOrEmpty(summary))
        {
            var body = kit.Label(bg.transform, "Desc", 20, Theme.Muted, TextAlignmentOptions.MidlineLeft);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.enableAutoSizing = true; body.fontSizeMin = 16; body.fontSizeMax = 20;
            body.overflowMode = TextOverflowModes.Ellipsis;
            body.rectTransform.anchorMin = Vector2.zero; body.rectTransform.anchorMax = Vector2.one;
            body.rectTransform.offsetMin = new Vector2(64, 8); body.rectTransform.offsetMax = new Vector2(-14, -46);
            body.text = summary;
        }
    }

    private void AddLearnedSkillRow(SkillId id)
    {
        var kit = _view.UiKit;
        Data.Skills.TryGetDefinition(id, out var def);
        var row = AddGainedNode(44);
        var bg = kit.Box(row, "Hit", Color.clear, 6);
        Kit.Fill(bg.rectTransform); bg.raycastTarget = true;
        var button = row.gameObject.AddComponent<Button>();
        button.targetGraphic = bg; button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => ShowSkill(id));
        row.gameObject.AddComponent<UiButtonMotion>().Configure(transparentTarget: true);

        var icon = Kit.Place(Kit.Node("Icon", row), new Vector2(0, .5f), new Vector2(14, 0), new Vector2(32, 32)).gameObject.AddComponent<Image>();
        icon.sprite = _view.WeaponIcon(def.RequiredWeaponKind); icon.preserveAspect = true;
        icon.color = new Color(1, 1, 1, 0.45f); icon.raycastTarget = false;

        var name = kit.Label(row, "Name", 24, Kit.Faint, TextAlignmentOptions.MidlineLeft);
        name.overflowMode = TextOverflowModes.Ellipsis;
        Kit.Fill(name.rectTransform, 56, 0, 124, 0); name.text = Data.SkillName(id);

        var tag = kit.Label(row, "Tag", 20, Kit.Unused, TextAlignmentOptions.MidlineRight);
        Kit.Fill(tag.rectTransform, 0, 0, 26, 0); tag.text = "習得済み";
    }

    private void RefreshSeats()
    {
        string faint = ColorUtility.ToHtmlStringRGBA(Kit.Faint);
        for (int school = 0; school < _seats.Length; school++)
        {
            var item = _seats[school];
            int capacity = _roster.Capacity(school), fixedCount = _roster.TrainingCount(school), total = fixedCount + _drafts[school].Count;
            float step = Mathf.Min(24f, capacity > 0 ? 148f / capacity : 24f);
            float seatWidth = Mathf.Max(10f, step - 4f);
            while (item.Seats.childCount < capacity) Kit.Slant(item.Seats, "Seat", Kit.Track, 8);
            for (int i = 0; i < item.Seats.childCount; i++)
            {
                var seat = (CountrySlantGraphic)item.Seats.GetChild(i).GetComponent<Graphic>();
                seat.gameObject.SetActive(i < capacity);
                Kit.Place(seat.rectTransform, new Vector2(0, .5f), new Vector2(i * step, 0), new Vector2(seatWidth, 36));
                seat.color = i < fixedCount ? Kit.Ally : i < total ? Theme.Accent : Kit.Track;
            }
            item.Count.rectTransform.anchoredPosition = new Vector2(72 + capacity * step + 8, 0);
            item.Count.text = $"{total}<color=#{faint}>/{capacity}</color>";
            item.Line.enabled = school == _school;
        }
    }

    private void RefreshActions()
    {
        bool draft = _drafts[_school].Contains(_selectedSoldier);
        _swapButton.interactable = draft;
        _removeButton.interactable = draft;
    }

    private string Situation(int soldier)
    {
        if (soldier < 0 || soldier >= _roster.Soldiers.Count) return null;
        var training = _roster.Soldiers[soldier].Training;
        if (training != null)
        {
            return _roster.IsTraining(soldier)
                ? $"訓練中（{training.Due.Month}/{training.Due.Day} 完了予定）"
                : $"来月の訓練を予約済み（{training.Start.Month}/{training.Start.Day} 開始）";
        }
        return _drafts[_school].Contains(soldier) ? "訓練候補として選択中" : null;
    }

    private CountrySoldierStats? Projection(int soldier)
    {
        var training = _roster.Soldiers[soldier].Training;
        int weapon = _roster.EquippedWeapon(soldier);
        if (training != null) return _roster.BattleStats(soldier, weapon, training.School, training.Level);
        return _drafts[_school].Contains(soldier) ? _roster.BattleStats(soldier, weapon, _school, _roster.SchoolLevel(_school)) : null;
    }

    private string SelectionReason(int id)
    {
        var soldier = _roster.Soldiers[id];
        if (soldier.CP == 0) return "復活待ち";
        if (soldier.Expedition != null) return "遠征中";
        if (soldier.Training != null) return _roster.IsTraining(id) ? "訓練中" : "訓練予約済み";
        if (_drafts.Where((_, school) => school != _school).Any(draft => draft.Contains(id))) return "他校で選択中";
        return "";
    }

    private void Choose(int replace, int soldier)
    {
        var draft = _drafts[_school];
        if (SelectionReason(soldier).Length > 0) return;
        int index = draft.IndexOf(replace);
        if (index >= 0) draft[index] = soldier;
        else if (replace < 0 && _members.Count < _roster.Capacity(_school)) draft.Add(soldier);
        else return;
        _selectedSoldier = soldier;
        _gainedKey = (-1, -1, -1);
        Refresh(); Changed?.Invoke();
    }

    public bool ValidateDrafts(out string reason)
    {
        reason = "";
        var seen = new HashSet<int>();
        for (int school = 0; school < _drafts.Length; school++)
        {
            if (_drafts[school].Count + _roster.TrainingCount(school) > _roster.Capacity(school))
            { reason = "学校の定員を超えている"; return false; }
            foreach (int id in _drafts[school])
                if (!seen.Add(id) || !_roster.CanTrain(id))
                { reason = "訓練できない兵士が含まれている"; return false; }
        }
        return true;
    }

    internal string DraftSummary()
    {
        if (_drafts == null) return string.Empty;
        var lines = new List<string>();
        for (int school = 0; school < _drafts.Length; school++)
        {
            if (_drafts[school].Count == 0) continue;
            string names = string.Join("、", _drafts[school].Select(id => Data.Soldiers[id].Name));
            lines.Add($"{Data.Schools[school].Name}　{names}");
        }
        return string.Join("\n", lines);
    }

    public bool CommitDrafts(out string reason)
    {
        if (!ValidateDrafts(out reason)) return false;
        var selections = _drafts.Select(draft => draft.ToArray()).ToArray();
        for (int school = 0; school < selections.Length; school++)
            if (selections[school].Length > 0 && !_roster.TryStartTraining(school, selections[school], out reason)) return false;
        foreach (var draft in _drafts) draft.Clear();
        return true;
    }

    public void ClearDrafts()
    {
        if (_drafts == null) return;
        foreach (var draft in _drafts) draft.Clear();
    }

    public void ConfirmStart()
    {
        if (!CanStart) return;
        int school = _school; int[] ids = _drafts[school].ToArray();
        var start = _roster.Today.PlanningStart;
        bool reservation = start.CompareTo(_roster.Today) > 0;
        string names = string.Join("、", ids.Select(id => Data.Soldiers[id].Name));
        string notice = reservation ? "予約を確定すると、開始前でも変更・キャンセルはできない。\n開始日までは出撃可能。開始前にCP0になると予約解除。\n" : "";
        var unchanged = ids.Where(id => _roster.Soldiers[id].BestSchoolLevel(school) >= _roster.SchoolLevel(school))
            .Select(id => Data.Soldiers[id].Name).ToArray();
        if (unchanged.Length > 0) notice += $"{string.Join("、", unchanged)}の能力は今回の訓練では上がらない。\n";
        _confirmation.Show(reservation ? "来月の訓練を予約" : "2か月の訓練を開始", $"{Data.Schools[school].Name} Lv.{_roster.SchoolLevel(school)}\n{names}\n\n開始 {start} → 完了 {start.AddMonths(2)}\n{notice}訓練中は出撃できず、途中変更・キャンセルもできない。", reservation ? "訓練を予約" : "訓練を開始", () => {
            if (_roster.TryStartTraining(school, ids, out _)) { _drafts[school].Clear(); _schools[school].Select(); }
            Refresh(); Changed?.Invoke();
        });
    }
    public void CloseConfirmation() { _confirmation.Close(); _picker?.Close(); _weapons?.Close(); }
    private void RosterChanged()
    {
        foreach (var draft in _drafts) draft.RemoveAll(id => !_roster.CanTrain(id));
        _gainedKey = (-1, -1, -1);
        Refresh(); Changed?.Invoke();
    }
    private void OnEnable()
    {
        if (Footer != null) Footer.gameObject.SetActive(true);
        if (_roster != null) { _roster.Changed += RosterChanged; _gainedKey = (-1, -1, -1); Refresh(); }
    }
    private void OnDisable()
    {
        if (Footer != null) Footer.gameObject.SetActive(false);
        if (_roster != null) _roster.Changed -= RosterChanged;
        CloseConfirmation();
    }
}
