using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Kit = CountryUiKit;
using Theme = CountryGovernmentTheme;

public sealed class CountryFormationView : MonoBehaviour
{
    public const int MaxMembers = 26;
    public const float Margin = 24;
    private const float TopHeight = 128, DetailWidth = 640, RowHeight = 104, HeaderHeight = 64, ActionHeight = 88, ArtHeight = 176, ArtWidth = 224, ArtRightMargin = 12, TagHeight = 40;
    private const float PortraitSize = 88, NameFontSize = 32, TablePaddingRight = 8, ColumnSpacing = 4, ScrollbarReserve = 32, WeaponIconSize = 44, WeaponIconSpacing = 8;
    private static readonly string[] StatNames = { "HP", "STR", "INT", "FAI", "AGI" };
    private static readonly string[] SortNames = { "戦力", "HP", "STR", "INT", "FAI", "AGI", "CP" };

    [SerializeField] private CountryRosterData _data;
    [SerializeField] private TMP_FontAsset _font;
    [SerializeField] private Sprite _rounded;
    [SerializeField] private Sprite[] _weaponIcons = new Sprite[6];

    private Kit _kit;
    private CountryRoster _roster;
    private RectTransform _top, _body, _rowsContent, _skills, _detailScroll, _actions;
    private ScrollRect _rows;
    private readonly List<Row> _rowViews = new();
    private readonly List<SkillLine> _skillLines = new();
    private Button _add, _empty, _auto, _weapon, _primary, _secondary;
    private TextMeshProUGUI _none, _primaryLabel, _secondaryLabel, _allyPower, _enemyPower, _verdict, _skillNote;
    private RectTransform _enemies, _allies, _gauge, _detail, _table, _tableContent, _header, _rule, _allyFill, _enemyFill, _verdictBadge;
    private float _soldierColumnWidth = 328;
    private Vector2 _fittedTableSize;
    private float _fittedScale = -1;
    private bool _fittedCompact, _fittedLedger, _fittedScrollbar;
    private readonly List<Image> _enemyChips = new();
    private readonly List<Image> _allyChips = new();
    private readonly List<CountryCircleGraphic> _allyRings = new();
    private readonly List<WeaponKind> _allyKinds = new();
    private readonly TextMeshProUGUI[] _headers = new TextMeshProUGUI[SortNames.Length];
    private readonly List<RectTransform> _headerCells = new();
    private Detail _info;
    private TextMeshProUGUI _situation;
    private RectTransform _schools;
    private TextMeshProUGUI[] _schoolLevels;
    private int _selected = -1, _sort = -1, _enemyPercent = -1;
    private SkillId _expandedSkill;
    private IReadOnlyList<int> _members = Array.Empty<int>();

    public Func<int, string> Status = _ => "";
    public Func<int, bool> Warning = _ => false;
    public Func<int, CountrySoldierStats?> Projection = _ => null;
    public Func<int, string> Situation = _ => null;
    public Func<int, (string Text, Color Face, Color Ink)> Badge = _ => ("", Color.clear, Color.clear);
    public bool Ledger;
    public bool CanAdd, CanChangeWeapon = true, Compact;
    public event Action AddRequested, AutoRequested, SelectionChanged;
    public event Action<int> PrimaryRequested, SecondaryRequested, WeaponRequested;

    public CountryRoster Roster => _roster;
    public CountryRosterData Data => _data;
    public int Selected => _selected;
    public RectTransform Top => _top;
    public RectTransform Body => _body;
    public IReadOnlyList<int> Members => _members;
    public Kit UiKit => _kit;
    public Sprite Rounded => _rounded;
    public Sprite WeaponIcon(WeaponKind kind) => kind == WeaponKind.Unarmed ? null : _weaponIcons[(int)kind - 1];

    private sealed class Row
    {
        public RectTransform Root;
        public Graphic Highlight, Marker;
        public Image Icon, Badge;
        public CountryCircleGraphic Ring;
        public TextMeshProUGUI Name, Status, Power, CP, Personality, Tag, State;
        public Graphic StateFace;
        public readonly TextMeshProUGUI[] Stats = new TextMeshProUGUI[5];
        public readonly List<RectTransform> Cells = new();
        public int Soldier;
    }

    private static Texture2D s_artFadeTexture;

    private sealed class Detail
    {
        public Image Art, WeaponIcon, CPFill, DurabilityFill;
        public RawImage ArtFade;
        public GameObject ArtPlaceholder;
        public CountryCircleGraphic EmptyWeaponRing;
        public TextMeshProUGUI Name, CP, Power, WeaponName, WeaponBonus, Personality, Behavior;
        public CountryRadarGraphic Radar;
        public readonly TextMeshProUGUI[] StatLabels = new TextMeshProUGUI[5];
        public readonly TextMeshProUGUI[] Values = new TextMeshProUGUI[5];
    }

    private sealed class SkillLine
    {
        public Button Button;
        public Image Icon;
        public TextMeshProUGUI Name;
    }

    public void Initialize(CountryRoster roster)
    {
        if (_roster != null) return;
        _roster = roster;
        _kit = new Kit(_font, _rounded);
        Build();
        if (isActiveAndEnabled)
        {
            _roster.Changed += Refresh;
            Canvas.preWillRenderCanvases += FitTable;
        }
    }

    public void Show(IReadOnlyList<int> members, int enemyPercent = -1)
    {
        _members = members;
        _enemyPercent = enemyPercent;
        if (!members.Contains(_selected)) _selected = members.Count > 0 ? members[0] : -1;
        Refresh();
    }

    public void Select(int soldier)
    {
        if (_selected == soldier) return;
        _selected = soldier; _expandedSkill = SkillId.None;
        Refresh(); SelectionChanged?.Invoke();
        _detailScroll.GetComponentInParent<ScrollRect>().verticalNormalizedPosition = 1;
    }

    public void SetActions(string primary, string secondary)
    {
        _primary.gameObject.SetActive(primary != null);
        _secondary.gameObject.SetActive(secondary != null);
        if (primary != null) _primaryLabel.text = primary;
        if (secondary != null) _secondaryLabel.text = secondary;
        bool shown = primary != null || secondary != null;
        _actions.gameObject.SetActive(shown);
        ((RectTransform)_detailScroll.parent.parent).offsetMin = new Vector2(0, shown ? ActionHeight + Margin : 0);
    }

    public void SetActionsInteractable(bool primary, bool secondary)
    { _primary.interactable = primary; _secondary.interactable = secondary; }

    public void ShowTop(bool show, bool gauge = true)
    {
        _top.gameObject.SetActive(show);
        _gauge.gameObject.SetActive(gauge);
        _auto.gameObject.SetActive(gauge);
        _body.offsetMax = new Vector2(0, show ? -(TopHeight + Margin) : 0);
        FitTable();
    }

    public void InsetBody(float left)
    {
        _body.offsetMin = new Vector2(left, _body.offsetMin.y);
        FitTable();
    }

    public float[] Normalized(CountrySoldierStats stats) =>
        Values(stats).Select((value, i) => (i == 0 ? value / 4f : value) / Scale()).ToArray();

    public static int[] Values(CountrySoldierStats stats) => new[] { stats.HP, stats.STR, stats.INT, stats.FAI, stats.AGI };

    public static bool UsesStat(WeaponKind kind, int statIndex) => statIndex switch
    {
        1 => kind != WeaponKind.Unarmed && WeaponConfig.ScalingStat(kind) == CombatStat.STR,
        2 => kind != WeaponKind.Unarmed && WeaponConfig.ScalingStat(kind) == CombatStat.INT,
        3 => kind != WeaponKind.Unarmed && WeaponConfig.ScalingStat(kind) == CombatStat.FAI,
        _ => true
    };

