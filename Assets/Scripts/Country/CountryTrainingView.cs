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
    private SchoolSeats[] _seats;
    public RectTransform Footer { get; private set; }
    private const float LeftWidth = 520, Gap = 40, SchoolTab = 248;
    private static readonly string[] StatNames = { "HP", "STR", "INT", "FAI", "AGI" };
    private TextMeshProUGUI _title, _level, _period;
    private RectTransform _lessons;
    private readonly List<(GameObject Root, TextMeshProUGUI Value)> _growth = new();
    private readonly List<GameObject> _skillItems = new();
    private (int, int) _lessonKey = (-1, -1);
    private readonly List<int> _members = new();
    private int _school;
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
        _view.SetActions("⇄ 入れ替え", "外す");
        _view.Status = Status;
        _view.Projection = Projection;
        _view.Situation = Situation;
        _view.AddRequested += () => _picker.Open(_members, -1, SelectionReason, _roster.Capacity(_school));
        _view.PrimaryRequested += soldier => _picker.Open(_members, soldier, SelectionReason, _roster.Capacity(_school));
        _view.SecondaryRequested += soldier => { _drafts[_school].Remove(soldier); Refresh(); Changed?.Invoke(); };
        _view.SelectionChanged += RefreshActions;
        var window = GetComponentInParent<Canvas>().transform;
        _picker = new CountryMemberSheet(_view, window);
        _picker.Chosen += Choose;
        _weapons = new CountryWeaponSheet(_view, window);
        _weapons.Equip += (soldier, weapon) => _roster.TryEquip(soldier, weapon);
        _view.WeaponRequested += soldier => _weapons.Open(soldier);
        BuildSchoolStrip();
        BuildFooter(footer);
        BuildLessons();
        if (isActiveAndEnabled) _roster.Changed += RosterChanged;
        Refresh();
    }

    private void BuildSchoolStrip()
    {
        var kit = _view.UiKit;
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
            var seats = Kit.Place(Kit.Node("Seats", button.transform), new Vector2(0, .5f), new Vector2(80, 0), new Vector2(7 * 26, 36));
            var count = kit.Label(button.transform, "Count", 30, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
            Kit.Place(count.rectTransform, new Vector2(0, .5f), Vector2.zero, new Vector2(80, 48));
            var line = Kit.Node("Selected", button.transform).gameObject.AddComponent<Image>();
            line.color = Theme.Accent; line.raycastTarget = false;
            line.rectTransform.anchorMin = Vector2.zero; line.rectTransform.anchorMax = new Vector2(1, 0);
            line.rectTransform.offsetMin = new Vector2(8, 6); line.rectTransform.offsetMax = new Vector2(-8, 10);
            _seats[i] = new SchoolSeats { Seats = seats, Count = count, Line = line };
        }
        Footer.gameObject.SetActive(isActiveAndEnabled);
    }

    private void SelectSchool(int id) { _school = id; Refresh(); Changed?.Invoke(); }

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
        var cells = Line(88);
        var layout = cells.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(24, 0, 0, 0); layout.spacing = 16;
        layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = false;
        for (int i = 0; i < StatNames.Length; i++)
        {
            var cell = Kit.Node(StatNames[i], cells);
            cell.gameObject.AddComponent<LayoutElement>().preferredWidth = 140;
            var name = kit.Label(cell, "Stat", 28, Kit.Faint);
            Kit.Place(name.rectTransform, new Vector2(0, 1), Vector2.zero, new Vector2(140, 36)); name.text = StatNames[i];
            var value = kit.Label(cell, "Value", 44, Kit.Gain, TextAlignmentOptions.MidlineLeft, true);
            Kit.Place(value.rectTransform, new Vector2(0, 0), Vector2.zero, new Vector2(140, 52));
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
            _growth[i].Value.text = $"+{bonus[i]}<size=28>%</size>";
        }
        if (_lessonKey == (_school, level)) return;
        _lessonKey = (_school, level);
        foreach (var item in _skillItems) Destroy(item);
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
                Kit.Fill(skill.rectTransform, 120, 0, 0, 0); skill.text = Data.SkillName(id);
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
        int capacity = _roster.Capacity(_school);
        _view.CanAdd = _members.Count < capacity;
        _view.Show(_members);
        RefreshSeats();
        RefreshLessons(school, level);
        RefreshActions();
    }

    private void RefreshSeats()
    {
        string faint = ColorUtility.ToHtmlStringRGBA(Kit.Faint);
        for (int school = 0; school < _seats.Length; school++)
        {
            var item = _seats[school];
            int capacity = _roster.Capacity(school), fixedCount = _roster.TrainingCount(school), total = fixedCount + _drafts[school].Count;
            while (item.Seats.childCount < capacity) Kit.Slant(item.Seats, "Seat", Kit.Track, 8);
            for (int i = 0; i < item.Seats.childCount; i++)
            {
                var seat = (CountrySlantGraphic)item.Seats.GetChild(i).GetComponent<Graphic>();
                seat.gameObject.SetActive(i < capacity);
                Kit.Place(seat.rectTransform, new Vector2(0, .5f), new Vector2(i * 26, 0), new Vector2(22, 36));
                seat.color = i < fixedCount ? Kit.Ally : i < total ? Theme.Accent : Kit.Track;
            }
            item.Count.rectTransform.anchoredPosition = new Vector2(80 + capacity * 26 + 8, 0);
            item.Count.text = $"{total}<color=#{faint}>/{capacity}</color>";
            item.Line.enabled = school == _school;
        }
    }

    private void RefreshActions()
    {
        bool draft = _drafts[_school].Contains(_view.Selected);
        _view.SetActionsInteractable(draft, draft);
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

    private string Status(int soldier)
    {
        var training = _roster.Soldiers[soldier].Training;
        if (training == null) return "";
        var date = _roster.IsTraining(soldier) ? training.Due : training.Start;
        return $"{date.Month}/{date.Day} {(_roster.IsTraining(soldier) ? "完了" : "開始")}";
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
        Refresh(); _view.Select(soldier); Changed?.Invoke();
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
        Refresh(); Changed?.Invoke();
    }
    private void OnEnable()
    {
        if (Footer != null) Footer.gameObject.SetActive(true);
        if (_roster != null) { _roster.Changed += RosterChanged; Refresh(); }
    }
    private void OnDisable()
    {
        if (Footer != null) Footer.gameObject.SetActive(false);
        if (_roster != null) _roster.Changed -= RosterChanged;
        CloseConfirmation();
    }
}