    private WeaponKind EquippedKind(int soldier)
    {
        int weapon = _roster.EquippedWeapon(soldier);
        return _roster.IsUsableWeapon(weapon) ? _roster.Weapon(weapon).Kind : WeaponKind.Unarmed;
    }

    public CountryRadarGraphic.Series[] BuildRadarSeries(int soldier, int weaponOverride = -2)
    {
        int weapon = weaponOverride == -2 ? _roster.EquippedWeapon(soldier) : weaponOverride;
        var baseValues = Normalized(BaseBattleStats(soldier));
        var trainedValues = Normalized(_roster.BattleStats(soldier, -1));
        var finalValues = Normalized(_roster.BattleStats(soldier, weapon));
        return new[] {
            new CountryRadarGraphic.Series(baseValues, Color.clear, new Color(Kit.Ally.r, Kit.Ally.g, Kit.Ally.b, .78f)),
            new CountryRadarGraphic.Series(trainedValues, Color.clear, new Color(Kit.Gain.r, Kit.Gain.g, Kit.Gain.b, .82f), false, baseValues),
            new CountryRadarGraphic.Series(finalValues, Color.clear, new Color(Theme.Accent.r, Theme.Accent.g, Theme.Accent.b, .86f), false, trainedValues,
                new Color(Kit.Loss.r, Kit.Loss.g, Kit.Loss.b, .82f))
        };
    }

    public static RectTransform CreateRadarLegend(Kit kit, Transform parent, Vector2 anchor, Vector2 position, float height = 24, float fontSize = 23)
    {
        var legend = Kit.Place(Kit.Node("Legend", parent), anchor, position, new Vector2(296, height));
        var layout = legend.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 16; layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = layout.childControlHeight = false; layout.childForceExpandWidth = false;
        AddLegend(Kit.Ally, "初期");
        AddLegend(Kit.Gain, "訓練");
        AddLegend(Theme.Accent, "武器");
        return legend;

        void AddLegend(Color color, string title)
        {
            var item = Kit.Node(title, legend); item.sizeDelta = new Vector2(88, height);
            var swatch = kit.Box(item, "Color", color, 4);
            Kit.Place(swatch.rectTransform, new Vector2(0, .5f), Vector2.zero, new Vector2(16, 16));
            var text = kit.Label(item, "Label", fontSize, Kit.Faint);
            Kit.Fill(text.rectTransform, 22, 0, 0, 0); text.text = title;
        }
    }

    private float Scale()
    {
        float max = 50;
        for (int i = 0; i < _roster.Soldiers.Count; i++)
        {
            max = Mathf.Max(max, Values(Stats(i)).Select((value, axis) => axis == 0 ? value / 4f : value).Max());
            max = Mathf.Max(max, Values(_roster.BattleStats(i, -1)).Select((value, axis) => axis == 0 ? value / 4f : value).Max());
        }
        return Mathf.Ceil(max / 10) * 10;
    }

    private CountrySoldierStats Stats(int soldier) => _roster.BattleStats(soldier, _roster.EquippedWeapon(soldier));

    private CountrySoldierStats BaseBattleStats(int soldier)
    {
        var stats = _data.Soldiers[soldier].InitialStats;
        var personality = _roster.Soldiers[soldier].Personality;
        return new CountrySoldierStats {
            HP = Adjust(stats.HP, CombatStat.HP), STR = Adjust(stats.STR, CombatStat.STR),
            INT = Adjust(stats.INT, CombatStat.INT), FAI = Adjust(stats.FAI, CombatStat.FAI),
            AGI = Adjust(stats.AGI, CombatStat.AGI)
        };
        int Adjust(int value, CombatStat stat) => CombatAiPersonalityProfile.ApplyStatMultiplier(value,
            CombatAiPersonalityProfile.GetStatMultiplier(personality, stat));
    }

    private void Build()
    {
        var root = (RectTransform)transform;
        _top = Kit.Node("Top", root);
        _top.anchorMin = new Vector2(0, 1); _top.anchorMax = Vector2.one; _top.pivot = new Vector2(.5f, 1);
        _top.offsetMin = new Vector2(0, -TopHeight); _top.offsetMax = Vector2.zero;
        BuildGauge();
        _body = Kit.Fill(Kit.Node("Body", root), 0, 0, 0, TopHeight + Margin);
        BuildTable();
        BuildDetail();
    }

    private void BuildGauge()
    {
        _auto = _kit.Button(_top, "Auto", Theme.Face);
        Kit.Place((RectTransform)_auto.transform, new Vector2(1, .5f), Vector2.zero, new Vector2(280, 88));
        _kit.Caption(_auto, "おまかせ装備", 32, Theme.Ink);
        _auto.onClick.AddListener(() => AutoRequested?.Invoke());

        _gauge = Kit.Fill(Kit.Node("Gauge", _top), 0, 0, 280 + Margin, 0);
        _allyPower = Side("Ally", 0, "味方", Kit.Ally, TextAlignmentOptions.Left);
        _enemyPower = Side("Enemy", 1, "敵", Kit.Enemy, TextAlignmentOptions.Right);
        var bar = Kit.Node("Bar", _gauge);
        bar.anchorMin = new Vector2(0, 1); bar.anchorMax = Vector2.one; bar.pivot = new Vector2(.5f, 1);
        bar.offsetMin = new Vector2(240, -56); bar.offsetMax = new Vector2(-240, -20);
        var allyArea = Kit.Node("AllyArea", bar);
        allyArea.anchorMin = Vector2.zero; allyArea.anchorMax = new Vector2(.5f, 1);
        allyArea.offsetMin = Vector2.zero; allyArea.offsetMax = new Vector2(-44, 0);
        _allyFill = Kit.Slant(allyArea, "Ally", Kit.Ally, 9).rectTransform;
        Kit.Fill(_allyFill);
        var enemyArea = Kit.Node("EnemyArea", bar);
        enemyArea.anchorMin = new Vector2(.5f, 0); enemyArea.anchorMax = Vector2.one;
        enemyArea.offsetMin = new Vector2(44, 0); enemyArea.offsetMax = Vector2.zero;
        _enemyFill = Kit.Slant(enemyArea, "Enemy", Kit.Enemy, 9).rectTransform;
        Kit.Fill(_enemyFill);
        _verdictBadge = Kit.Slant(bar, "Verdict", Theme.Ink, 12).rectTransform;
        _verdictBadge.anchorMin = _verdictBadge.anchorMax = _verdictBadge.pivot = new Vector2(.5f, .5f);
        _verdictBadge.sizeDelta = new Vector2(112, 48);
        _verdict = _kit.Label(_verdictBadge, "Label", 28, Theme.Text, TextAlignmentOptions.Center, true);
        Kit.Fill(_verdict.rectTransform);

        var icons = Kit.Node("Icons", _gauge);
        icons.anchorMin = Vector2.zero; icons.anchorMax = new Vector2(1, 0); icons.pivot = new Vector2(.5f, 0);
        icons.offsetMin = new Vector2(240, 10); icons.offsetMax = new Vector2(-240, 58);
        var vs = _kit.Label(icons, "VS", 28, Kit.Faint, TextAlignmentOptions.Center, true);
        Kit.Place(vs.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(56, 48));
        vs.text = "VS";

        _allies = Kit.Node("Allies", icons);
        _allies.anchorMin = Vector2.zero; _allies.anchorMax = new Vector2(.5f, 1);
        _allies.offsetMin = Vector2.zero; _allies.offsetMax = new Vector2(-36, 0);
        _allies.gameObject.AddComponent<RectWatcher>().Changed = LayoutAllyWeapons;

        _enemies = Kit.Node("Enemies", icons);
        _enemies.anchorMin = new Vector2(.5f, 0); _enemies.anchorMax = Vector2.one;
        _enemies.offsetMin = new Vector2(36, 0); _enemies.offsetMax = Vector2.zero;
        var layout = _enemies.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = WeaponIconSpacing; layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = layout.childControlHeight = false; layout.childForceExpandWidth = false;
        for (int i = 0; i < CountryBattle.MaxEnemies; i++)
        {
            var icon = Kit.Node($"Enemy{i + 1}", _enemies).gameObject.AddComponent<Image>();
            icon.rectTransform.sizeDelta = new Vector2(WeaponIconSize, WeaponIconSize);
            icon.preserveAspect = true; icon.raycastTarget = false;
            _enemyChips.Add(icon);
        }

        TextMeshProUGUI Side(string name, float anchor, string caption, Color color, TextAlignmentOptions alignment)
        {
            var label = _kit.Label(_gauge, name + "Caption", 28, Kit.Faint, alignment);
            Kit.Place(label.rectTransform, new Vector2(anchor, 1), Vector2.zero, new Vector2(220, 34));
            label.text = caption;
            var value = _kit.Label(_gauge, name + "Power", 52, color, alignment, true);
            Kit.Place(value.rectTransform, new Vector2(anchor, 1), new Vector2(0, -34), new Vector2(220, 58));
            var total = _kit.Label(_gauge, name + "Total", 26, Kit.Faint, alignment);
            Kit.Place(total.rectTransform, new Vector2(anchor, 0), Vector2.zero, new Vector2(220, 34));
            total.text = "戦力合計";
            return value;
        }
    }

    private void BuildTable()
    {
        _soldierColumnWidth = MeasureSoldierColumnWidth();
        _table = Kit.Fill(Kit.Node("Table", _body), 0, 0, DetailWidth + Margin, 0);
        _table.gameObject.AddComponent<RectWatcher>().Changed = FitTable;
        _tableContent = Kit.Fill(Kit.Node("Content", _table));
        _header = Kit.Node("Header", _tableContent);
        _header.anchorMin = new Vector2(0, 1); _header.anchorMax = Vector2.one; _header.pivot = new Vector2(.5f, 1);
        _header.offsetMin = new Vector2(0, -HeaderHeight); _header.offsetMax = Vector2.zero;
        Columns(_header, (cell, column) =>
        {
            _headerCells.Add(cell);
            if (column == 0) return;
            if (column <= 2)
            {
                var caption = _kit.Label(cell, "Label", 28, Kit.Faint, column == 1 ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center);
                Kit.Fill(caption.rectTransform, 0, 0, column == 1 ? 0 : 24, 0); caption.text = column == 1 ? "性格" : "状態";
                return;
            }
            int sort = column - 3;
            var button = cell.gameObject.AddComponent<Button>();
            var hit = cell.gameObject.AddComponent<Image>(); hit.color = Color.clear; button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => { _sort = _sort == sort ? -1 : sort; Refresh(); _rows.verticalNormalizedPosition = 1; });
            var label = _kit.Label(cell, "Label", 28, Kit.Faint, TextAlignmentOptions.Center);
            Kit.Fill(label.rectTransform);
            _headers[sort] = label;
        });
        _rule = Rule(_tableContent, -HeaderHeight);
        _rows = _kit.Scroll(_tableContent, "Rows", out _rowsContent);
        Kit.Fill((RectTransform)_rows.transform, 0, 0, 0, HeaderHeight + 2);
        _add = _kit.Button(_rowsContent, "Add", Color.clear, 0);
        _add.gameObject.AddComponent<LayoutElement>().preferredHeight = RowHeight;
        var plus = Kit.Place(Kit.Node("Plus", _add.transform), new Vector2(0, .5f), new Vector2(Margin, 0), new Vector2(88, 88));
        var circle = plus.gameObject.AddComponent<CountryCircleGraphic>();
        circle.Configure(3, true); circle.color = Theme.Border; circle.raycastTarget = false;
        CircleHit(_add, plus);
        var sign = _kit.Label(plus, "Sign", 48, Theme.AccentText, TextAlignmentOptions.Center);
        Kit.Fill(sign.rectTransform, 0, 4, 0, 0); sign.text = "+";
        var addLabel = _kit.Label(_add.transform, "Label", 32, Theme.Muted);
        Kit.Fill(addLabel.rectTransform, Margin + 88 + Margin, 0, 0, 0); addLabel.text = "追加";
        _add.onClick.AddListener(() => AddRequested?.Invoke());

        _empty = _kit.Button(_tableContent, "Empty", Color.clear, 0);
        Kit.Place((RectTransform)_empty.transform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(320, 320));
        var ring = Kit.Place(Kit.Node("Plus", _empty.transform), new Vector2(.5f, 1), Vector2.zero, new Vector2(200, 200));
        var dashed = ring.gameObject.AddComponent<CountryCircleGraphic>();
        dashed.Configure(5, true); dashed.color = Theme.AccentText; dashed.raycastTarget = false;
        CircleHit(_empty, ring);
        var big = _kit.Label(ring, "Sign", 112, Theme.AccentText, TextAlignmentOptions.Center);
        Kit.Fill(big.rectTransform, 0, 8, 0, 0); big.text = "+";
        var emptyLabel = _kit.Label(_empty.transform, "Label", 36, Theme.Text, TextAlignmentOptions.Center, true);
        Kit.Place(emptyLabel.rectTransform, new Vector2(.5f, 0), new Vector2(0, 24), new Vector2(320, 64)); emptyLabel.text = "追加";
        _empty.onClick.AddListener(() => AddRequested?.Invoke());

        static void CircleHit(Button button, RectTransform area)
        {
            if (button.targetGraphic != null) button.targetGraphic.raycastTarget = false;
            var staleOverlay = button.transform.Find("PointerOverlay");
            if (staleOverlay != null)
            {
                if (Application.isPlaying) Destroy(staleOverlay.gameObject);
                else DestroyImmediate(staleOverlay.gameObject);
            }
            var hit = Kit.Fill(Kit.Node("Hit", area)).gameObject.AddComponent<CountryCircleGraphic>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            button.targetGraphic = hit;
            button.GetComponent<UiButtonMotion>()?.Configure(transparentTarget: false, Theme.DisabledText);
        }
        _none = _kit.Label(_tableContent, "None", 36, Kit.Faint, TextAlignmentOptions.Center);
        Kit.Fill(_none.rectTransform); _none.text = "該当する兵士はいない";
    }

    private float MeasureSoldierColumnWidth()
    {
        var sample = _kit.Label(transform, "NameMeasure", NameFontSize, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
        float maxWidth = 208f;
        foreach (string text in new[] { "イングリッド", "ああああああ", "亜亜亜亜亜亜" })
        {
            sample.text = text;
            maxWidth = Mathf.Max(maxWidth, sample.GetPreferredValues(text).x);
            if (sample.gameObject.activeInHierarchy)
            {
                sample.ForceMeshUpdate(true);
                maxWidth = Mathf.Max(maxWidth, sample.preferredWidth);
            }
        }
        DestroyImmediate(sample.gameObject);
        return PortraitSize + Margin + Mathf.Ceil(maxWidth + 8f);
    }

    private RectTransform Rule(RectTransform parent, float y)
    {
        var line = _kit.Box(parent, "Rule", Theme.Line, 0).rectTransform;
        line.anchorMin = new Vector2(0, 1); line.anchorMax = Vector2.one;
        line.offsetMin = new Vector2(0, y - 2); line.offsetMax = new Vector2(0, y);
        return line;
    }

    private void Columns(RectTransform row, Action<RectTransform, int> build)
    {
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset((int)Margin, (int)TablePaddingRight, 0, 0); layout.spacing = ColumnSpacing;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = false; layout.childForceExpandHeight = true;
        var widths = new[] { _soldierColumnWidth, 152, 180, 100, 0, 0, 0, 0, 0, 76 };
        for (int i = 0; i < widths.Length; i++)
        {
            var cell = Kit.Node(i == 0 ? "Soldier" : i == 1 ? "Personality" : i == 2 ? "State" : SortNames[i - 3], row);
            var element = cell.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = widths[i]; element.flexibleWidth = widths[i] == 0 ? 1 : 0;
            element.minWidth = widths[i] == 0 ? 60 : widths[i];
            build(cell, i);
        }
    }

    private Row CreateRow()
    {
        var row = new Row();
        var button = _kit.Button(_rowsContent, $"Member{_rowViews.Count + 1:00}", Color.clear, 0);
        row.Root = (RectTransform)button.transform;
        row.Root.gameObject.AddComponent<LayoutElement>().preferredHeight = RowHeight;
        row.Highlight = Kit.Slant(row.Root, "Highlight", Theme.Selected, 0, 0);
        Kit.Fill(row.Highlight.rectTransform);
        row.Marker = _kit.Box(row.Root, "Marker", Theme.Accent, 0);
        row.Marker.rectTransform.anchorMin = Vector2.zero; row.Marker.rectTransform.anchorMax = new Vector2(0, 1);
        row.Marker.rectTransform.offsetMin = Vector2.zero; row.Marker.rectTransform.offsetMax = new Vector2(8, 0);
        var line = _kit.Box(row.Root, "Rule", Theme.Line, 0).rectTransform;
        line.anchorMin = Vector2.zero; line.anchorMax = new Vector2(1, 0); line.offsetMin = Vector2.zero; line.offsetMax = new Vector2(0, 2);
        foreach (var decoration in new Component[] { row.Highlight, row.Marker, line })
            decoration.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        Columns(row.Root, (cell, column) =>
        {
            row.Cells.Add(cell);
            switch (column)
            {
                case 0:
                    row.Icon = _kit.Portrait(cell, "Portrait", 88, out row.Ring);
                    var portrait = Kit.Place((RectTransform)row.Icon.transform.parent.parent, new Vector2(0, .5f), Vector2.zero, new Vector2(88, 88));
                    row.Badge = Kit.WeaponBadge(portrait);
                    row.Name = _kit.Label(cell, "Name", 32, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
                    row.Name.overflowMode = TextOverflowModes.Ellipsis;
                    Kit.Fill(row.Name.rectTransform, 88 + Margin, 0, 0, 0);
                    row.Status = _kit.Label(cell, "Status", 28, Kit.Faint);
                    Kit.Fill(row.Status.rectTransform, 88 + Margin, 12, 0, 52);
                    row.Tag = PersonalityTag(cell);
                    row.Tag.fontSize = 24;
                    Kit.Place((RectTransform)row.Tag.transform.parent, new Vector2(0, .5f), new Vector2(88 + Margin, -22), new Vector2(120, 34));
                    break;
                case 1:
                    row.Personality = PersonalityTag(cell);
                    Kit.Place((RectTransform)row.Personality.transform.parent, new Vector2(0, .5f), Vector2.zero, new Vector2(176, TagHeight));
                    break;
                case 2:
                    row.StateFace = Kit.Slant(cell, "Face", Theme.Face, 10);
                    Kit.Place(row.StateFace.rectTransform, new Vector2(0, .5f), Vector2.zero, new Vector2(176, 44));
                    row.State = _kit.Label(row.StateFace.transform, "Label", 24, Theme.Ink, TextAlignmentOptions.Center, true);
                    Kit.Fill(row.State.rectTransform, 12, 0, 12, 0);
                    break;
                case 9:
                    row.CP = _kit.Label(cell, "Value", 32, Theme.Text, TextAlignmentOptions.Center);
                    Kit.Fill(row.CP.rectTransform);
                    break;
                default:
                    var value = _kit.Label(cell, "Value", column == 3 ? 40 : 32, Theme.Text, TextAlignmentOptions.Center, column == 3);
                    Kit.Fill(value.rectTransform);
                    if (column == 3) row.Power = value; else row.Stats[column - 4] = value;
                    break;
            }
        });
        button.onClick.AddListener(() => Select(row.Soldier));
        _rowViews.Add(row);
        _add.transform.SetAsLastSibling();
        return row;
    }

    private void BuildDetail()
    {
        _detail = Kit.Node("Detail", _body);
        _detail.anchorMin = new Vector2(1, 0); _detail.anchorMax = Vector2.one; _detail.pivot = new Vector2(1, .5f);
        _detail.offsetMin = new Vector2(-DetailWidth, 0); _detail.offsetMax = Vector2.zero;
        var divider = _kit.Box(_detail, "Divider", Theme.Line, 0).rectTransform;
        divider.anchorMin = Vector2.zero; divider.anchorMax = new Vector2(0, 1); divider.offsetMin = Vector2.zero; divider.offsetMax = new Vector2(2, 0);
        var scroll = _kit.Scroll(_detail, "Scroll", out _detailScroll, 16);
        Kit.Fill((RectTransform)scroll.transform, 2, ActionHeight + 16, 0, 0);
        var layout = _detailScroll.GetComponent<VerticalLayoutGroup>();
        layout.childControlHeight = true; layout.padding = new RectOffset(0, 0, 0, (int)Margin);
        _info = new Detail();
        BuildProfile();
        _situation = _kit.Label(Section("Situation", 48), "Label", 30, Theme.Text);
        Kit.Fill(_situation.rectTransform, Margin, 0, Margin, 0);
        BuildStatsAndWeapon();
        BuildSchools();
        BuildBehavior();
        BuildSkills();

        _actions = Kit.Node("Actions", _detail);
        _actions.anchorMin = Vector2.zero; _actions.anchorMax = new Vector2(1, 0); _actions.pivot = new Vector2(.5f, 0);
        _actions.offsetMin = new Vector2(Margin, 0); _actions.offsetMax = new Vector2(0, ActionHeight);
        var actions = _actions.gameObject.AddComponent<HorizontalLayoutGroup>();
        actions.spacing = Margin; actions.childControlWidth = actions.childControlHeight = true;
        actions.childForceExpandWidth = actions.childForceExpandHeight = true;
        _primary = ActionButton("Primary", out _primaryLabel, Theme.Face, Theme.Ink);
        _secondary = ActionButton("Secondary", out _secondaryLabel, Theme.Selected, Theme.Error);
        _primary.onClick.AddListener(() => { if (_selected >= 0) PrimaryRequested?.Invoke(_selected); });
        _secondary.onClick.AddListener(() => { if (_selected >= 0) SecondaryRequested?.Invoke(_selected); });

        Button ActionButton(string name, out TextMeshProUGUI label, Color face, Color text)
        {
            var button = _kit.Button(_actions, name, face);
            label = _kit.Caption(button, "", 32, text);
            return button;
        }
    }

    private RectTransform Section(string name, float height)
    {
        var section = Kit.Node(name, _detailScroll);
        section.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        return section;
    }

    private void BuildProfile()
    {
        var profile = Section("Profile", ArtHeight);
        var info = Kit.Fill(Kit.Node("Info", profile), 0, 0, ArtWidth + ArtRightMargin + 8, 0);
        var artFrame = Kit.Node("ArtFrame", profile);
        artFrame.anchorMin = new Vector2(1, 0); artFrame.anchorMax = Vector2.one; artFrame.pivot = new Vector2(1, .5f);
        artFrame.offsetMin = new Vector2(-(ArtWidth + ArtRightMargin), 0); artFrame.offsetMax = new Vector2(-ArtRightMargin, 0);
        artFrame.gameObject.AddComponent<RectMask2D>();
        _info.Art = Kit.Node("StandingArt", artFrame).gameObject.AddComponent<Image>();
        _info.Art.raycastTarget = false;
        var artPlaceholder = Kit.Place(Kit.Node("Placeholder", artFrame), new Vector2(.5f, .5f), Vector2.zero, new Vector2(128, 128));
        var placeholderRing = artPlaceholder.gameObject.AddComponent<CountryCircleGraphic>();
        placeholderRing.Configure(3f, true); placeholderRing.color = Theme.Line; placeholderRing.raycastTarget = false;
        var placeholderLabel = _kit.Label(artPlaceholder, "Label", 24, Kit.Faint, TextAlignmentOptions.Center);
        Kit.Fill(placeholderLabel.rectTransform); placeholderLabel.text = "立絵なし";
        _info.ArtPlaceholder = artPlaceholder.gameObject;

        var fade = Kit.Node("BottomFade", artFrame).gameObject.AddComponent<RawImage>();
        fade.rectTransform.anchorMin = Vector2.zero; fade.rectTransform.anchorMax = new Vector2(1, 0);
        fade.rectTransform.pivot = new Vector2(.5f, 0);
        fade.rectTransform.anchoredPosition = Vector2.zero;
        fade.rectTransform.sizeDelta = new Vector2(0, 36);
        fade.color = Theme.Background; fade.texture = GetArtFadeTexture(); fade.raycastTarget = false;
        _info.ArtFade = fade;

        _info.Name = _kit.Label(info, "Name", 44, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
        Kit.Place(_info.Name.rectTransform, new Vector2(0, 1), new Vector2(Margin, -16), new Vector2(336, 52));
        var caption = _kit.Label(info, "PowerCaption", 28, Kit.Faint);
        Kit.Place(caption.rectTransform, new Vector2(0, 1), new Vector2(Margin, -72), new Vector2(60, 64));
        caption.text = "戦力";
        _info.Power = _kit.Label(info, "Power", 56, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
        _info.Power.enableAutoSizing = true; _info.Power.fontSizeMin = 28; _info.Power.fontSizeMax = 56;
        Kit.Place(_info.Power.rectTransform, new Vector2(0, 1), new Vector2(Margin + 68, -70), new Vector2(114, 68));
        _info.CP = _kit.Label(info, "CP", 28, Kit.Faint);
        Kit.Place(_info.CP.rectTransform, new Vector2(0, 1), new Vector2(Margin, -136), new Vector2(156, 40));
        var cpBar = _kit.Bar(info, "CPBar", out _info.CPFill);
        Kit.Place(cpBar.rectTransform, new Vector2(0, 1), new Vector2(Margin + 164, -150), new Vector2(144, 12));
        _info.Personality = PersonalityTag(info);
        Kit.Place((RectTransform)_info.Personality.transform.parent, new Vector2(0, 1), new Vector2(Margin + 186, -84), new Vector2(150, TagHeight));
    }

    public TextMeshProUGUI PersonalityTag(Transform parent)
    {
        var tag = Kit.Slant(parent, "Personality", Theme.Paper, 10);
        var label = _kit.Label(tag.transform, "Label", 28, Theme.Ink, TextAlignmentOptions.Center, true);
        Kit.Fill(label.rectTransform, 12, 0, 12, 0);
        return label;
    }

    public static void SetPersonality(TextMeshProUGUI tag, CombatAiPersonalityKind kind)
    {
        tag.text = CombatAiPersonalityProfile.GetDisplayNameJapanese(kind);
        var rect = (RectTransform)tag.transform.parent;
        rect.sizeDelta = new Vector2(tag.GetPreferredValues(tag.text).x + 32, rect.sizeDelta.y);
    }

    private void BuildBehavior()
    {
        var section = Kit.Node("Behavior", _detailScroll);
        var layout = section.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset((int)Margin, (int)Margin, 0, 0); layout.spacing = 8;
        layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandHeight = false;
        var caption = _kit.Label(section, "Caption", 28, Kit.Faint);
        caption.text = "性格の行動";
        _info.Behavior = _kit.Label(section, "Text", 28, Theme.Text);
        _info.Behavior.textWrappingMode = TextWrappingModes.Normal;
    }

    private void BuildStatsAndWeapon()
    {
        var section = Section("Stats", 268);
        var radar = Kit.Place(Kit.Node("Radar", section), new Vector2(0, 1), new Vector2(Margin + 160 - 70, -116 + 70), new Vector2(140, 140));
        _info.Radar = radar.gameObject.AddComponent<CountryRadarGraphic>();
        _info.Radar.color = new Color(1, 1, 1, .28f); _info.Radar.raycastTarget = false;
        for (int i = 0; i < 5; i++)
        {
            var label = _kit.Label(radar, StatNames[i], 25, Kit.Faint, TextAlignmentOptions.Center);
            label.text = StatNames[i];
            var point = CountryRadarGraphic.Point(new Rect(-70, -70, 140, 140), i, 1.42f);
            Kit.Place(label.rectTransform, new Vector2(.5f, .5f), point + new Vector2(0, i is 2 or 3 ? 2 : 10), new Vector2(96, 28));
            _info.StatLabels[i] = label;
            _info.Values[i] = _kit.Label(label.transform, "Value", 28, Theme.Text, TextAlignmentOptions.Center, true);
            Kit.Place(_info.Values[i].rectTransform, new Vector2(.5f, 0), new Vector2(0, -28), new Vector2(96, 32));
        }

        CreateRadarLegend(_kit, section, new Vector2(0, 0), new Vector2(Margin, 4));

        _weapon = _kit.Button(section, "WeaponSlot", Color.clear, 0);
        var slot = (RectTransform)_weapon.transform;
        slot.anchorMin = new Vector2(1, 0); slot.anchorMax = Vector2.one; slot.pivot = new Vector2(1, .5f);
        slot.offsetMin = new Vector2(-(DetailWidth - 2 - Margin * 2 - 320), 0); slot.offsetMax = new Vector2(-Margin, 0);
        var frame = _kit.Box(slot, "Frame", Theme.Recess, 8).rectTransform;
        Kit.Place(frame, new Vector2(.5f, 1), new Vector2(0, -4), new Vector2(136, 136));
        _info.EmptyWeaponRing = Kit.Fill(Kit.Node("Empty", frame), 18, 18, 18, 18).gameObject.AddComponent<CountryCircleGraphic>();
        _info.EmptyWeaponRing.Configure(3f, true); _info.EmptyWeaponRing.color = Theme.Border; _info.EmptyWeaponRing.raycastTarget = false;
        _info.WeaponIcon = Kit.Place(Kit.Node("Icon", frame), new Vector2(.5f, .5f), Vector2.zero, new Vector2(104, 104)).gameObject.AddComponent<Image>();
        _info.WeaponIcon.raycastTarget = false;
        var change = Kit.Slant(frame, "Change", Theme.Face, 8).rectTransform;
        Kit.Place(change, new Vector2(1, 0), new Vector2(8, -8), new Vector2(52, 40));
        var arrow = _kit.Label(change, "Label", 26, Theme.Ink, TextAlignmentOptions.Center, true);
        Kit.Fill(arrow.rectTransform); arrow.text = "⇄";
        _info.WeaponName = _kit.Label(slot, "Name", 30, Theme.Text, TextAlignmentOptions.Center, true);
        Kit.Place(_info.WeaponName.rectTransform, new Vector2(.5f, 1), new Vector2(0, -146), new Vector2(240, 36));
        _info.WeaponBonus = _kit.Label(slot, "Bonus", 26, Kit.Faint, TextAlignmentOptions.Center);
        Kit.Place(_info.WeaponBonus.rectTransform, new Vector2(.5f, 1), new Vector2(0, -184), new Vector2(240, 32));
        var durability = _kit.Bar(slot, "Durability", out _info.DurabilityFill, 14);
        Kit.Place(durability.rectTransform, new Vector2(.5f, 1), new Vector2(0, -224), new Vector2(160, 14));
        _weapon.onClick.AddListener(() => { if (_selected >= 0) WeaponRequested?.Invoke(_selected); });
    }

    private void BuildSchools()
    {
        _schools = Section("Schools", 96);
        _schoolLevels = new TextMeshProUGUI[_data.Schools.Length];
        float width = (DetailWidth - Margin * 2) / _schoolLevels.Length;
        for (int i = 0; i < _schoolLevels.Length; i++)
        {
            var name = _kit.Label(_schools, _data.Schools[i].Name, 28, Kit.Faint);
            Kit.Place(name.rectTransform, new Vector2(0, 1), new Vector2(Margin + i * width, 0), new Vector2(width, 40));
            name.text = _data.Schools[i].Name;
            _schoolLevels[i] = _kit.Label(name.transform, "Level", 40, Theme.Text, TextAlignmentOptions.MidlineLeft, true);
            Kit.Place(_schoolLevels[i].rectTransform, new Vector2(0, 0), new Vector2(0, -52), new Vector2(width, 52));
        }
    }

    private void BuildSkills()
    {
        _skills = Kit.Node("Skills", _detailScroll);
        var layout = _skills.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset((int)Margin, (int)Margin, 0, 0); layout.spacing = 8;
        layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandHeight = false;
        var caption = _kit.Label(_skills, "Caption", 28, Kit.Faint);
        caption.text = "習得スキル";
        _skillNote = _kit.Label(_skills, "SkillNote", 28, Kit.Faint);
        _skillNote.textWrappingMode = TextWrappingModes.Normal;
        _skillNote.margin = new Vector4(56, 0, 0, 8);
    }

    private SkillLine CreateSkillLine()
    {
        var line = new SkillLine { Button = _kit.Button(_skills, "Skill", Color.clear, 0) };
        line.Button.gameObject.AddComponent<LayoutElement>().preferredHeight = 64;
        line.Icon = Kit.Place(Kit.Node("Icon", line.Button.transform), new Vector2(0, .5f), Vector2.zero, new Vector2(44, 44)).gameObject.AddComponent<Image>();
        line.Icon.raycastTarget = false;
        line.Name = _kit.Label(line.Button.transform, "Label", 28, Theme.Text);
        Kit.Fill(line.Name.rectTransform, 56, 0, 0, 0);
        _skillLines.Add(line);
        return line;
    }

    public void Refresh()
    {
        if (_roster == null) return;
        var order = Order().ToArray();
        while (_rowViews.Count < order.Length) CreateRow();
        var best = new int[5];
        foreach (int id in order)
        {
            var kind = EquippedKind(id);
            var values = Values(Stats(id));
            for (int i = 0; i < 5; i++)
                if (UsesStat(kind, i)) best[i] = Math.Max(best[i], values[i]);
        }
        for (int i = 0; i < _rowViews.Count; i++)
        {
            var row = _rowViews[i];
            row.Root.gameObject.SetActive(i < order.Length);
            if (i >= order.Length) continue;
            row.Root.SetSiblingIndex(i);
            FillRow(row, order[i], best);
        }
        FitColumns(_headerCells);
        bool empty = _members.Count == 0;
        _add.gameObject.SetActive(!empty && CanAdd && _members.Count < MaxMembers);
        _add.transform.SetAsLastSibling();
        _empty.gameObject.SetActive(empty && CanAdd);
        _none.gameObject.SetActive(empty && !CanAdd);
        _header.gameObject.SetActive(!empty);
        _rule.gameObject.SetActive(!empty);
        for (int i = 0; i < _headers.Length; i++)
        {
            _headers[i].text = SortNames[i] + (_sort == i ? "▼" : "<size=20><color=#FFFFFF40>▼</color></size>");
            _headers[i].color = _sort == i ? Theme.AccentText : Kit.Faint;
        }
        _auto.interactable = _members.Count > 0;
        RefreshGauge();
        RefreshDetail();
        FitTable();
    }

    private void FitColumns(List<RectTransform> cells)
    {
        for (int i = 0; i < cells.Count; i++) cells[i].gameObject.SetActive(Compact ? i == 0 || i == 3 : Ledger ? i != 1 : i != 2);
        var power = cells[3].GetComponent<LayoutElement>();
        power.minWidth = Compact ? 236 : 100;
        power.preferredWidth = Compact ? 236 : 100;
        power.flexibleWidth = Compact ? 1 : 0;
    }

    private float RequiredTableWidth(bool scrollbar)
    {
        float paddingAndSpacing = Margin + TablePaddingRight;
        float sum = 0;
        int visible = 0;
        foreach (var cell in _headerCells)
        {
            if (!cell.gameObject.activeSelf) continue;
            sum += cell.GetComponent<LayoutElement>().minWidth;
            visible++;
        }
        if (visible > 1) paddingAndSpacing += (visible - 1) * ColumnSpacing;
        return sum + paddingAndSpacing + (scrollbar ? ScrollbarReserve : 0);
    }

    private void FitTable()
    {
        if (_tableContent == null) return;
        if (!CanvasUpdateRegistry.IsRebuildingLayout())
            LayoutRebuilder.ForceRebuildLayoutImmediate(_body);
        var size = _table.rect.size;
        if (size.x <= 0 || size.y <= 0) return;
        bool scrollbar = (_rows.verticalScrollbar != null && _rows.verticalScrollbar.gameObject.activeSelf)
            || (_rowsContent.rect.height > _rows.viewport.rect.height + 0.5f);
        float required = RequiredTableWidth(scrollbar);
        float scale = required > size.x ? size.x / required : 1f;
        if (_fittedTableSize == size && Mathf.Approximately(_fittedScale, scale) &&
            _fittedCompact == Compact && _fittedLedger == Ledger && _fittedScrollbar == scrollbar) return;
        _fittedTableSize = size; _fittedScale = scale;
        _fittedCompact = Compact; _fittedLedger = Ledger; _fittedScrollbar = scrollbar;
        if (scale >= 1f)
        {
            _tableContent.localScale = Vector3.one;
            Kit.Fill(_tableContent);
        }
        else
        {
            _tableContent.anchorMin = _tableContent.anchorMax = new Vector2(0, 1);
            _tableContent.pivot = new Vector2(0, 1);
            _tableContent.localScale = new Vector3(scale, scale, 1f);
            _tableContent.anchoredPosition = Vector2.zero;
            _tableContent.sizeDelta = new Vector2(size.x / scale, size.y / scale);
        }
        if (CanvasUpdateRegistry.IsRebuildingLayout()) LayoutRebuilder.MarkLayoutForRebuild(_tableContent);
        else LayoutRebuilder.ForceRebuildLayoutImmediate(_tableContent);
    }

    [ExecuteAlways]
    private sealed class RectWatcher : UIBehaviour
    {
        public Action Changed;
        protected override void OnRectTransformDimensionsChange() => Changed?.Invoke();
    }

    private IEnumerable<int> Order()
    {
        if (_sort < 0) return _members;
        return _members.OrderByDescending(id => _sort switch {
            0 => CountryCombatPower.Of(_roster, id, _roster.EquippedWeapon(id)),
            6 => _roster.Soldiers[id].CP,
            _ => Values(Stats(id))[_sort - 1]
        });
    }

    private void FillRow(Row row, int soldier, int[] best)
    {
        row.Soldier = soldier;
        bool selected = soldier == _selected;
        var definition = Data.Soldiers[soldier];
        row.Highlight.enabled = row.Marker.enabled = selected;
        row.Ring.color = selected ? Theme.Accent : Theme.Border;
        row.Icon.sprite = definition.Icon;
        row.Name.text = definition.Name;
        string status = Ledger ? "" : Status(soldier);
        row.Status.text = status;
        row.Name.rectTransform.offsetMin = new Vector2(88 + Margin, status.Length > 0 || Ledger ? 36 : 0);
        row.Status.color = Warning(soldier) ? Kit.Loss : Theme.AccentText;
        row.Tag.transform.parent.gameObject.SetActive(Ledger);
        if (Ledger)
        {
            SetPersonality(row.Tag, _roster.Soldiers[soldier].Personality);
            (row.State.text, row.StateFace.color, row.State.color) = Badge(soldier);
        }
        int weapon = _roster.EquippedWeapon(soldier);
        bool armed = _roster.IsUsableWeapon(weapon);
        row.Badge.sprite = armed ? WeaponIcon(_roster.Weapon(weapon).Kind) : null;
        row.Badge.enabled = armed;
        FitColumns(row.Cells);
        var stats = Stats(soldier);
        var projection = Compact ? Projection(soldier) : null;
        var kind = armed ? _roster.Weapon(weapon).Kind : WeaponKind.Unarmed;
        if (!armed)
        {
            row.Power.text = "-";
        }
        else
        {
            int power = CountryCombatPower.Of(stats, kind);
            row.Power.text = projection is { } after && CountryCombatPower.Of(after, kind) != power
                ? $"{power}<size=32><color=#{ColorUtility.ToHtmlStringRGBA(Kit.Faint)}> → </color></size><color=#{ColorUtility.ToHtmlStringRGB(Kit.Gain)}>{CountryCombatPower.Of(after, kind)}</color>"
                : power.ToString();
        }
        var values = Values(stats);
        for (int i = 0; i < 5; i++)
        {
            bool used = UsesStat(kind, i);
            row.Stats[i].text = values[i].ToString();
            bool top = used && !Ledger && _members.Count > 1 && values[i] == best[i];
            row.Stats[i].color = !used ? Kit.Unused : top ? Theme.AccentText : Theme.Text;
            row.Stats[i].fontStyle = top ? FontStyles.Bold : FontStyles.Normal;
        }
        SetPersonality(row.Personality, _roster.Soldiers[soldier].Personality);
        int cp = _roster.Soldiers[soldier].CP;
        row.CP.text = cp.ToString();
        row.CP.color = cp == 0 ? Kit.Loss : cp < _roster.MaxCP(soldier) ? Theme.Muted : Theme.Text;
    }

    private void RefreshGauge()
    {
        _gauge.gameObject.SetActive(_auto.gameObject.activeSelf && _enemyPercent > 0);
        if (!_gauge.gameObject.activeSelf) return;
        int ally = CountryCombatPower.Allies(_roster, _members);
        int enemy = CountryCombatPower.Enemies(_enemyPercent);
        _allyPower.text = ally.ToString("N0");
        _enemyPower.text = enemy.ToString("N0");
        int peak = Mathf.Max(ally, enemy);
        float allyShare = peak == 0 ? 0 : ally / (float)peak;
        float enemyShare = peak == 0 ? 0 : enemy / (float)peak;
        _allyFill.gameObject.SetActive(ally > 0);
        _allyFill.anchorMin = new Vector2(1 - allyShare, 0);
        _allyFill.anchorMax = Vector2.one;
        _enemyFill.gameObject.SetActive(enemy > 0);
        _enemyFill.anchorMin = Vector2.zero;
        _enemyFill.anchorMax = new Vector2(enemyShare, 1);
        float ratio = enemy == 0 ? 0 : ally / (float)enemy;
        _verdictBadge.gameObject.SetActive(true);
        (_verdict.text, _verdict.color) = ratio >= 1.15f ? ("優勢", Kit.Gain) : ratio >= .9f ? ("互角", Theme.AccentText) : ("劣勢", Kit.Loss);
        _allyKinds.Clear();
        foreach (int id in _members)
        {
            int weapon = _roster.EquippedWeapon(id);
            _allyKinds.Add(_roster.IsUsableWeapon(weapon) ? _roster.Weapon(weapon).Kind : WeaponKind.Unarmed);
        }
        LayoutAllyWeapons();
        for (int i = 0; i < _enemyChips.Count; i++)
        {
            _enemyChips[i].gameObject.SetActive(true);
            _enemyChips[i].sprite = WeaponIcon(CountryBattle.EnemyWeapon(i));
        }
    }

    private void LayoutAllyWeapons()
    {
        if (_allies == null) return;
        while (_allyChips.Count < _allyKinds.Count)
        {
            var icon = Kit.Node($"Ally{_allyChips.Count + 1}", _allies).gameObject.AddComponent<Image>();
            Kit.Place(icon.rectTransform, new Vector2(0, .5f), Vector2.zero, new Vector2(WeaponIconSize, WeaponIconSize));
            icon.preserveAspect = true; icon.raycastTarget = false;
            var ring = Kit.Fill(Kit.Node("Empty", icon.transform)).gameObject.AddComponent<CountryCircleGraphic>();
            ring.Configure(2.5f, true); ring.color = Theme.Border; ring.raycastTarget = false;
            _allyChips.Add(icon);
            _allyRings.Add(ring);
        }
        float width = _allies.rect.width;
        if (width <= 0 && !CanvasUpdateRegistry.IsRebuildingLayout())
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_gauge);
            width = _allies.rect.width;
        }
        int count = _allyKinds.Count;
        float step = count <= 1 || width <= WeaponIconSize
            ? WeaponIconSize + WeaponIconSpacing
            : Mathf.Min(WeaponIconSize + WeaponIconSpacing, (width - WeaponIconSize) / (count - 1));
        float total = count == 0 ? 0 : WeaponIconSize + (count - 1) * step;
        float start = Mathf.Max(0, width - total);
        for (int i = 0; i < _allyChips.Count; i++)
        {
            bool shown = i < count;
            _allyChips[i].gameObject.SetActive(shown);
            if (!shown) continue;
            bool armed = _allyKinds[i] != WeaponKind.Unarmed;
            _allyChips[i].enabled = armed;
            _allyChips[i].sprite = armed ? WeaponIcon(_allyKinds[i]) : null;
            _allyRings[i].enabled = !armed;
            _allyChips[i].rectTransform.anchoredPosition = new Vector2(start + i * step, 0);
            _allyChips[i].transform.SetSiblingIndex(i);
        }
    }

    private void RefreshDetail()
    {
        _detail.gameObject.SetActive(_selected >= 0);
        _table.offsetMax = new Vector2(_selected >= 0 ? -(DetailWidth + Margin) : 0, 0);
        if (_selected < 0) return;
        var definition = Data.Soldiers[_selected];
        var state = _roster.Soldiers[_selected];
        ShowArt(definition);
        _info.Name.text = definition.Name;
        string situation = Situation(_selected);
        _situation.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(situation));
        _situation.text = situation;
        _schools.gameObject.SetActive(Ledger);
        for (int i = 0; i < _schoolLevels.Length; i++)
        {
            int level = state.BestSchoolLevel(i);
            _schoolLevels[i].text = level > 0 ? $"Lv.{level}" : "<size=28>未修了</size>";
            _schoolLevels[i].color = level > 0 ? Theme.Text : Kit.Faint;
        }
        SetPersonality(_info.Personality, state.Personality);
        _info.Behavior.text = CombatAiPersonalityProfile.GetBehaviorDescriptionJapanese(state.Personality);
        _info.CP.text = $"CP {state.CP}/{_roster.MaxCP(_selected)}";
        Kit.SetBar(_info.CPFill, state.CP / (float)_roster.MaxCP(_selected));
        var stats = Stats(_selected);
        int weapon = _roster.EquippedWeapon(_selected);
        bool armed = _roster.IsUsableWeapon(weapon);
        var kind = armed ? _roster.Weapon(weapon).Kind : WeaponKind.Unarmed;
        var projection = Projection(_selected);
        if (!armed)
        {
            _info.Power.text = "-";
        }
        else
        {
            int power = CountryCombatPower.Of(stats, kind);
            _info.Power.text = Compact && projection is { } after && CountryCombatPower.Of(after, kind) != power
                ? $"{power}<size=32><color=#{ColorUtility.ToHtmlStringRGBA(Kit.Faint)}>→</color></size><color=#{ColorUtility.ToHtmlStringRGB(Kit.Gain)}>{CountryCombatPower.Of(after, kind)}</color>"
                : power.ToString();
        }
        var values = Values(stats);
        var series = new List<CountryRadarGraphic.Series>(BuildRadarSeries(_selected));
        if (projection.HasValue) series.Add(new CountryRadarGraphic.Series(Normalized(projection.Value), Theme.AccentText, Color.clear, true));
        _info.Radar.Show(series.ToArray());
        var projected = projection.HasValue ? Values(projection.Value) : null;
        for (int i = 0; i < 5; i++)
        {
            bool used = UsesStat(kind, i);
            bool changed = projected != null && projected[i] != values[i];
            _info.StatLabels[i].color = used ? Kit.Faint : Kit.Unused;
            _info.Values[i].color = used ? Theme.Text : Kit.Unused;
            _info.Values[i].text = !changed ? values[i].ToString()
                : $"<color=#{ColorUtility.ToHtmlStringRGB(Kit.Gain)}>{projected[i]}</color>";
        }

        _weapon.gameObject.SetActive(CanChangeWeapon || armed);
        _weapon.interactable = CanChangeWeapon && state.Expedition == null;
        _weapon.transform.Find("Frame").GetComponent<Graphic>().color = _weapon.interactable ? Theme.Recess : new Color(Theme.Recess.r, Theme.Recess.g, Theme.Recess.b, .72f);
        _weapon.transform.Find("Frame/Change").gameObject.SetActive(_weapon.interactable);
        _info.EmptyWeaponRing.enabled = !armed;
        _info.WeaponIcon.sprite = armed ? WeaponIcon(_roster.Weapon(weapon).Kind) : null;
        _info.WeaponIcon.enabled = armed;
        _info.WeaponName.text = armed ? _roster.Weapon(weapon).Name : "武器なし";
        _info.WeaponName.color = armed ? Theme.Text : Kit.Loss;
        _info.WeaponBonus.text = armed ? Bonus(_roster.Weapon(weapon).Bonus) : "";
        _info.DurabilityFill.transform.parent.gameObject.SetActive(armed);
        if (armed) Durability(_info.DurabilityFill, _roster.Durability(weapon), _roster.Weapon(weapon).MaxDurability);
        RefreshSkills(armed ? _roster.Weapon(weapon).Kind : WeaponKind.Unarmed);
    }

    private void ShowArt(CountrySoldierDefinition definition)
    {
        var art = definition.StandingArt;
        _info.Art.enabled = art != null;
        if (_info.ArtPlaceholder != null) _info.ArtPlaceholder.SetActive(art == null);
        if (_info.ArtFade != null) _info.ArtFade.enabled = art != null;
        if (art == null) return;
        _info.Art.sprite = art;
        var bounds = definition.StandingArtBounds.width > 0 ? definition.StandingArtBounds : new Rect(0, 0, 1, 1);
        float width = Mathf.Min(440f, (ArtWidth - 8f) / bounds.width);
        float height = width * art.rect.height / art.rect.width;
        Kit.Place(_info.Art.rectTransform, new Vector2(.5f, 1),
            new Vector2((.5f - bounds.center.x) * width, (1f - bounds.yMax) * height - 4f), new Vector2(width, height));
    }

    private static Texture2D GetArtFadeTexture()
    {
        if (s_artFadeTexture != null) return s_artFadeTexture;
        const int height = 32;
        var tex = new Texture2D(1, height, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave,
        };
        for (int y = 0; y < height; y++)
        {
            float t = y / (float)(height - 1);
            float alpha = (1f - t) * (1f - t);
            tex.SetPixel(0, y, new Color(1f, 1f, 1f, alpha));
        }
        tex.Apply(false, true);
        s_artFadeTexture = tex;
        return s_artFadeTexture;
    }

    public static string Bonus(CountrySoldierStats bonus) => string.Join("  ", Values(bonus)
        .Select((value, i) => (value, i)).Where(item => item.value != 0).Select(item => $"{StatNames[item.i]} {Kit.Signed(item.value)}"));

    public static void Durability(Image fill, int value, int max)
    {
        Kit.SetBar(fill, max > 0 ? value / (float)max : 0);
        fill.color = value * 3 <= max ? Kit.Loss : Theme.Accent;
    }

    private void RefreshSkills(WeaponKind kind)
    {
        var skills = _roster.Soldiers[_selected].Learned
            .Where(id => Data.Skills != null && Data.Skills.TryGetDefinition(id, out _))
            .OrderBy(id => Data.Skills.TryGetDefinition(id, out var skill) && skill.RequiredWeaponKind == kind ? 0 : 1)
            .ThenBy(id => CountryRoster.BasicSkills.Contains(id) ? 1 : 0).ToArray();
        _skills.gameObject.SetActive(skills.Length > 0);
        while (_skillLines.Count < skills.Length) CreateSkillLine();
        _skillNote.gameObject.SetActive(false);
        _skillNote.transform.SetAsLastSibling();
        int sibling = 1;
        for (int i = 0; i < _skillLines.Count; i++)
        {
            var line = _skillLines[i];
            line.Button.gameObject.SetActive(i < skills.Length);
            if (i >= skills.Length) continue;
            line.Button.transform.SetSiblingIndex(sibling++);
            var id = skills[i];
            Data.Skills.TryGetDefinition(id, out var definition);
            bool usable = definition.RequiredWeaponKind == kind;
            line.Icon.sprite = WeaponIcon(definition.RequiredWeaponKind);
            line.Icon.color = usable ? Color.white : new Color(1, 1, 1, .45f);
            line.Name.text = Data.SkillName(id) + (_expandedSkill == id ? "  ▲" : "  ▼");
            line.Name.color = usable ? Theme.Text : Kit.Faint;
            line.Button.onClick.RemoveAllListeners();
            line.Button.onClick.AddListener(() => { _expandedSkill = _expandedSkill == id ? SkillId.None : id; Refresh(); });
            if (_expandedSkill != id) continue;
            _skillNote.gameObject.SetActive(true);
            _skillNote.text = CombatSkillFactory.Create(id)?.EffectDescription ?? "";
            _skillNote.transform.SetSiblingIndex(sibling++);
        }
    }

    private void OnEnable()
    {
        if (_roster == null) return;
        _roster.Changed += Refresh;
        Canvas.preWillRenderCanvases += FitTable;
        Refresh();
    }
    private void OnDisable()
    {
        if (_roster != null) _roster.Changed -= Refresh;
        Canvas.preWillRenderCanvases -= FitTable;
    }
    private void LateUpdate() => FitTable();
    private void OnRectTransformDimensionsChange() => FitTable();
    private void OnDestroy() => Canvas.preWillRenderCanvases -= FitTable;
}
