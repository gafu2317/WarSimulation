using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Kit = CountryUiKit;
using Theme = CountryGovernmentTheme;
using Align = TMPro.TextAlignmentOptions;

public sealed class CountryDevEnemyFormationView : MonoBehaviour
{
    private const float HeaderHeight = 108f, FooterHeight = Theme.PageBarHeight, ListWidth = 368f, OuterPad = 16f, PaneGap = 16f;
    private const float CompareWidth = 500f, ChipSize = 38f, ChipSpacing = 6f;
    private static readonly string[] StatNames = { "HP", "STR", "INT", "FAI", "AGI" };
    private static readonly WeaponKind[] WeaponKinds = {
        WeaponKind.Sword, WeaponKind.Shield, WeaponKind.Wand,
        WeaponKind.Grimoire, WeaponKind.Bible, WeaponKind.Rosary
    };

    private sealed class RegionRow
    {
        public int RegionIndex;
        public int NationIndex;
        public Button Button;
        public Image Face, Marker, Dot;
        public TextMeshProUGUI Name, Level, Meta;
        public Image[] Icons;
    }

    private sealed class EnemySlotCard
    {
        public RectTransform Root;
        public Image Face, AccentBar, BadgeFace, WeaponIcon;
        public CountrySlantGraphic PersonalityFace;
        public TextMeshProUGUI Badge, WeaponLabel, PersonalityLabel, SkillTag, Power, Bonus, RandomTitle, RandomDetail;
        public readonly TextMeshProUGUI[] StatTexts = new TextMeshProUGUI[5];
        public Button WeaponButton, PersonalityButton;
    }

    private sealed class AllyRow
    {
        public RectTransform Root;
        public TextMeshProUGUI Index, WeaponLabel, PersonalityLabel, Power, Bonus;
        public readonly TextMeshProUGUI[] StatTexts = new TextMeshProUGUI[5];
        public Image WeaponIcon;
        public CountrySlantGraphic PersonalityFace;
        public Button WeaponButton, PersonalityButton, RemoveButton;
    }

    private sealed class WeaponCard
    {
        public CountryWeaponDefinition Weapon;
        public Button Button;
        public Image Face, Rim, Icon;
        public CountrySlantGraphic TagFace, DeltaFace;
        public TextMeshProUGUI Name, Bonus, TagLabel, DeltaLabel;
    }

    private sealed class PersonalityCard
    {
        public CombatAiPersonalityKind Kind;
        public Button Button;
        public Image Face, SelectedBar;
        public TextMeshProUGUI Desc;
    }

    private sealed class PickerTarget
    {
        public bool IsEnemy;
        public int Index;
    }

    private Kit _kit;
    private CountryWorldMapData _world;
    private CountryRosterData _roster;
    private CountryDevEnemyFormationStore _store;
    private Func<WeaponKind, Sprite> _weaponIcon;
    private Action<bool> _onClosed;
    private CountryDevCsvBridge _csvBridge;
    private InputAction _escape;

    private GameObject _window;
    private RectTransform _shell, _footerBand;
    private Image _selectedRegionBar;
    private TextMeshProUGUI _selectedRegionLabel, _selectedRegionLevel, _notice, _allyCountLabel, _allyPaneTitle;
    private TextMeshProUGUI _gaugeAllyPower, _gaugeEnemyPower, _verdict;
    private RectTransform _allyFill, _enemyFill, _allyChipsRoot, _enemyChipsRoot;
    private readonly List<Image> _allyChips = new();
    private readonly Image[] _enemyChips = new Image[CountryDevEnemyFormation.PartySize];
    private readonly CountryCircleGraphic[] _enemyRandomRings = new CountryCircleGraphic[CountryDevEnemyFormation.PartySize];
    private readonly TextMeshProUGUI[] _enemyRandomMarks = new TextMeshProUGUI[CountryDevEnemyFormation.PartySize];

    private Button _fixed2Button, _fixed3Button, _allyMinus, _allyPlus, _startButton;
    private Image _fixed2Face, _fixed3Face;
    private TextMeshProUGUI _fixed2Label, _fixed3Label;

    private IReadOnlyList<CountryDevEnemyFormation.RegionDescriptor> _descriptors = Array.Empty<CountryDevEnemyFormation.RegionDescriptor>();
    private int[] _enemyNations = Array.Empty<int>();
    private int _nationFilter = -1;
    private int _selectedRegionIndex = -1;
    private readonly List<Button> _nationFilterButtons = new();
    private readonly List<Image> _nationFilterFaces = new();
    private readonly List<Image> _nationFilterLines = new();
    private readonly List<RegionRow> _regionRows = new();
    private readonly EnemySlotCard[] _enemyCards = new EnemySlotCard[CountryDevEnemyFormation.PartySize];
    private RectTransform _allyContent;
    private readonly List<AllyRow> _allyRows = new();
    private readonly Button[] _presetButtons = new Button[4];

    // Pooled weapon sheet (CountryWeaponSheet style)
    private GameObject _weaponModal;
    private readonly List<(WeaponKind Filter, Button Button, Image Line)> _weaponTabs = new();
    private readonly List<WeaponCard> _weaponCards = new();
    private RectTransform _weaponGrid;
    private GridLayoutGroup _weaponGridLayout;
    private ScrollRect _weaponScroll;
    private CountryRadarGraphic _compareRadar;
    private readonly TextMeshProUGUI[] _compareRadarLabels = new TextMeshProUGUI[5];
    private readonly TextMeshProUGUI[] _compareStatLabels = new TextMeshProUGUI[6];
    private readonly TextMeshProUGUI[] _compareBefore = new TextMeshProUGUI[6];
    private readonly TextMeshProUGUI[] _compareArrows = new TextMeshProUGUI[6];
    private readonly TextMeshProUGUI[] _compareAfter = new TextMeshProUGUI[6];
    private readonly Image[] _compareBars = new Image[5];
    private TextMeshProUGUI _compareTarget, _compareWeaponName, _compareBonus, _weaponConfirmLabel;
    private Button _weaponConfirm;
    private WeaponKind _weaponFilter = WeaponKind.Unarmed;
    private string _previewWeaponId;
    private double _lastWeaponClickTime;
    private string _lastWeaponClickId;

    // Pooled personality modal
    private GameObject _personalityModal;
    private TextMeshProUGUI _personalityModalTitle;
    private readonly List<PersonalityCard> _personalityCards = new();

    // CSV modal
    private GameObject _csvModal;
    private TextMeshProUGUI _csvStatus;
    private TMP_InputField _csvField;

    private PickerTarget _pickerTarget;
    private bool _built;
    private float _noticeClearAt;
    private float _lastSafeMinY = float.NaN, _lastSafeOffsetMinY = float.NaN;
    private int _lastAllyChipCount = -1;
    private float _lastAllyChipsWidth = -1f;
    private float _lastWeaponViewportWidth = -1f;

    public bool IsOpen => _window != null && _window.activeSelf;
    public int SelectedRegionIndex => _selectedRegionIndex;
    internal int WeaponCardPoolCount => _weaponCards.Count;
    internal int PersonalityCardPoolCount => _personalityCards.Count;

    public void Build(
        Kit kit,
        CountryWorldMapData world,
        CountryRosterData roster,
        Func<WeaponKind, Sprite> weaponIcon,
        Action<bool> onClosed,
        CountryDevEnemyFormationStore store = null)
    {
        if (_built) return;
        _kit = kit;
        _world = world;
        _roster = roster;
        _weaponIcon = weaponIcon ?? (_ => null);
        _onClosed = onClosed;
        _store = store ?? CountryDevEnemyFormationStore.Shared;
        _csvBridge = gameObject.GetComponent<CountryDevCsvBridge>() ?? gameObject.AddComponent<CountryDevCsvBridge>();
        _descriptors = CountryDevEnemyFormation.GetRegionDescriptors(_world);
        _enemyNations = CountryDevEnemyFormation.EnemyNationIndices(_world);

        _window = Kit.Fill(Kit.Node("Window", transform)).gameObject;
        var canvas = _window.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 65;
        _window.AddComponent<GraphicRaycaster>();

        var bg = Kit.Fill(Kit.Node("Background", _window.transform)).gameObject.AddComponent<Image>();
        bg.color = Theme.Background;
        bg.raycastTarget = true;

        _footerBand = Kit.Node("FooterBand", _window.transform);
        var bandImg = _footerBand.gameObject.AddComponent<Image>();
        bandImg.color = Theme.Bar;
        bandImg.raycastTarget = true;
        var bandRule = Kit.Node("Rule", _footerBand).gameObject.AddComponent<Image>();
        bandRule.color = Theme.Line;
        bandRule.raycastTarget = false;
        bandRule.rectTransform.anchorMin = new Vector2(0, 1);
        bandRule.rectTransform.anchorMax = Vector2.one;
        bandRule.rectTransform.pivot = new Vector2(.5f, 1);
        bandRule.rectTransform.offsetMin = new Vector2(0, -2);
        bandRule.rectTransform.offsetMax = Vector2.zero;

        _shell = Kit.Fill(Kit.Node("Shell", _window.transform));
        CountrySafeArea.Track(_shell);

        BuildHeader(_shell);
        BuildBody(_shell);
        BuildFooter(_shell);
        BuildWeaponSheet(_shell);
        BuildPersonalityModal(_shell);
        BuildCsvModal(_shell);

        _escape = new InputAction("Close dev enemy formation", InputActionType.Button, "<Keyboard>/escape");
        _escape.performed += _ => HandleEscape();

        _window.SetActive(false);
        _built = true;
    }

    private void OnDestroy() => _escape?.Dispose();

    private void LateUpdate()
    {
        if (!IsOpen) return;
        SyncFooterBandIfNeeded();
        if (_allyChipsRoot != null && !Mathf.Approximately(_allyChipsRoot.rect.width, _lastAllyChipsWidth))
            LayoutAllyChips();
        if (_weaponModal != null && _weaponModal.activeSelf && _weaponScroll != null && _weaponScroll.viewport != null &&
            !Mathf.Approximately(_weaponScroll.viewport.rect.width, _lastWeaponViewportWidth))
            LayoutWeaponGrid();
        if (_noticeClearAt > 0f && Time.unscaledTime >= _noticeClearAt)
        {
            _noticeClearAt = 0f;
            if (_notice != null) _notice.text = "";
        }
    }

    private void SyncFooterBandIfNeeded()
    {
        if (_footerBand == null || _shell == null) return;
        if (Mathf.Approximately(_shell.anchorMin.y, _lastSafeMinY) &&
            Mathf.Approximately(_shell.offsetMin.y, _lastSafeOffsetMinY)) return;
        _lastSafeMinY = _shell.anchorMin.y;
        _lastSafeOffsetMinY = _shell.offsetMin.y;
        CountrySafeArea.FitBottomBand(_footerBand, _shell, FooterHeight);
    }

    public void Open(string regionId = null)
    {
        if (!_built) return;
        _store.EnsureLoaded(_world, _roster);

        string targetId = !string.IsNullOrEmpty(regionId) ? regionId : _store.SelectedRegionId;
        int matchedIndex = !string.IsNullOrEmpty(targetId)
            ? CountryDevEnemyFormation.FindRegionIndexByKey(_world, targetId)
            : -1;
        if (matchedIndex == _world.HomeRegion) matchedIndex = -1;
        _selectedRegionIndex = matchedIndex >= 0
            ? matchedIndex
            : (_descriptors.Count > 0 ? _descriptors[0].RegionIndex : -1);
        if (_selectedRegionIndex >= 0) _store.SelectedRegionId = _world.Regions[_selectedRegionIndex].Id;

        _nationFilter = -1;
        _lastSafeMinY = float.NaN;
        _lastSafeOffsetMinY = float.NaN;
        CloseModals();
        SetNotice("");
        _window.SetActive(true);
        SyncFooterBandIfNeeded();
        Canvas.ForceUpdateCanvases();
        _escape?.Enable();
        RefreshAll();
        UiSoundPlayer.Play(UiSoundKind.Click);
    }

    public void Close(bool restoreInput = true)
    {
        if (!IsOpen) return;
        CloseModals();
        _window.SetActive(false);
        _escape?.Disable();
        if (restoreInput) _onClosed?.Invoke(false);
    }

    internal void SetNationFilter(int nationIndex)
    {
        _nationFilter = nationIndex;
        UiSoundPlayer.Play(UiSoundKind.Tab);
        if (nationIndex >= 0)
        {
            var current = _selectedRegionIndex >= 0
                ? CountryDevEnemyFormation.GetRegionDescriptor(_world, _selectedRegionIndex)
                : null;
            if (current == null || current.NationIndex != nationIndex)
            {
                var next = _descriptors.FirstOrDefault(d => d.NationIndex == nationIndex);
                if (next != null)
                {
                    _selectedRegionIndex = next.RegionIndex;
                    _store.SelectedRegionId = next.RegionId;
                    SetNotice("");
                    RefreshAll();
                    return;
                }
            }
        }
        RefreshRegionRows();
    }

    internal void SelectRegionByIndex(int regionIndex)
    {
        var desc = CountryDevEnemyFormation.GetRegionDescriptor(_world, regionIndex);
        if (desc == null) return;
        _selectedRegionIndex = regionIndex;
        _store.SelectedRegionId = desc.RegionId;
        SetNotice("");
        RefreshAll();
    }

    internal void SetFixedCount(int count)
    {
        if (_selectedRegionIndex < 0) return;
        var formation = _store.GetRegionFormation(_world, _roster, _selectedRegionIndex);
        formation.FixedCount = Math.Clamp(count, CountryDevEnemyFormation.MinFixedSlots, CountryDevEnemyFormation.MaxFixedSlots);
        _store.SetRegionFormation(_world, _roster, _selectedRegionIndex, formation);
        UiSoundPlayer.Play(UiSoundKind.Tab);
        RefreshAll();
    }

    internal void ApplyPreset(CountryDevEnemyFormation.AllyPresetKind preset)
    {
        int level = CurrentTrainingLevel();
        var units = CountryDevEnemyFormation.CreateAllyPreset(_roster, level, preset);
        _store.SetAllies(units);
        UiSoundPlayer.Play(UiSoundKind.Equip);
        SetNotice($"プリセット「{CountryDevEnemyFormation.PresetLabel(preset)}」を訓練Lv.{level}で適用");
        RefreshAll();
    }

    internal void OpenWeaponPicker(bool isEnemy, int index)
    {
        _pickerTarget = new PickerTarget { IsEnemy = isEnemy, Index = index };
        _previewWeaponId = CurrentWeaponId(_pickerTarget);
        _weaponFilter = WeaponKind.Unarmed;
        _lastWeaponClickId = null;
        string targetTitle = isEnemy ? $"敵・固定{index + 1}" : $"味方{index + 1}";
        string persName = CombatAiPersonalityProfile.GetDisplayNameJapanese(CurrentPersonality(_pickerTarget));
        _compareTarget.text = $"{targetTitle}　性格：{persName}　訓練Lv.{CurrentTrainingLevel()}";
        RefreshWeaponSheet();
        _weaponModal.transform.SetAsLastSibling();
        _weaponModal.SetActive(true);
        Canvas.ForceUpdateCanvases();
        LayoutWeaponGrid();
        if (_weaponScroll != null) _weaponScroll.verticalNormalizedPosition = 1f;
    }

    internal void SelectWeaponFilter(WeaponKind filter)
    {
        _weaponFilter = filter;
        RefreshWeaponSheet();
        LayoutWeaponGrid();
        if (_weaponScroll != null) _weaponScroll.verticalNormalizedPosition = 1f;
    }

    internal void SelectPreviewWeapon(string weaponId)
    {
        _previewWeaponId = weaponId;
        RefreshWeaponSheet();
    }

    internal void ConfirmWeaponSelection()
    {
        if (_pickerTarget == null || string.IsNullOrEmpty(_previewWeaponId)) return;
        ApplyWeaponSelection(_previewWeaponId);
        CloseModals();
        UiSoundPlayer.Play(UiSoundKind.Equip);
    }

    internal void OpenPersonalityPicker(bool isEnemy, int index)
    {
        _pickerTarget = new PickerTarget { IsEnemy = isEnemy, Index = index };
        _personalityModalTitle.text = isEnemy ? $"性格を選択（敵・固定{index + 1}）" : $"性格を選択（味方{index + 1}）";
        RefreshPersonalityCards();
        _personalityModal.transform.SetAsLastSibling();
        _personalityModal.SetActive(true);
    }

    internal void OpenCsvModal()
    {
        _csvField.SetTextWithoutNotify(CountryDevEnemyFormationCsv.Export(_world, _roster, _store));
        _csvStatus.text = "";
        _csvModal.transform.SetAsLastSibling();
        _csvModal.SetActive(true);
    }

    internal void CloseModals()
    {
        if (_weaponModal != null) _weaponModal.SetActive(false);
        if (_personalityModal != null) _personalityModal.SetActive(false);
        if (_csvModal != null) _csvModal.SetActive(false);
        _pickerTarget = null;
    }

    private void HandleEscape()
    {
        if (_weaponModal.activeSelf || _personalityModal.activeSelf || _csvModal.activeSelf)
        {
            CloseModals();
            UiSoundPlayer.Play(UiSoundKind.Cancel);
            return;
        }
        BackToSettings();
    }

    private void BackToSettings()
    {
        if (!IsOpen) return;
        CloseModals();
        _window.SetActive(false);
        _escape?.Disable();
        _onClosed?.Invoke(true);
    }

    private void BuildHeader(RectTransform shell)
    {
        var header = Kit.Node("Header", shell);
        header.anchorMin = new Vector2(0, 1); header.anchorMax = Vector2.one; header.pivot = new Vector2(.5f, 1);
        header.offsetMin = new Vector2(OuterPad, -8 - HeaderHeight); header.offsetMax = new Vector2(-OuterPad, -8);

        // 左: タイトル帯＋選択領地バッジ
        var left = Kit.Node("TitleArea", header);
        left.anchorMin = Vector2.zero; left.anchorMax = new Vector2(0, 1); left.pivot = new Vector2(0, .5f);
        left.offsetMin = Vector2.zero; left.offsetMax = new Vector2(ListWidth, 0);

        var banner = Kit.Slant(left, "TitleBanner", Theme.Panel, 20, 0);
        Kit.Place(banner.rectTransform, new Vector2(0, 1), Vector2.zero, new Vector2(ListWidth, 50));
        var accent = Kit.Node("Accent", banner.transform).gameObject.AddComponent<Image>();
        accent.color = Theme.Accent; accent.raycastTarget = false;
        accent.rectTransform.anchorMin = Vector2.zero; accent.rectTransform.anchorMax = new Vector2(0, 1);
        accent.rectTransform.offsetMin = Vector2.zero; accent.rectTransform.offsetMax = new Vector2(6, 0);
        var title = _kit.Label(banner.transform, "Title", 28, Theme.Text, Align.MidlineLeft, true);
        Kit.Fill(title.rectTransform, 20, 0, 16, 0);
        title.text = "敵編成を設定";

        var regionBox = _kit.Box(left, "RegionBadge", Theme.Recess, 8);
        regionBox.rectTransform.anchorMin = Vector2.zero; regionBox.rectTransform.anchorMax = new Vector2(1, 0);
        regionBox.rectTransform.pivot = new Vector2(.5f, 0);
        regionBox.rectTransform.offsetMin = new Vector2(0, 2); regionBox.rectTransform.offsetMax = new Vector2(0, 50);
        _selectedRegionBar = Kit.Node("NationBar", regionBox.transform).gameObject.AddComponent<Image>();
        _selectedRegionBar.raycastTarget = false;
        _selectedRegionBar.rectTransform.anchorMin = Vector2.zero; _selectedRegionBar.rectTransform.anchorMax = new Vector2(0, 1);
        _selectedRegionBar.rectTransform.offsetMin = Vector2.zero; _selectedRegionBar.rectTransform.offsetMax = new Vector2(6, 0);
        _selectedRegionLabel = _kit.Label(regionBox.transform, "Name", 20, Theme.Text, Align.MidlineLeft, true);
        Kit.Fill(_selectedRegionLabel.rectTransform, 14, 0, 74, 0);
        ConfigureAutoFit(_selectedRegionLabel, 14, 20);
        _selectedRegionLevel = _kit.Label(regionBox.transform, "Level", 19, Theme.AccentText, Align.MidlineRight, true);
        Kit.Place(_selectedRegionLevel.rectTransform, new Vector2(1, .5f), new Vector2(-10, 0), new Vector2(64, 34));
        ConfigureAutoFit(_selectedRegionLevel, 14, 19);

        // 右: CountryFormationView 準拠の二段戦力ゲージ
        var gauge = Kit.Fill(Kit.Node("Gauge", header), ListWidth + PaneGap, 0, 0, 0);
        _gaugeAllyPower = BuildGaugeSide(gauge, "Ally", 0, "味方", Kit.Ally, Align.Left);
        _gaugeEnemyPower = BuildGaugeSide(gauge, "Enemy", 1, "敵（目安）", Kit.Enemy, Align.Right);

        var bar = Kit.Node("Bar", gauge);
        bar.anchorMin = new Vector2(0, 1); bar.anchorMax = Vector2.one; bar.pivot = new Vector2(.5f, 1);
        bar.offsetMin = new Vector2(204, -48); bar.offsetMax = new Vector2(-204, -14);

        var allyArea = Kit.Node("AllyArea", bar);
        allyArea.anchorMin = Vector2.zero; allyArea.anchorMax = new Vector2(.5f, 1);
        allyArea.offsetMin = Vector2.zero; allyArea.offsetMax = new Vector2(-42, 0);
        _allyFill = Kit.Slant(allyArea, "Ally", Kit.Ally, 9).rectTransform;
        Kit.Fill(_allyFill);

        var enemyArea = Kit.Node("EnemyArea", bar);
        enemyArea.anchorMin = new Vector2(.5f, 0); enemyArea.anchorMax = Vector2.one;
        enemyArea.offsetMin = new Vector2(42, 0); enemyArea.offsetMax = Vector2.zero;
        _enemyFill = Kit.Slant(enemyArea, "Enemy", Kit.Enemy, 9).rectTransform;
        Kit.Fill(_enemyFill);

        var verdictBadge = Kit.Slant(bar, "Verdict", Theme.Ink, 12).rectTransform;
        verdictBadge.anchorMin = verdictBadge.anchorMax = verdictBadge.pivot = new Vector2(.5f, .5f);
        verdictBadge.sizeDelta = new Vector2(104, 42);
        _verdict = _kit.Label(verdictBadge, "Label", 24, Theme.Text, Align.Center, true);
        Kit.Fill(_verdict.rectTransform);

        var icons = Kit.Node("Icons", gauge);
        icons.anchorMin = Vector2.zero; icons.anchorMax = new Vector2(1, 0); icons.pivot = new Vector2(.5f, 0);
        icons.offsetMin = new Vector2(204, 6); icons.offsetMax = new Vector2(-204, 52);

        var vs = _kit.Label(icons, "VS", 22, Kit.Faint, Align.Center, true);
        Kit.Place(vs.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(48, 42));
        vs.text = "VS";

        _allyChipsRoot = Kit.Node("Allies", icons);
        _allyChipsRoot.anchorMin = Vector2.zero; _allyChipsRoot.anchorMax = new Vector2(.5f, 1);
        _allyChipsRoot.offsetMin = Vector2.zero; _allyChipsRoot.offsetMax = new Vector2(-32, 0);

        _enemyChipsRoot = Kit.Node("Enemies", icons);
        _enemyChipsRoot.anchorMin = new Vector2(.5f, 0); _enemyChipsRoot.anchorMax = Vector2.one;
        _enemyChipsRoot.offsetMin = new Vector2(32, 0); _enemyChipsRoot.offsetMax = Vector2.zero;
        var enemyLayout = _enemyChipsRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
        enemyLayout.spacing = ChipSpacing; enemyLayout.childAlignment = TextAnchor.MiddleLeft;
        enemyLayout.childControlWidth = enemyLayout.childControlHeight = false;
        enemyLayout.childForceExpandWidth = false;

        for (int i = 0; i < CountryDevEnemyFormation.PartySize; i++)
        {
            var slot = Kit.Node($"Enemy{i + 1}", _enemyChipsRoot);
            slot.sizeDelta = new Vector2(ChipSize, ChipSize);
            var img = slot.gameObject.AddComponent<Image>();
            img.preserveAspect = true; img.raycastTarget = false;
            var ring = Kit.Fill(Kit.Node("RandomRing", slot)).gameObject.AddComponent<CountryCircleGraphic>();
            ring.Configure(2.5f, true); ring.color = Theme.Border; ring.raycastTarget = false;
            var mark = _kit.Label(slot, "Mark", 20, Theme.Muted, Align.Center, true);
            Kit.Fill(mark.rectTransform);
            mark.text = "?";
            _enemyChips[i] = img;
            _enemyRandomRings[i] = ring;
            _enemyRandomMarks[i] = mark;
        }
    }

    private TextMeshProUGUI BuildGaugeSide(RectTransform gauge, string name, float anchor, string caption, Color color, Align alignment)
    {
        var label = _kit.Label(gauge, name + "Caption", 18, Kit.Faint, alignment);
        Kit.Place(label.rectTransform, new Vector2(anchor, 1), Vector2.zero, new Vector2(190, 22));
        label.text = caption;
        var value = _kit.Label(gauge, name + "Power", 36, color, alignment, true);
        Kit.Place(value.rectTransform, new Vector2(anchor, 1), new Vector2(0, -20), new Vector2(190, 56));
        ConfigureAutoFit(value, 22, 36);
        var total = _kit.Label(gauge, name + "Total", 17, Kit.Faint, alignment);
        Kit.Place(total.rectTransform, new Vector2(anchor, 0), new Vector2(0, 2), new Vector2(190, 22));
        total.text = "戦力合計";
        return value;
    }

    private void BuildBody(RectTransform shell)
    {
        var body = Kit.Fill(Kit.Node("Body", shell), OuterPad, FooterHeight + 10f, OuterPad, 8f + HeaderHeight + 8f);

        // 左欄: 国別フィルタタブ＋領地一覧
        var listPane = Kit.Node("RegionList", body);
        listPane.anchorMin = Vector2.zero; listPane.anchorMax = new Vector2(0, 1); listPane.pivot = new Vector2(0, .5f);
        listPane.offsetMin = Vector2.zero; listPane.offsetMax = new Vector2(ListWidth, 0);
        BuildNationFilterTabs(listPane);

        var regionScroll = _kit.Scroll(listPane, "Scroll", out var regionContent, 6);
        Kit.Fill((RectTransform)regionScroll.transform, 0, 0, 0, 48);
        BuildRegionRows(regionContent);

        // 右領域: 敵編成(53%) + テスト味方(47%)
        var work = Kit.Fill(Kit.Node("WorkArea", body), ListWidth + PaneGap, 0, 0, 0);

        var enemyPane = Kit.Node("EnemyPane", work);
        enemyPane.anchorMin = Vector2.zero; enemyPane.anchorMax = new Vector2(.53f, 1);
        enemyPane.offsetMin = Vector2.zero; enemyPane.offsetMax = new Vector2(-PaneGap * .5f, 0);
        BuildEnemyPane(enemyPane);

        var allyPane = Kit.Node("AllyPane", work);
        allyPane.anchorMin = new Vector2(.53f, 0); allyPane.anchorMax = Vector2.one;
        allyPane.offsetMin = new Vector2(PaneGap * .5f, 0); allyPane.offsetMax = Vector2.zero;
        BuildAllyPane(allyPane);
    }

    private void BuildNationFilterTabs(RectTransform pane)
    {
        var tabs = Kit.Node("NationTabs", pane);
        tabs.anchorMin = new Vector2(0, 1); tabs.anchorMax = Vector2.one; tabs.pivot = new Vector2(.5f, 1);
        tabs.offsetMin = new Vector2(0, -40); tabs.offsetMax = Vector2.zero;

        int totalTabs = 1 + _enemyNations.Length;
        for (int i = 0; i < totalTabs; i++)
        {
            int nationIndex = i == 0 ? -1 : _enemyNations[i - 1];
            string labelText = i == 0 ? "全" : CountryDevEnemyFormation.GetNationShortName(_world, nationIndex);
            var btn = _kit.Button(tabs, i == 0 ? "All" : $"Nation_{nationIndex}", Theme.Panel, 6);
            var rect = (RectTransform)btn.transform;
            rect.anchorMin = new Vector2(i / (float)totalTabs, 0);
            rect.anchorMax = new Vector2((i + 1) / (float)totalTabs, 1);
            rect.offsetMin = new Vector2(i == 0 ? 0 : 2, 0);
            rect.offsetMax = new Vector2(i == totalTabs - 1 ? 0 : -2, 0);

            if (nationIndex >= 0)
            {
                var dot = _kit.Box(btn.transform, "Dot", _world.Nations[nationIndex].Color, 3);
                Kit.Place(dot.rectTransform, new Vector2(0, .5f), new Vector2(6, 0), new Vector2(7, 7));
            }
            var label = _kit.Label(btn.transform, "Label", 18, Theme.Text, Align.Center, true);
            Kit.Fill(label.rectTransform, nationIndex >= 0 ? 16 : 4, 2, 4, 0);
            ConfigureAutoFit(label, 13, 18);
            label.text = labelText;

            var line = Kit.Node("Line", btn.transform).gameObject.AddComponent<Image>();
            line.color = Theme.Accent; line.raycastTarget = false;
            line.rectTransform.anchorMin = Vector2.zero; line.rectTransform.anchorMax = new Vector2(1, 0);
            line.rectTransform.offsetMin = new Vector2(6, 0); line.rectTransform.offsetMax = new Vector2(-6, 4);

            int captured = nationIndex;
            btn.onClick.AddListener(() => SetNationFilter(captured));
            _nationFilterButtons.Add(btn);
            _nationFilterFaces.Add((Image)btn.targetGraphic);
            _nationFilterLines.Add(line);
        }
    }

    private void BuildRegionRows(RectTransform content)
    {
        _regionRows.Clear();
        foreach (var desc in _descriptors)
        {
            var btn = _kit.Button(content, $"Region_{desc.RegionId}", Theme.Panel, 8);
            var root = (RectTransform)btn.transform;
            root.gameObject.AddComponent<LayoutElement>().preferredHeight = 76;
            int captured = desc.RegionIndex;
            btn.onClick.AddListener(() => { SelectRegionByIndex(captured); UiSoundPlayer.Play(UiSoundKind.Tab); });

            var marker = Kit.Node("Marker", root).gameObject.AddComponent<Image>();
            marker.color = Theme.Accent; marker.raycastTarget = false;
            marker.rectTransform.anchorMin = Vector2.zero; marker.rectTransform.anchorMax = new Vector2(0, 1);
            marker.rectTransform.offsetMin = Vector2.zero; marker.rectTransform.offsetMax = new Vector2(6, 0);

            var dot = _kit.Box(root, "Dot", desc.NationColor, 6);
            Kit.Place(dot.rectTransform, new Vector2(0, 1), new Vector2(16, -19), new Vector2(13, 13));

            var name = _kit.Label(root, "Name", 21, Theme.Text, Align.MidlineLeft, true);
            name.rectTransform.anchorMin = new Vector2(0, 1); name.rectTransform.anchorMax = Vector2.one;
            name.rectTransform.offsetMin = new Vector2(36, -40); name.rectTransform.offsetMax = new Vector2(-82, -8);
            ConfigureAutoFit(name, 14, 21);
            name.text = desc.Label;

            var lvBg = _kit.Box(root, "LevelBg", Theme.Recess, 6);
            Kit.Place(lvBg.rectTransform, Vector2.one, new Vector2(-10, -10), new Vector2(62, 26));
            var lv = _kit.Label(lvBg.transform, "Level", 17, Theme.AccentText, Align.Center, true);
            Kit.Fill(lv.rectTransform, 4, 0, 4, 0);
            lv.text = $"Lv.{desc.TrainingLevel}";

            var meta = _kit.Label(root, "Meta", 17, Theme.Muted, Align.MidlineLeft);
            meta.rectTransform.anchorMin = new Vector2(0, 0); meta.rectTransform.anchorMax = new Vector2(1, 0);
            meta.rectTransform.offsetMin = new Vector2(16, 7); meta.rectTransform.offsetMax = new Vector2(-102, 33);
            ConfigureAutoFit(meta, 13, 17);

            var icons = new Image[CountryDevEnemyFormation.MaxFixedSlots];
            for (int s = 0; s < icons.Length; s++)
            {
                var icon = Kit.Place(Kit.Node($"W{s}", root), new Vector2(1, 0),
                    new Vector2(-12 - (icons.Length - 1 - s) * 28, 9), new Vector2(24, 24)).gameObject.AddComponent<Image>();
                icon.preserveAspect = true; icon.raycastTarget = false;
                icons[s] = icon;
            }

            _regionRows.Add(new RegionRow
            {
                RegionIndex = desc.RegionIndex,
                NationIndex = desc.NationIndex,
                Button = btn,
                Face = (Image)btn.targetGraphic,
                Marker = marker,
                Dot = dot,
                Name = name,
                Level = lv,
                Meta = meta,
                Icons = icons,
            });
        }
    }

    private void BuildEnemyPane(RectTransform pane)
    {
        var head = Kit.Node("Head", pane);
        head.anchorMin = new Vector2(0, 1); head.anchorMax = Vector2.one; head.pivot = new Vector2(.5f, 1);
        head.offsetMin = new Vector2(0, -48); head.offsetMax = Vector2.zero;

        var title = _kit.Label(head, "Title", 24, Theme.Text, Align.MidlineLeft, true);
        Kit.Fill(title.rectTransform, 4, 0, 236, 0);
        ConfigureAutoFit(title, 17, 24);
        title.text = "敵編成（5人固定）";

        _fixed2Button = _kit.Button(head, "Fixed2", Theme.Panel, 8);
        Kit.Place((RectTransform)_fixed2Button.transform, new Vector2(1, .5f), new Vector2(-116, 0), new Vector2(108, 40));
        _fixed2Face = (Image)_fixed2Button.targetGraphic;
        _fixed2Label = _kit.Caption(_fixed2Button, "固定2人", 19, Theme.Text);
        ConfigureAutoFit(_fixed2Label, 14, 19);
        _fixed2Button.onClick.AddListener(() => SetFixedCount(2));

        _fixed3Button = _kit.Button(head, "Fixed3", Theme.Panel, 8);
        Kit.Place((RectTransform)_fixed3Button.transform, new Vector2(1, .5f), new Vector2(0, 0), new Vector2(108, 40));
        _fixed3Face = (Image)_fixed3Button.targetGraphic;
        _fixed3Label = _kit.Caption(_fixed3Button, "固定3人", 19, Theme.Text);
        ConfigureAutoFit(_fixed3Label, 14, 19);
        _fixed3Button.onClick.AddListener(() => SetFixedCount(3));

        var slots = Kit.Fill(Kit.Node("Slots", pane), 0, 0, 0, 56);
        const float gapNorm = 0.015f;
        float cardSpan = (1f - gapNorm * (CountryDevEnemyFormation.PartySize - 1)) / CountryDevEnemyFormation.PartySize;
        for (int i = 0; i < CountryDevEnemyFormation.PartySize; i++)
        {
            int slotIndex = i;
            float yMax = 1f - i * (cardSpan + gapNorm);
            float yMin = yMax - cardSpan;
            var root = Kit.Node($"EnemySlot_{i + 1}", slots);
            root.anchorMin = new Vector2(0, yMin); root.anchorMax = new Vector2(1, yMax);
            root.offsetMin = root.offsetMax = Vector2.zero;

            var cardFace = _kit.Box(root, "Face", Theme.Panel, 10);
            Kit.Fill(cardFace.rectTransform);

            var accent = Kit.Node("Accent", root).gameObject.AddComponent<Image>();
            accent.color = Theme.Accent; accent.raycastTarget = false;
            accent.rectTransform.anchorMin = Vector2.zero; accent.rectTransform.anchorMax = new Vector2(0, 1);
            accent.rectTransform.offsetMin = Vector2.zero; accent.rectTransform.offsetMax = new Vector2(6, 0);

            var badgeFace = _kit.Box(root, "Badge", Theme.Accent, 6);
            Kit.Place(badgeFace.rectTransform, new Vector2(0, 1), new Vector2(14, -15), new Vector2(96, 32));
            var badge = _kit.Label(badgeFace.transform, "Text", 17, Theme.Ink, Align.Center, true);
            Kit.Fill(badge.rectTransform, 4, 0, 4, 0);
            ConfigureAutoFit(badge, 13, 17);

            var weaponBtn = _kit.Button(root, "WeaponButton", Theme.Recess, 8);
            var wRect = (RectTransform)weaponBtn.transform;
            wRect.anchorMin = new Vector2(0, 1); wRect.anchorMax = Vector2.one;
            wRect.offsetMin = new Vector2(120, -54); wRect.offsetMax = new Vector2(-178, -8);
            var wIcon = Kit.Place(Kit.Node("Icon", weaponBtn.transform), new Vector2(0, .5f), new Vector2(8, 0), new Vector2(32, 32)).gameObject.AddComponent<Image>();
            wIcon.preserveAspect = true; wIcon.raycastTarget = false;
            var wLabel = _kit.Label(weaponBtn.transform, "Label", 21, Theme.Text, Align.MidlineLeft, true);
            Kit.Fill(wLabel.rectTransform, 48, 0, 28, 0);
            ConfigureAutoFit(wLabel, 14, 21);
            var wArrow = _kit.Label(weaponBtn.transform, "Arrow", 22, Theme.Muted, Align.Center);
            Kit.Place(wArrow.rectTransform, new Vector2(1, .5f), new Vector2(-8, 0), new Vector2(20, 28));
            wArrow.text = "›";
            weaponBtn.onClick.AddListener(() => OpenWeaponPicker(isEnemy: true, slotIndex));

            // CountryFormationView 準拠の斜め紙札の性格ボタン
            var pFace = Kit.Slant(root, "PersonalityButton", Theme.Paper, 10);
            pFace.raycastTarget = true;
            var pRect = pFace.rectTransform;
            pRect.anchorMin = Vector2.one; pRect.anchorMax = Vector2.one; pRect.pivot = Vector2.one;
            pRect.anchoredPosition = new Vector2(-12, -10); pRect.sizeDelta = new Vector2(154, 42);
            var persBtn = pFace.gameObject.AddComponent<Button>();
            persBtn.targetGraphic = pFace;
            var pColors = persBtn.colors;
            pColors.highlightedColor = new Color(1.04f, 1.04f, 1.04f);
            pColors.pressedColor = new Color(.88f, .86f, .82f);
            persBtn.colors = pColors;
            pFace.gameObject.AddComponent<UiButtonMotion>().Configure(false);
            var pLabel = _kit.Label(pFace.transform, "Label", 20, Theme.Ink, Align.MidlineLeft, true);
            Kit.Fill(pLabel.rectTransform, 14, 0, 28, 0);
            ConfigureAutoFit(pLabel, 14, 20);
            var pArrow = _kit.Label(pFace.transform, "Arrow", 22, Theme.PaperMuted, Align.Center, true);
            Kit.Place(pArrow.rectTransform, new Vector2(1, .5f), new Vector2(-10, 0), new Vector2(18, 28));
            pArrow.text = "›";
            persBtn.onClick.AddListener(() => OpenPersonalityPicker(isEnemy: true, slotIndex));

            var statsRow = Kit.Node("StatsRow", root);
            statsRow.anchorMin = new Vector2(0, 0); statsRow.anchorMax = new Vector2(1, 0);
            statsRow.offsetMin = new Vector2(16, 31); statsRow.offsetMax = new Vector2(-14, 59);
            var statTexts = new TextMeshProUGUI[5];
            for (int a = 0; a < 5; a++)
            {
                var st = _kit.Label(statsRow, StatNames[a], 17, Theme.Text, Align.MidlineLeft, true);
                st.rectTransform.anchorMin = new Vector2(a * 0.16f, 0);
                st.rectTransform.anchorMax = new Vector2((a + 1) * 0.16f, 1);
                st.rectTransform.offsetMin = st.rectTransform.offsetMax = Vector2.zero;
                ConfigureAutoFit(st, 12, 17);
                statTexts[a] = st;
            }
            var power = _kit.Label(statsRow, "Power", 19, Theme.Text, Align.MidlineRight, true);
            power.rectTransform.anchorMin = new Vector2(0.80f, 0); power.rectTransform.anchorMax = Vector2.one;
            power.rectTransform.offsetMin = power.rectTransform.offsetMax = Vector2.zero;
            ConfigureAutoFit(power, 13, 19);

            var bonus = _kit.Label(root, "Bonus", 15, Theme.Muted, Align.MidlineLeft, true);
            bonus.richText = true;
            bonus.rectTransform.anchorMin = new Vector2(0, 0); bonus.rectTransform.anchorMax = new Vector2(1, 0);
            bonus.rectTransform.offsetMin = new Vector2(16, 5); bonus.rectTransform.offsetMax = new Vector2(-92, 29);
            ConfigureAutoFit(bonus, 12, 15);

            var skillTag = _kit.Label(root, "SkillTag", 15, Theme.Muted, Align.MidlineRight);
            skillTag.rectTransform.anchorMin = new Vector2(1, 0); skillTag.rectTransform.anchorMax = new Vector2(1, 0);
            skillTag.rectTransform.pivot = new Vector2(1, 0);
            skillTag.rectTransform.anchoredPosition = new Vector2(-14, 5); skillTag.rectTransform.sizeDelta = new Vector2(74, 24);
            ConfigureAutoFit(skillTag, 12, 15);

            var randomTitle = _kit.Label(root, "RandomTitle", 20, Theme.Muted, Align.MidlineLeft, true);
            randomTitle.rectTransform.anchorMin = new Vector2(0, 1); randomTitle.rectTransform.anchorMax = Vector2.one;
            randomTitle.rectTransform.offsetMin = new Vector2(126, -50); randomTitle.rectTransform.offsetMax = new Vector2(-16, -12);
            ConfigureAutoFit(randomTitle, 15, 20);

            var randomDetail = _kit.Label(root, "RandomDetail", 17, Kit.Faint, Align.MidlineLeft);
            randomDetail.rectTransform.anchorMin = Vector2.zero; randomDetail.rectTransform.anchorMax = new Vector2(1, 0);
            randomDetail.rectTransform.offsetMin = new Vector2(16, 12); randomDetail.rectTransform.offsetMax = new Vector2(-16, 44);
            ConfigureAutoFit(randomDetail, 13, 17);

            _enemyCards[i] = new EnemySlotCard
            {
                Root = root,
                Face = cardFace,
                AccentBar = accent,
                BadgeFace = badgeFace,
                Badge = badge,
                WeaponButton = weaponBtn,
                WeaponIcon = wIcon,
                WeaponLabel = wLabel,
                PersonalityFace = pFace,
                PersonalityButton = persBtn,
                PersonalityLabel = pLabel,
                Power = power,
                Bonus = bonus,
                SkillTag = skillTag,
                RandomTitle = randomTitle,
                RandomDetail = randomDetail,
            };
            Array.Copy(statTexts, _enemyCards[i].StatTexts, 5);
        }
    }

    private void BuildAllyPane(RectTransform pane)
    {
        var head = Kit.Node("Head", pane);
        head.anchorMin = new Vector2(0, 1); head.anchorMax = Vector2.one; head.pivot = new Vector2(.5f, 1);
        head.offsetMin = new Vector2(0, -48); head.offsetMax = Vector2.zero;

        var title = _kit.Label(head, "Title", 23, Theme.Text, Align.MidlineLeft, true);
        Kit.Fill(title.rectTransform, 4, 0, 184, 0);
        ConfigureAutoFit(title, 16, 23);
        title.text = "テスト味方（訓練Lv.0連動）";
        _allyPaneTitle = title;

        _allyMinus = _kit.Button(head, "Minus", Theme.Panel, 8);
        Kit.Place((RectTransform)_allyMinus.transform, new Vector2(1, .5f), new Vector2(-124, 0), new Vector2(44, 40));
        _kit.Caption(_allyMinus, "−", 24, Theme.Text);
        _allyMinus.onClick.AddListener(() => ChangeAllyCount(-1));

        _allyCountLabel = _kit.Label(head, "Count", 22, Theme.Text, Align.Center, true);
        Kit.Place(_allyCountLabel.rectTransform, new Vector2(1, .5f), new Vector2(-52, 0), new Vector2(64, 40));
        ConfigureAutoFit(_allyCountLabel, 16, 22);

        _allyPlus = _kit.Button(head, "Plus", Theme.Panel, 8);
        Kit.Place((RectTransform)_allyPlus.transform, new Vector2(1, .5f), Vector2.zero, new Vector2(44, 40));
        _kit.Caption(_allyPlus, "＋", 24, Theme.Text);
        _allyPlus.onClick.AddListener(() => ChangeAllyCount(1));

        var presets = Kit.Node("Presets", pane);
        presets.anchorMin = new Vector2(0, 1); presets.anchorMax = Vector2.one; presets.pivot = new Vector2(.5f, 1);
        presets.offsetMin = new Vector2(0, -96); presets.offsetMax = new Vector2(0, -54);

        var kinds = new[]
        {
            CountryDevEnemyFormation.AllyPresetKind.Balanced5,
            CountryDevEnemyFormation.AllyPresetKind.Balanced3,
            CountryDevEnemyFormation.AllyPresetKind.Frontline5,
            CountryDevEnemyFormation.AllyPresetKind.Caster5,
        };
        for (int i = 0; i < kinds.Length; i++)
        {
            var preset = kinds[i];
            var btn = _kit.Button(presets, $"Preset_{preset}", Theme.Selected, 8);
            var rect = (RectTransform)btn.transform;
            rect.anchorMin = new Vector2(i / 4f, 0);
            rect.anchorMax = new Vector2((i + 1) / 4f, 1);
            rect.offsetMin = new Vector2(i == 0 ? 0 : 4, 0);
            rect.offsetMax = new Vector2(i == kinds.Length - 1 ? 0 : -4, 0);
            var label = _kit.Caption(btn, CountryDevEnemyFormation.PresetLabel(preset), 19, Theme.Text);
            ConfigureAutoFit(label, 14, 19);
            btn.onClick.AddListener(() => ApplyPreset(preset));
            _presetButtons[i] = btn;
        }

        var scroll = _kit.Scroll(pane, "Scroll", out _allyContent, 8);
        Kit.Fill((RectTransform)scroll.transform, 0, 0, 0, 104);
    }

    private void BuildFooter(RectTransform shell)
    {
        var footer = Kit.Node("Footer", shell);
        footer.anchorMin = Vector2.zero; footer.anchorMax = new Vector2(1, 0); footer.pivot = new Vector2(.5f, 0);
        footer.offsetMin = new Vector2(OuterPad, 0); footer.offsetMax = new Vector2(-OuterPad, FooterHeight);

        var back = _kit.Button(footer, "Back", Theme.Face, 10);
        Kit.Place((RectTransform)back.transform, new Vector2(0, .5f), Vector2.zero, new Vector2(216, 72));
        var backLabel = _kit.Caption(back, "‹ 設定へ戻る", 24, Theme.Ink);
        ConfigureAutoFit(backLabel, 17, 24);
        back.onClick.AddListener(BackToSettings);

        var csv = _kit.Button(footer, "Csv", Theme.Panel, 10);
        Kit.Place((RectTransform)csv.transform, new Vector2(0, .5f), new Vector2(230, 0), new Vector2(180, 72));
        var csvLabel = _kit.Caption(csv, "CSV 入出力", 23, Theme.Text);
        ConfigureAutoFit(csvLabel, 17, 23);
        csv.onClick.AddListener(OpenCsvModal);

        var reset = _kit.Button(footer, "ResetRegion", Theme.Panel, 10);
        Kit.Place((RectTransform)reset.transform, new Vector2(0, .5f), new Vector2(424, 0), new Vector2(214, 72));
        var resetLabel = _kit.Caption(reset, "この領地を初期化", 21, Theme.Text);
        ConfigureAutoFit(resetLabel, 16, 21);
        reset.onClick.AddListener(() =>
        {
            if (_selectedRegionIndex < 0) return;
            _store.ResetRegion(_world, _roster, _selectedRegionIndex);
            UiSoundPlayer.Play(UiSoundKind.Cancel);
            SetNotice($"「{CountryDevEnemyFormation.RegionLabel(_world, _selectedRegionIndex)}」を初期値へ戻した");
            RefreshAll();
        });

        _notice = _kit.Label(footer, "Notice", 21, Theme.AccentText, Align.MidlineLeft, true);
        Kit.Fill(_notice.rectTransform, 656, 10, 304, 10);
        ConfigureAutoFit(_notice, 14, 21);

        _startButton = _kit.Button(footer, "StartTestBattle", Theme.Accent, 10);
        Kit.Place((RectTransform)_startButton.transform, new Vector2(1, .5f), Vector2.zero, new Vector2(288, 72));
        var startLabel = _kit.Caption(_startButton, "テスト戦闘を開始 ›", 24, Theme.Ink);
        ConfigureAutoFit(startLabel, 17, 24);
        _startButton.onClick.AddListener(StartTestBattle);
    }

    // CountryWeaponSheet 準拠のフルオーバーレイ武器選択シート（60枚プール再利用）
    private void BuildWeaponSheet(RectTransform shell)
    {
        var overlay = _kit.Box(shell, "WeaponSheet", Color.clear, 0);
        overlay.raycastTarget = false;
        Kit.Fill(overlay.rectTransform);
        _weaponModal = overlay.gameObject;

        var sheetBack = _kit.Box(overlay.transform, "SheetBack", Theme.Background, 0);
        sheetBack.raycastTarget = true;
        Kit.Fill(sheetBack.rectTransform, -2000, -2000, -2000, -2000);

        var compare = Kit.Node("Compare", overlay.transform);
        compare.anchorMin = new Vector2(1, 0); compare.anchorMax = Vector2.one; compare.pivot = new Vector2(1, .5f);
        compare.offsetMin = new Vector2(-CompareWidth, 0); compare.offsetMax = Vector2.zero;
        var compareBack = _kit.Box(compare, "Back", Theme.Recess, 0);
        Kit.Fill(compareBack.rectTransform, 0, -2000, -2000, -2000);
        var edge = _kit.Box(compare, "Edge", Theme.Line, 0).rectTransform;
        edge.anchorMin = Vector2.zero; edge.anchorMax = new Vector2(0, 1);
        edge.offsetMin = new Vector2(0, -2000); edge.offsetMax = new Vector2(2, 2000);

        _compareTarget = _kit.Label(compare, "Target", 20, Theme.Muted, Align.Center, true);
        Kit.Place(_compareTarget.rectTransform, new Vector2(.5f, 1), new Vector2(0, -16), new Vector2(CompareWidth - 36, 32));
        ConfigureAutoFit(_compareTarget, 15, 20);

        _compareWeaponName = _kit.Label(compare, "WeaponName", 30, Theme.Text, Align.Center, true);
        Kit.Place(_compareWeaponName.rectTransform, new Vector2(.5f, 1), new Vector2(0, -50), new Vector2(CompareWidth - 40, 42));
        ConfigureAutoFit(_compareWeaponName, 20, 30);

        _compareBonus = _kit.Label(compare, "WeaponBonus", 20, Theme.Text, Align.Center, true);
        _compareBonus.richText = true;
        Kit.Place(_compareBonus.rectTransform, new Vector2(.5f, 1), new Vector2(0, -96), new Vector2(CompareWidth - 40, 30));
        ConfigureAutoFit(_compareBonus, 14, 20);

        var radarNode = Kit.Place(Kit.Node("Radar", compare), new Vector2(.5f, 1), new Vector2(0, -178), new Vector2(172, 172));
        _compareRadar = radarNode.gameObject.AddComponent<CountryRadarGraphic>();
        _compareRadar.color = new Color(1, 1, 1, .28f);
        _compareRadar.raycastTarget = false;
        for (int i = 0; i < 5; i++)
        {
            var lbl = _kit.Label(radarNode, StatNames[i], 22, Kit.Faint, Align.Center, true);
            lbl.text = StatNames[i];
            Kit.Place(lbl.rectTransform, new Vector2(.5f, .5f),
                CountryRadarGraphic.Point(new Rect(-86, -86, 172, 172), i, 1.25f), new Vector2(88, 28));
            _compareRadarLabels[i] = lbl;
        }
        CountryFormationView.CreateRadarLegend(_kit, compare, new Vector2(.5f, 1), new Vector2(0, -396), 30, 19);

        for (int i = 0; i < 6; i++)
        {
            float y = -444 - i * 44;
            var stat = _kit.Label(compare, "Stat" + i, 24, Kit.Faint, Align.MidlineLeft, i == 5);
            Kit.Place(stat.rectTransform, new Vector2(0, 1), new Vector2(24, y), new Vector2(76, 40));
            stat.text = i < 5 ? StatNames[i] : "戦力";
            _compareStatLabels[i] = stat;
            if (i < 5)
            {
                var track = _kit.Bar(compare, "Bar" + i, out _compareBars[i]);
                Kit.Place(track.rectTransform, new Vector2(0, 1), new Vector2(104, y - 14), new Vector2(160, 12));
            }
            _compareBefore[i] = _kit.Label(compare, "Before" + i, 24, Kit.Faint, Align.MidlineRight);
            Kit.Place(_compareBefore[i].rectTransform, new Vector2(0, 1), new Vector2(272, y), new Vector2(76, 40));
            _compareArrows[i] = _kit.Label(compare, "Arrow" + i, 24, Kit.Faint, Align.Center);
            Kit.Place(_compareArrows[i].rectTransform, new Vector2(0, 1), new Vector2(348, y), new Vector2(30, 40));
            _compareAfter[i] = _kit.Label(compare, "After" + i, 28, Theme.Text, Align.MidlineLeft, true);
            Kit.Place(_compareAfter[i].rectTransform, new Vector2(0, 1), new Vector2(380, y), new Vector2(96, i == 5 ? 44 : 40));
            if (i == 5) ConfigureAutoFit(_compareAfter[i], 20, 28);
        }

        _weaponConfirm = _kit.Button(compare, "Confirm", Theme.Accent, 10);
        var confirmRect = (RectTransform)_weaponConfirm.transform;
        confirmRect.anchorMin = Vector2.zero; confirmRect.anchorMax = new Vector2(1, 0);
        confirmRect.offsetMin = new Vector2(24, 18); confirmRect.offsetMax = new Vector2(-24, 94);
        _weaponConfirmLabel = _kit.Caption(_weaponConfirm, "装備する", 28, Theme.Ink);
        _weaponConfirm.onClick.AddListener(ConfirmWeaponSelection);

        // 左: 武器種フィルタタブ＋プール済みグリッド
        var content = Kit.Fill(Kit.Node("Content", overlay.transform), 20, 16, CompareWidth + 20, 16);
        var bar = Kit.Node("Bar", content);
        bar.anchorMin = new Vector2(0, 1); bar.anchorMax = Vector2.one; bar.pivot = new Vector2(.5f, 1);
        bar.offsetMin = new Vector2(0, -76); bar.offsetMax = Vector2.zero;

        var close = _kit.Button(bar, "Close", Theme.Face, 10);
        Kit.Place((RectTransform)close.transform, new Vector2(1, .5f), Vector2.zero, new Vector2(152, 64));
        _kit.Caption(close, "閉じる", 26, Theme.Ink);
        close.onClick.AddListener(CloseModals);

        var tabs = Kit.Fill(Kit.Node("Filters", bar), 0, 0, 172, 0);
        var tabLayout = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
        tabLayout.spacing = 8; tabLayout.childControlWidth = tabLayout.childControlHeight = false;
        tabLayout.childForceExpandWidth = false; tabLayout.childAlignment = TextAnchor.MiddleLeft;
        foreach (WeaponKind kind in Enum.GetValues(typeof(WeaponKind)))
        {
            var filter = kind;
            var btn = _kit.Button(tabs, kind.ToString(), Color.clear, 0);
            ((RectTransform)btn.transform).sizeDelta = new Vector2(92, 68);
            if (kind == WeaponKind.Unarmed)
                _kit.Caption(btn, "全", 30, Theme.Text);
            else
            {
                var icon = Kit.Place(Kit.Node("Icon", btn.transform), new Vector2(.5f, .5f), new Vector2(0, 4), new Vector2(52, 52)).gameObject.AddComponent<Image>();
                icon.sprite = _weaponIcon(kind); icon.preserveAspect = true; icon.raycastTarget = false;
            }
            var line = _kit.Box(btn.transform, "Selected", Theme.Accent, 0);
            line.rectTransform.anchorMin = Vector2.zero; line.rectTransform.anchorMax = new Vector2(1, 0);
            line.rectTransform.offsetMin = new Vector2(8, 0); line.rectTransform.offsetMax = new Vector2(-8, 6);
            btn.onClick.AddListener(() => { SelectWeaponFilter(filter); UiSoundPlayer.Play(UiSoundKind.Tab); });
            _weaponTabs.Add((filter, btn, line));
        }

        _weaponScroll = _kit.Scroll(content, "Weapons", out var scrollContent, 0);
        Kit.Fill((RectTransform)_weaponScroll.transform, 0, 0, 0, 88);
        var scrollLayout = scrollContent.GetComponent<VerticalLayoutGroup>();
        scrollLayout.childControlHeight = true;
        scrollLayout.padding = new RectOffset(4, 4, 8, 20);

        _weaponGrid = Kit.Node("Grid", scrollContent);
        var grid = _weaponGrid.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(246, 126);
        grid.spacing = new Vector2(12, 14);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 5;
        _weaponGridLayout = grid;

        // 全60武器分のカードを初回生成し、以後は再利用する
        if (_roster != null && _roster.Weapons != null)
        {
            for (int i = 0; i < _roster.Weapons.Length; i++)
            {
                var weapon = _roster.Weapons[i];
                if (weapon != null) _weaponCards.Add(CreateWeaponCard(weapon));
            }
        }
        _weaponModal.SetActive(false);
    }

    private WeaponCard CreateWeaponCard(CountryWeaponDefinition weapon)
    {
        var btn = _kit.Button(_weaponGrid, weapon.Id, Theme.Panel, 10);
        var rim = _kit.Box(btn.transform, "Rim", Theme.Accent, 12);
        Kit.Fill(rim.rectTransform, -4, -4, -4, -4);
        rim.transform.SetAsFirstSibling();
        var face = _kit.Box(btn.transform, "Face", Theme.Panel, 10);
        Kit.Fill(face.rectTransform);
        face.transform.SetSiblingIndex(1);
        btn.targetGraphic = face;

        var icon = Kit.Place(Kit.Node("Icon", btn.transform), new Vector2(0, 1), new Vector2(12, -32), new Vector2(54, 54)).gameObject.AddComponent<Image>();
        icon.sprite = _weaponIcon(weapon.Kind); icon.preserveAspect = true; icon.raycastTarget = false;

        var name = _kit.Label(btn.transform, "Name", 22, Theme.Text, Align.MidlineLeft, true);
        name.rectTransform.anchorMin = new Vector2(0, 1); name.rectTransform.anchorMax = Vector2.one;
        name.rectTransform.offsetMin = new Vector2(74, -78); name.rectTransform.offsetMax = new Vector2(-10, -40);
        ConfigureAutoFit(name, 15, 22);
        name.text = weapon.Name;

        var bonus = _kit.Label(btn.transform, "Bonus", 16, Theme.Muted, Align.MidlineLeft, true);
        bonus.richText = true;
        bonus.rectTransform.anchorMin = Vector2.zero; bonus.rectTransform.anchorMax = new Vector2(1, 0);
        bonus.rectTransform.offsetMin = new Vector2(12, 10); bonus.rectTransform.offsetMax = new Vector2(-10, 42);
        ConfigureAutoFit(bonus, 12, 16);
        bonus.text = CountryDevEnemyFormation.FormatWeaponBonusRichText(_roster, weapon.Id);

        var tagFace = Kit.Slant(btn.transform, "Tag", Kit.Gain, 8);
        Kit.Place(tagFace.rectTransform, new Vector2(0, 1), new Vector2(6, -6), new Vector2(82, 24));
        var tagLabel = _kit.Label(tagFace.transform, "Label", 15, Theme.Ink, Align.Center, true);
        Kit.Fill(tagLabel.rectTransform, 4, 0, 4, 0);
        ConfigureAutoFit(tagLabel, 12, 15);

        var deltaFace = Kit.Slant(btn.transform, "Delta", new Color(Theme.Ink.r, Theme.Ink.g, Theme.Ink.b, .9f), 8);
        Kit.Place(deltaFace.rectTransform, Vector2.one, new Vector2(-6, -6), new Vector2(76, 26));
        var deltaLabel = _kit.Label(deltaFace.transform, "Label", 17, Theme.Text, Align.Center, true);
        Kit.Fill(deltaLabel.rectTransform, 4, 0, 4, 0);
        ConfigureAutoFit(deltaLabel, 13, 17);

        string id = weapon.Id;
        btn.onClick.AddListener(() =>
        {
            double now = Time.unscaledTimeAsDouble;
            bool dbl = _lastWeaponClickId == id && now - _lastWeaponClickTime <= .35d;
            _lastWeaponClickId = dbl ? null : id;
            _lastWeaponClickTime = now;
            _previewWeaponId = id;
            if (dbl) ConfirmWeaponSelection();
            else { RefreshWeaponSheet(); UiSoundPlayer.Play(UiSoundKind.Tab); }
        });

        return new WeaponCard
        {
            Weapon = weapon,
            Button = btn,
            Face = face,
            Rim = rim,
            Icon = icon,
            Name = name,
            Bonus = bonus,
            TagFace = tagFace,
            TagLabel = tagLabel,
            DeltaFace = deltaFace,
            DeltaLabel = deltaLabel,
        };
    }

    private void BuildPersonalityModal(RectTransform shell)
    {
        var panel = CreateModal(shell, "PersonalityModal", new Vector2(1180, 650), out _personalityModal, out _personalityModalTitle);
        var gridRoot = Kit.Fill(Kit.Node("Grid", panel), 28, 24, 28, 92);
        var grid = gridRoot.gameObject.AddComponent<GridLayoutGroup>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.cellSize = new Vector2(362, 120);
        grid.spacing = new Vector2(18, 16);

        _personalityCards.Clear();
        foreach (var kind in CombatAiPersonalityProfile.BuiltInKinds)
        {
            var btn = _kit.Button(gridRoot, kind.ToString(), Theme.Panel, 10);
            var bar = Kit.Node("SelectedBar", btn.transform).gameObject.AddComponent<Image>();
            bar.color = Theme.Accent; bar.raycastTarget = false;
            bar.rectTransform.anchorMin = Vector2.zero; bar.rectTransform.anchorMax = new Vector2(0, 1);
            bar.rectTransform.offsetMin = Vector2.zero; bar.rectTransform.offsetMax = new Vector2(6, 0);

            var pill = Kit.Slant(btn.transform, "PaperTag", Theme.Paper, 10);
            Kit.Place(pill.rectTransform, new Vector2(0, 1), new Vector2(16, -14), new Vector2(152, 38));
            var name = _kit.Label(pill.transform, "Name", 22, Theme.Ink, Align.Center, true);
            Kit.Fill(name.rectTransform, 8, 0, 8, 0);
            ConfigureAutoFit(name, 16, 22);
            name.text = CombatAiPersonalityProfile.GetDisplayNameJapanese(kind);

            var desc = _kit.Label(btn.transform, "Desc", 19, Theme.Muted, Align.TopLeft);
            desc.richText = true;
            desc.textWrappingMode = TextWrappingModes.Normal;
            desc.overflowMode = TextOverflowModes.Ellipsis;
            desc.rectTransform.anchorMin = Vector2.zero; desc.rectTransform.anchorMax = new Vector2(1, 0);
            desc.rectTransform.offsetMin = new Vector2(18, 10); desc.rectTransform.offsetMax = new Vector2(-14, 62);
            desc.text = CountryDevEnemyFormation.PersonalitySummaryRichText(kind);

            var chosen = kind;
            btn.onClick.AddListener(() =>
            {
                ApplyPersonalitySelection(chosen);
                CloseModals();
                UiSoundPlayer.Play(UiSoundKind.Equip);
            });

            _personalityCards.Add(new PersonalityCard
            {
                Kind = kind,
                Button = btn,
                Face = (Image)btn.targetGraphic,
                SelectedBar = bar,
                Desc = desc,
            });
        }
        _personalityModal.SetActive(false);
    }

    private void BuildCsvModal(RectTransform shell)
    {
        var panel = CreateModal(shell, "CsvModal", new Vector2(1500, 830), out _csvModal, out var title);
        title.text = $"CSV 入出力（全{_descriptors.Count}領地）";

        var fieldRect = Kit.Fill(Kit.Node("Input", panel), 28, 164, 28, 88);
        var frame = _kit.Box(fieldRect, "Frame", Theme.Border, 8);
        Kit.Fill(frame.rectTransform);
        var surface = _kit.Box(fieldRect, "Surface", Theme.Recess, 6);
        Kit.Fill(surface.rectTransform, 2, 2, 2, 2);

        var viewport = Kit.Fill(Kit.Node("Viewport", fieldRect), 18, 14, 18, 14);
        viewport.gameObject.AddComponent<RectMask2D>();
        var text = _kit.Label(viewport, "Text", 14, Theme.Text, Align.TopLeft);
        Kit.Fill(text.rectTransform);
        text.richText = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;

        _csvField = fieldRect.gameObject.AddComponent<TMP_InputField>();
        _csvField.textViewport = viewport;
        _csvField.textComponent = text;
        _csvField.fontAsset = text.font;
        _csvField.pointSize = 14;
        _csvField.lineType = TMP_InputField.LineType.MultiLineNewline;
        _csvField.targetGraphic = surface;
        _csvField.customCaretColor = true;
        _csvField.caretColor = Theme.Accent;
        _csvField.selectionColor = new Color(.88f, .78f, .58f, .35f);
        _csvField.richText = false;

        var hint = _kit.Label(panel, "Hint", 19, Theme.Muted, Align.MidlineLeft);
        hint.rectTransform.anchorMin = Vector2.zero; hint.rectTransform.anchorMax = new Vector2(1, 0);
        hint.rectTransform.offsetMin = new Vector2(30, 128); hint.rectTransform.offsetMax = new Vector2(-30, 160);
        ConfigureAutoFit(hint, 14, 19);
        hint.text = "日数・訓練Lvは領地ごとの距離で自動決定されるため読込時は無視";

        _csvStatus = _kit.Label(panel, "Status", 21, Theme.AccentText, Align.MidlineLeft, true);
        _csvStatus.rectTransform.anchorMin = Vector2.zero; _csvStatus.rectTransform.anchorMax = new Vector2(1, 0);
        _csvStatus.rectTransform.offsetMin = new Vector2(30, 92); _csvStatus.rectTransform.offsetMax = new Vector2(-30, 126);
        ConfigureAutoFit(_csvStatus, 14, 21);

        var row = Kit.Node("Buttons", panel);
        row.anchorMin = Vector2.zero; row.anchorMax = new Vector2(1, 0); row.pivot = new Vector2(.5f, 0);
        row.offsetMin = new Vector2(28, 20); row.offsetMax = new Vector2(-28, 86);

        var defs = new (string Name, string Label, Color Color, Color Ink, Action Click)[]
        {
            ("ExportFile", "ファイル保存 / DL", Theme.Panel, Theme.Text, () =>
            {
                string csv = CountryDevEnemyFormationCsv.Export(_world, _roster, _store);
                _csvField.SetTextWithoutNotify(csv);
                _csvBridge.ExportFile("enemy_formations.csv", csv,
                    ok => { _csvStatus.color = Kit.Gain; _csvStatus.text = ok; SetNotice(ok); },
                    err => { _csvStatus.color = Kit.Loss; _csvStatus.text = err; });
            }),
            ("ImportFile", "ファイル読込", Theme.Panel, Theme.Text, () =>
            {
                _csvBridge.ImportFile(ApplyCsvText, err => { _csvStatus.color = Kit.Loss; _csvStatus.text = err; });
            }),
            ("Copy", "コピー", Theme.Panel, Theme.Text, () =>
            {
                _csvBridge.CopyText(
                    _csvField.text,
                    ok => { _csvStatus.color = Kit.Gain; _csvStatus.text = ok; },
                    err => { _csvStatus.color = Kit.Loss; _csvStatus.text = err; });
            }),
            ("ApplyText", "入力欄から反映", Theme.Accent, Theme.Ink, () => ApplyCsvText(_csvField.text)),
            ("CloseCsv", "閉じる", Theme.Face, Theme.Ink, CloseModals),
        };
        for (int i = 0; i < defs.Length; i++)
        {
            var def = defs[i];
            var btn = _kit.Button(row, def.Name, def.Color, 8);
            var rect = (RectTransform)btn.transform;
            rect.anchorMin = new Vector2(i / (float)defs.Length, 0);
            rect.anchorMax = new Vector2((i + 1) / (float)defs.Length, 1);
            rect.offsetMin = new Vector2(i == 0 ? 0 : 6, 0);
            rect.offsetMax = new Vector2(i == defs.Length - 1 ? 0 : -6, 0);
            var label = _kit.Caption(btn, def.Label, 22, def.Ink);
            ConfigureAutoFit(label, 15, 22);
            btn.onClick.AddListener(() => def.Click());
        }
        _csvModal.SetActive(false);
    }

    private RectTransform CreateModal(RectTransform shell, string name, Vector2 size, out GameObject modal, out TextMeshProUGUI title)
    {
        modal = Kit.Fill(Kit.Node(name, shell)).gameObject;
        var dim = Kit.Fill(Kit.Node("Dim", modal.transform)).gameObject.AddComponent<Image>();
        dim.color = Kit.Veil; dim.raycastTarget = true;
        var dismiss = dim.gameObject.AddComponent<Button>();
        dismiss.targetGraphic = dim; dismiss.transition = Selectable.Transition.None;
        dismiss.onClick.AddListener(CloseModals);

        var panel = _kit.Box(modal.transform, "Panel", Theme.Border, 14);
        Kit.Place(panel.rectTransform, new Vector2(.5f, .5f), Vector2.zero, size);
        panel.raycastTarget = true;

        var surface = _kit.Box(panel.transform, "Surface", Theme.Background, 12);
        Kit.Fill(surface.rectTransform, 2, 2, 2, 2);
        surface.raycastTarget = true;

        title = _kit.Label(panel.transform, "Title", 30, Theme.Text, Align.MidlineLeft, true);
        title.rectTransform.anchorMin = new Vector2(0, 1); title.rectTransform.anchorMax = Vector2.one;
        title.rectTransform.offsetMin = new Vector2(28, -76); title.rectTransform.offsetMax = new Vector2(-96, -16);
        ConfigureAutoFit(title, 20, 30);

        var close = _kit.Button(panel.transform, "Close", Theme.Panel, 8);
        Kit.Place((RectTransform)close.transform, Vector2.one, new Vector2(-20, -16), new Vector2(60, 56));
        _kit.Caption(close, "×", 30, Theme.Text);
        close.onClick.AddListener(CloseModals);

        return panel.rectTransform;
    }

    private void ApplyCsvText(string csv)
    {
        _csvField.SetTextWithoutNotify(csv ?? "");
        if (!CountryDevEnemyFormationCsv.TryImport(csv, _world, _roster, _store, out int updated, out string error))
        {
            _csvStatus.color = Kit.Loss;
            _csvStatus.text = error;
            UiSoundPlayer.Play(UiSoundKind.Cancel);
            return;
        }
        _csvField.SetTextWithoutNotify(CountryDevEnemyFormationCsv.Export(_world, _roster, _store));
        _csvStatus.color = Kit.Gain;
        string msg = $"{updated}領地の敵編成を読み込んだ";
        _csvStatus.text = msg;
        SetNotice(msg);
        UiSoundPlayer.Play(UiSoundKind.Equip);
        RefreshAll();
    }

    private void RefreshWeaponSheet()
    {
        if (_pickerTarget == null) return;
        int level = CurrentTrainingLevel();
        string currentId = CurrentWeaponId(_pickerTarget);
        var personality = CurrentPersonality(_pickerTarget);
        var currentUnit = CountryDevEnemyFormation.BuildComputedUnit(_roster, currentId, personality, level);
        int recommendedTier = CountryDevEnemyFormation.RandomTierTarget(level);

        for (int i = 0; i < _weaponTabs.Count; i++)
            _weaponTabs[i].Line.enabled = _weaponTabs[i].Filter == _weaponFilter;

        for (int i = 0; i < _weaponCards.Count; i++)
        {
            var card = _weaponCards[i];
            bool visible = _weaponFilter == WeaponKind.Unarmed || card.Weapon.Kind == _weaponFilter;
            card.Button.gameObject.SetActive(visible);
            if (!visible) continue;

            bool selected = card.Weapon.Id == _previewWeaponId;
            bool equipped = card.Weapon.Id == currentId;
            bool rec = recommendedTier < 5 ? card.Weapon.Tier == recommendedTier : card.Weapon.Tier >= 5;
            var candidate = CountryDevEnemyFormation.BuildComputedUnit(_roster, card.Weapon.Id, personality, level);
            int delta = candidate.Power - currentUnit.Power;

            card.Rim.enabled = selected;
            card.Face.color = selected ? Theme.Selected : Theme.Panel;

            if (equipped)
            {
                card.TagFace.gameObject.SetActive(true);
                card.TagFace.color = Theme.Accent;
                card.TagLabel.text = "装備中";
            }
            else if (rec)
            {
                card.TagFace.gameObject.SetActive(true);
                card.TagFace.color = Kit.Gain;
                card.TagLabel.text = "標準段階";
            }
            else
            {
                card.TagFace.gameObject.SetActive(false);
            }

            card.DeltaFace.gameObject.SetActive(!equipped && delta != 0);
            card.DeltaLabel.text = Kit.Signed(delta);
            card.DeltaLabel.color = delta > 0 ? Kit.Gain : Kit.Loss;
        }

        var previewUnit = CountryDevEnemyFormation.BuildComputedUnit(_roster, _previewWeaponId, personality, level);
        _compareWeaponName.text = previewUnit.Weapon.Name;
        _compareBonus.text = CountryDevEnemyFormation.FormatWeaponBonusRichText(_roster, previewUnit.Weapon.Id);

        float scale = CountryDevEnemyFormation.RadarScale(_roster, level);
        _compareRadar.Show(CountryDevEnemyFormation.BuildUnitRadarSeries(_roster, previewUnit.Weapon.Id, personality, level, scale));

        int[] prevVals = CountryFormationView.Values(currentUnit.BattleStats);
        int[] nextVals = CountryFormationView.Values(previewUnit.BattleStats);
        var kind = previewUnit.Weapon.Kind;
        for (int i = 0; i < 6; i++)
        {
            bool used = i == 5 || CountryFormationView.UsesStat(kind, i);
            if (i < 5) _compareRadarLabels[i].color = used ? Kit.Faint : Kit.Unused;
            int oldVal = i < 5 ? prevVals[i] : currentUnit.Power;
            int newVal = i < 5 ? nextVals[i] : previewUnit.Power;
            _compareStatLabels[i].color = used ? Kit.Faint : Kit.Unused;
            _compareBefore[i].text = oldVal.ToString();
            _compareBefore[i].color = used ? Kit.Faint : Kit.Unused;
            _compareArrows[i].text = "›";
            _compareArrows[i].color = used ? Kit.Faint : Kit.Unused;
            _compareAfter[i].text = newVal.ToString();
            _compareAfter[i].color = newVal != oldVal ? (newVal > oldVal ? Kit.Gain : Kit.Loss) : (used ? Theme.Text : Kit.Unused);
            if (i < 5)
            {
                float norm = (i == 0 ? newVal / 4f : newVal) / Mathf.Max(1f, scale);
                Kit.SetBar(_compareBars[i], norm);
                _compareBars[i].color = newVal > oldVal ? Kit.Gain : newVal < oldVal ? Kit.Loss : (used ? Theme.Face : Kit.Track);
            }
        }

        bool isSame = _previewWeaponId == currentId;
        _weaponConfirm.interactable = !isSame;
        _weaponConfirmLabel.text = isSame ? "装備中" : "この武器にする";
    }

    private void RefreshPersonalityCards()
    {
        var current = _pickerTarget != null ? CurrentPersonality(_pickerTarget) : CombatAiPersonalityKind.Neutral;
        foreach (var card in _personalityCards)
        {
            bool selected = card.Kind == current;
            card.Face.color = selected ? Theme.Selected : Theme.Panel;
            card.SelectedBar.enabled = selected;
        }
    }

    private string CurrentWeaponId(PickerTarget target)
    {
        if (target.IsEnemy)
            return _store.GetRegionFormationReadOnly(_world, _roster, _selectedRegionIndex).FixedSlots[target.Index].WeaponId;
        var allies = _store.GetAlliesReadOnly(_roster, CurrentTrainingLevel());
        return target.Index < allies.Count ? allies[target.Index].WeaponId : "";
    }

    private CombatAiPersonalityKind CurrentPersonality(PickerTarget target)
    {
        if (target.IsEnemy)
            return _store.GetRegionFormationReadOnly(_world, _roster, _selectedRegionIndex).FixedSlots[target.Index].Personality;
        var allies = _store.GetAlliesReadOnly(_roster, CurrentTrainingLevel());
        return target.Index < allies.Count ? allies[target.Index].Personality : CombatAiPersonalityKind.Neutral;
    }

    private void ApplyWeaponSelection(string weaponId)
    {
        if (_pickerTarget == null) return;
        if (_pickerTarget.IsEnemy)
        {
            var formation = _store.GetRegionFormation(_world, _roster, _selectedRegionIndex);
            formation.FixedSlots[_pickerTarget.Index].WeaponId = weaponId;
            _store.SetRegionFormation(_world, _roster, _selectedRegionIndex, formation);
        }
        else
        {
            var allies = _store.GetAllies(_roster, CurrentTrainingLevel()).ToList();
            if (_pickerTarget.Index >= 0 && _pickerTarget.Index < allies.Count)
            {
                allies[_pickerTarget.Index].WeaponId = weaponId;
                _store.SetAllies(allies);
            }
        }
        RefreshAll();
    }

    private void ApplyPersonalitySelection(CombatAiPersonalityKind personality)
    {
        if (_pickerTarget == null) return;
        if (_pickerTarget.IsEnemy)
        {
            var formation = _store.GetRegionFormation(_world, _roster, _selectedRegionIndex);
            formation.FixedSlots[_pickerTarget.Index].Personality = personality;
            _store.SetRegionFormation(_world, _roster, _selectedRegionIndex, formation);
        }
        else
        {
            var allies = _store.GetAllies(_roster, CurrentTrainingLevel()).ToList();
            if (_pickerTarget.Index >= 0 && _pickerTarget.Index < allies.Count)
            {
                allies[_pickerTarget.Index].Personality = personality;
                _store.SetAllies(allies);
            }
        }
        RefreshAll();
    }

    private void ChangeAllyCount(int delta)
    {
        int level = CurrentTrainingLevel();
        var allies = _store.GetAllies(_roster, level).ToList();
        int next = Math.Clamp(allies.Count + delta, CountryDevEnemyFormation.MinAllyCount, CountryDevEnemyFormation.MaxAllyCount);
        if (next == allies.Count) return;
        while (allies.Count < next)
        {
            var kind = WeaponKinds[allies.Count % WeaponKinds.Length];
            allies.Add(new CountryDevEnemyFormation.UnitSpec(
                CountryDevEnemyFormation.DefaultWeaponIdForKind(_roster, kind, level),
                CombatAiPersonalityKind.Neutral));
        }
        while (allies.Count > next) allies.RemoveAt(allies.Count - 1);
        _store.SetAllies(allies);
        UiSoundPlayer.Play(UiSoundKind.Step);
        RefreshAll();
    }

    private void RemoveAllyAt(int index)
    {
        int level = CurrentTrainingLevel();
        var allies = _store.GetAllies(_roster, level).ToList();
        if (allies.Count <= CountryDevEnemyFormation.MinAllyCount || index < 0 || index >= allies.Count) return;
        allies.RemoveAt(index);
        _store.SetAllies(allies);
        UiSoundPlayer.Play(UiSoundKind.Cancel);
        RefreshAll();
    }

    private void StartTestBattle()
    {
        if (_selectedRegionIndex < 0) return;
        int level = CurrentTrainingLevel();
        var formation = _store.GetRegionFormationReadOnly(_world, _roster, _selectedRegionIndex);
        var allies = _store.GetAlliesReadOnly(_roster, level);
        var battle = CountryDevEnemyTestBattle.Create(_world, _roster, _selectedRegionIndex, formation, allies);
        if (!CountryDevEnemyTestBattle.TryStart(battle))
        {
            SetNotice("テスト戦闘を開始できなかった");
            UiSoundPlayer.Play(UiSoundKind.Cancel);
            return;
        }
        UiSoundPlayer.Play(UiSoundKind.Click);
    }

    private int CurrentTrainingLevel() =>
        _selectedRegionIndex >= 0 ? CountryDevEnemyFormation.TrainingLevel(_world, _selectedRegionIndex) : 0;

    private void RefreshAll()
    {
        if (_selectedRegionIndex < 0) return;
        var desc = CountryDevEnemyFormation.GetRegionDescriptor(_world, _selectedRegionIndex);
        int level = desc.TrainingLevel;
        var formation = _store.GetRegionFormationReadOnly(_world, _roster, _selectedRegionIndex);
        var allies = _store.GetAlliesReadOnly(_roster, level);

        _selectedRegionBar.color = desc.NationColor;
        _selectedRegionLabel.text = desc.Label;
        _selectedRegionLevel.text = $"Lv.{level}";
        if (_allyPaneTitle != null) _allyPaneTitle.text = $"テスト味方（訓練Lv.{level}連動）";

        int enemyPower = CountryDevEnemyFormation.EstimatedRegionEnemyPower(_world, _roster, _selectedRegionIndex, formation);
        int allyPower = 0;
        for (int i = 0; i < allies.Count; i++)
            allyPower += CountryDevEnemyFormation.BuildComputedUnit(_roster, allies[i].WeaponId, allies[i].Personality, level).Power;
        RefreshGauge(allyPower, enemyPower, formation, allies, level);

        bool is2 = formation.FixedCount == 2;
        _fixed2Face.color = is2 ? Theme.Accent : Theme.Panel;
        _fixed2Label.color = is2 ? Theme.Ink : Theme.Text;
        _fixed3Face.color = !is2 ? Theme.Accent : Theme.Panel;
        _fixed3Label.color = !is2 ? Theme.Ink : Theme.Text;

        RefreshRegionRows();
        RefreshEnemyCards(formation, level);
        RefreshAllyRows(allies, level);
    }

    private void RefreshGauge(
        int allyPower,
        int enemyPower,
        CountryDevEnemyFormation.RegionFormation formation,
        IReadOnlyList<CountryDevEnemyFormation.UnitSpec> allies,
        int level)
    {
        _gaugeAllyPower.text = allyPower.ToString("N0");
        _gaugeEnemyPower.text = enemyPower.ToString("N0");
        int peak = Mathf.Max(allyPower, enemyPower);
        float allyShare = peak == 0 ? 0f : allyPower / (float)peak;
        float enemyShare = peak == 0 ? 0f : enemyPower / (float)peak;
        _allyFill.gameObject.SetActive(allyPower > 0);
        _allyFill.anchorMin = new Vector2(1f - allyShare, 0f);
        _allyFill.anchorMax = Vector2.one;
        _enemyFill.gameObject.SetActive(enemyPower > 0);
        _enemyFill.anchorMin = Vector2.zero;
        _enemyFill.anchorMax = new Vector2(enemyShare, 1f);

        float ratio = enemyPower == 0 ? 0f : allyPower / (float)enemyPower;
        (_verdict.text, _verdict.color) = ratio >= 1.15f ? ("優勢", Kit.Gain)
            : ratio >= .9f ? ("互角", Theme.AccentText)
            : ("劣勢", Kit.Loss);

        while (_allyChips.Count < allies.Count)
        {
            var img = Kit.Node($"Ally{_allyChips.Count + 1}", _allyChipsRoot).gameObject.AddComponent<Image>();
            Kit.Place(img.rectTransform, new Vector2(1, .5f), Vector2.zero, new Vector2(ChipSize, ChipSize));
            img.preserveAspect = true; img.raycastTarget = false;
            _allyChips.Add(img);
        }
        _lastAllyChipCount = allies.Count;
        for (int i = 0; i < _allyChips.Count; i++)
        {
            bool shown = i < allies.Count;
            _allyChips[i].gameObject.SetActive(shown);
            if (!shown) continue;
            var w = CountryDevEnemyFormation.ResolveWeapon(_roster, allies[i].WeaponId);
            _allyChips[i].sprite = w != null ? _weaponIcon(w.Kind) : null;
        }
        LayoutAllyChips();

        for (int i = 0; i < CountryDevEnemyFormation.PartySize; i++)
        {
            bool isFixed = i < formation.FixedCount;
            _enemyChips[i].enabled = isFixed;
            _enemyRandomRings[i].enabled = !isFixed;
            _enemyRandomMarks[i].enabled = !isFixed;
            if (isFixed)
            {
                var w = CountryDevEnemyFormation.ResolveWeapon(_roster, formation.FixedSlots[i].WeaponId);
                _enemyChips[i].sprite = w != null ? _weaponIcon(w.Kind) : null;
            }
        }
    }

    private void LayoutWeaponGrid()
    {
        if (_weaponGridLayout == null || _weaponScroll == null || _weaponScroll.viewport == null) return;
        float width = _weaponScroll.viewport.rect.width;
        if (width <= 0f) return;
        _lastWeaponViewportWidth = width;
        int cols = width >= 1320f ? 5 : 4;
        const float spacing = 12f;
        float usable = Mathf.Max(200f, width - 8f - (cols - 1) * spacing);
        float cellW = Mathf.Floor(usable / cols);
        _weaponGridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        _weaponGridLayout.constraintCount = cols;
        _weaponGridLayout.spacing = new Vector2(spacing, 14f);
        _weaponGridLayout.cellSize = new Vector2(cellW, 126f);
        LayoutRebuilder.ForceRebuildLayoutImmediate(_weaponGrid);
    }

    private void LayoutAllyChips()
    {
        if (_allyChipsRoot == null || _lastAllyChipCount < 0) return;
        float width = _allyChipsRoot.rect.width;
        _lastAllyChipsWidth = width;
        int count = _lastAllyChipCount;
        float step = count <= 1 || width <= ChipSize
            ? ChipSize + ChipSpacing
            : Mathf.Min(ChipSize + ChipSpacing, (width - ChipSize) / (count - 1));
        for (int i = 0; i < count && i < _allyChips.Count; i++)
        {
            _allyChips[i].rectTransform.anchoredPosition = new Vector2(-((count - 1 - i) * step), 0f);
            _allyChips[i].transform.SetSiblingIndex(i);
        }
    }

    private void RefreshRegionRows()
    {
        for (int i = 0; i < _nationFilterButtons.Count; i++)
        {
            int filter = i == 0 ? -1 : _enemyNations[i - 1];
            bool active = filter == _nationFilter;
            _nationFilterFaces[i].color = active ? Theme.Selected : Theme.Panel;
            _nationFilterLines[i].enabled = active;
        }

        foreach (var row in _regionRows)
        {
            bool visible = _nationFilter < 0 || row.NationIndex == _nationFilter;
            row.Button.gameObject.SetActive(visible);
            if (!visible) continue;
            bool selected = row.RegionIndex == _selectedRegionIndex;
            var formation = _store.GetRegionFormationReadOnly(_world, _roster, row.RegionIndex);
            row.Face.color = selected ? Theme.Selected : Theme.Panel;
            row.Marker.enabled = selected;
            row.Meta.text = $"固定{formation.FixedCount}人";
            for (int s = 0; s < row.Icons.Length; s++)
            {
                bool active = s < formation.FixedCount;
                row.Icons[s].enabled = active;
                if (active)
                {
                    var weapon = CountryDevEnemyFormation.ResolveWeapon(_roster, formation.FixedSlots[s].WeaponId);
                    row.Icons[s].sprite = weapon != null ? _weaponIcon(weapon.Kind) : null;
                }
            }
        }
    }

    private void RefreshEnemyCards(CountryDevEnemyFormation.RegionFormation formation, int level)
    {
        string tierLabel = CountryDevEnemyFormation.RandomTierLabel(level);
        for (int i = 0; i < _enemyCards.Length; i++)
        {
            var card = _enemyCards[i];
            bool isFixed = i < formation.FixedCount;
            card.Face.color = isFixed ? Theme.Panel : Theme.Recess;
            card.AccentBar.color = isFixed ? Theme.Accent : Theme.Border;
            card.BadgeFace.color = isFixed ? Theme.Accent : Theme.Face;
            card.Badge.text = isFixed ? $"固定 {i + 1}" : $"ランダム {i + 1}";

            card.WeaponButton.gameObject.SetActive(isFixed);
            card.PersonalityButton.gameObject.SetActive(isFixed);
            card.Power.transform.parent.gameObject.SetActive(isFixed);
            card.Bonus.gameObject.SetActive(isFixed);
            card.SkillTag.gameObject.SetActive(isFixed);
            card.RandomTitle.gameObject.SetActive(!isFixed);
            card.RandomDetail.gameObject.SetActive(!isFixed);

            if (isFixed)
            {
                var spec = formation.FixedSlots[i];
                var unit = CountryDevEnemyFormation.BuildComputedUnit(_roster, spec.WeaponId, spec.Personality, level);
                card.WeaponIcon.sprite = _weaponIcon(unit.Weapon.Kind);
                card.WeaponLabel.text = unit.Weapon.Name;
                card.PersonalityLabel.text = CombatAiPersonalityProfile.GetDisplayNameJapanese(unit.Personality);
                FillUnitStats(card.StatTexts, unit.BattleStats, unit.Weapon.Kind);
                card.Power.text = $"戦力 {unit.Power}";
                card.Bonus.text = CountryDevEnemyFormation.FormatWeaponBonusRichText(_roster, unit.Weapon.Id);
                card.SkillTag.text = $"技{unit.Skills.Count}";
            }
            else
            {
                card.RandomTitle.text = "ランダム枠（戦闘ごとに自動抽選）";
                card.RandomDetail.text = $"武器：段階 {tierLabel} から抽選　性格：全12種から抽選　訓練Lv.{level} 適用";
            }
        }
    }

    private void RefreshAllyRows(IReadOnlyList<CountryDevEnemyFormation.UnitSpec> allies, int level)
    {
        _allyCountLabel.text = $"{allies.Count}人";
        _allyMinus.interactable = allies.Count > CountryDevEnemyFormation.MinAllyCount;
        _allyPlus.interactable = allies.Count < CountryDevEnemyFormation.MaxAllyCount;

        while (_allyRows.Count < allies.Count) _allyRows.Add(CreateAllyRow(_allyRows.Count));
        for (int i = 0; i < _allyRows.Count; i++)
        {
            var row = _allyRows[i];
            bool visible = i < allies.Count;
            row.Root.gameObject.SetActive(visible);
            if (!visible) continue;

            var spec = allies[i];
            var unit = CountryDevEnemyFormation.BuildComputedUnit(_roster, spec.WeaponId, spec.Personality, level);
            row.Index.text = $"{i + 1}";
            row.WeaponIcon.sprite = _weaponIcon(unit.Weapon.Kind);
            row.WeaponLabel.text = unit.Weapon.Name;
            row.PersonalityLabel.text = CombatAiPersonalityProfile.GetDisplayNameJapanese(unit.Personality);
            FillUnitStats(row.StatTexts, unit.BattleStats, unit.Weapon.Kind);
            row.Power.text = $"戦力 {unit.Power}";
            row.Bonus.text = CountryDevEnemyFormation.FormatWeaponBonusRichText(_roster, unit.Weapon.Id);
            row.RemoveButton.interactable = allies.Count > CountryDevEnemyFormation.MinAllyCount;
        }
    }

    private static void FillUnitStats(TextMeshProUGUI[] labels, CountrySoldierStats stats, WeaponKind kind)
    {
        int[] values = CountryFormationView.Values(stats);
        for (int a = 0; a < 5; a++)
        {
            bool used = CountryFormationView.UsesStat(kind, a);
            labels[a].text = $"{StatNames[a]} {values[a]}";
            labels[a].color = used ? Theme.Text : Kit.Unused;
            labels[a].fontStyle = used ? FontStyles.Bold : FontStyles.Normal;
        }
    }

    private AllyRow CreateAllyRow(int index)
    {
        var card = _kit.Box(_allyContent, $"Ally_{index + 1}", Theme.Panel, 8);
        var root = card.rectTransform;
        root.gameObject.AddComponent<LayoutElement>().preferredHeight = 108;

        var accent = Kit.Node("Accent", root).gameObject.AddComponent<Image>();
        accent.color = Kit.Ally; accent.raycastTarget = false;
        accent.rectTransform.anchorMin = Vector2.zero; accent.rectTransform.anchorMax = new Vector2(0, 1);
        accent.rectTransform.offsetMin = Vector2.zero; accent.rectTransform.offsetMax = new Vector2(4, 0);

        var idx = _kit.Label(root, "Index", 20, Theme.Muted, Align.Center, true);
        Kit.Place(idx.rectTransform, new Vector2(0, 1), new Vector2(6, -10), new Vector2(30, 40));

        var weaponBtn = _kit.Button(root, "WeaponButton", Theme.Recess, 6);
        var wRect = (RectTransform)weaponBtn.transform;
        wRect.anchorMin = new Vector2(0, 1); wRect.anchorMax = Vector2.one;
        wRect.offsetMin = new Vector2(40, -50); wRect.offsetMax = new Vector2(-206, -8);
        var wIcon = Kit.Place(Kit.Node("Icon", weaponBtn.transform), new Vector2(0, .5f), new Vector2(8, 0), new Vector2(30, 30)).gameObject.AddComponent<Image>();
        wIcon.preserveAspect = true; wIcon.raycastTarget = false;
        var wLabel = _kit.Label(weaponBtn.transform, "Label", 20, Theme.Text, Align.MidlineLeft, true);
        Kit.Fill(wLabel.rectTransform, 44, 0, 24, 0);
        ConfigureAutoFit(wLabel, 14, 20);
        var wArrow = _kit.Label(weaponBtn.transform, "Arrow", 20, Theme.Muted, Align.Center);
        Kit.Place(wArrow.rectTransform, new Vector2(1, .5f), new Vector2(-6, 0), new Vector2(18, 26));
        wArrow.text = "›";
        weaponBtn.onClick.AddListener(() => OpenWeaponPicker(isEnemy: false, index));

        // CountryFormationView 準拠の斜め紙札の性格ボタン
        var pFace = Kit.Slant(root, "PersonalityButton", Theme.Paper, 10);
        pFace.raycastTarget = true;
        var pRect = pFace.rectTransform;
        pRect.anchorMin = Vector2.one; pRect.anchorMax = Vector2.one; pRect.pivot = Vector2.one;
        pRect.anchoredPosition = new Vector2(-56, -9); pRect.sizeDelta = new Vector2(142, 40);
        var persBtn = pFace.gameObject.AddComponent<Button>();
        persBtn.targetGraphic = pFace;
        var pColors = persBtn.colors;
        pColors.highlightedColor = new Color(1.04f, 1.04f, 1.04f);
        pColors.pressedColor = new Color(.88f, .86f, .82f);
        persBtn.colors = pColors;
        pFace.gameObject.AddComponent<UiButtonMotion>().Configure(false);
        var pLabel = _kit.Label(pFace.transform, "Label", 19, Theme.Ink, Align.MidlineLeft, true);
        Kit.Fill(pLabel.rectTransform, 12, 0, 24, 0);
        ConfigureAutoFit(pLabel, 13, 19);
        var pArrow = _kit.Label(pFace.transform, "Arrow", 20, Theme.PaperMuted, Align.Center, true);
        Kit.Place(pArrow.rectTransform, new Vector2(1, .5f), new Vector2(-8, 0), new Vector2(16, 26));
        pArrow.text = "›";
        persBtn.onClick.AddListener(() => OpenPersonalityPicker(isEnemy: false, index));

        var remove = _kit.Button(root, "Remove", Theme.Stop, 6);
        Kit.Place((RectTransform)remove.transform, Vector2.one, new Vector2(-8, -10), new Vector2(40, 38));
        _kit.Caption(remove, "×", 22, Theme.Text);
        remove.onClick.AddListener(() => RemoveAllyAt(index));

        var statsRow = Kit.Node("StatsRow", root);
        statsRow.anchorMin = Vector2.zero; statsRow.anchorMax = new Vector2(1, 0);
        statsRow.offsetMin = new Vector2(14, 29); statsRow.offsetMax = new Vector2(-12, 53);
        var statTexts = new TextMeshProUGUI[5];
        for (int a = 0; a < 5; a++)
        {
            var st = _kit.Label(statsRow, StatNames[a], 16, Theme.Text, Align.MidlineLeft, true);
            st.rectTransform.anchorMin = new Vector2(a * 0.16f, 0);
            st.rectTransform.anchorMax = new Vector2((a + 1) * 0.16f, 1);
            st.rectTransform.offsetMin = st.rectTransform.offsetMax = Vector2.zero;
            ConfigureAutoFit(st, 12, 16);
            statTexts[a] = st;
        }
        var power = _kit.Label(statsRow, "Power", 17, Theme.Text, Align.MidlineRight, true);
        power.rectTransform.anchorMin = new Vector2(0.80f, 0); power.rectTransform.anchorMax = Vector2.one;
        power.rectTransform.offsetMin = power.rectTransform.offsetMax = Vector2.zero;
        ConfigureAutoFit(power, 12, 17);

        var bonus = _kit.Label(root, "Bonus", 14, Theme.Muted, Align.MidlineLeft, true);
        bonus.richText = true;
        bonus.rectTransform.anchorMin = Vector2.zero; bonus.rectTransform.anchorMax = new Vector2(1, 0);
        bonus.rectTransform.offsetMin = new Vector2(14, 4); bonus.rectTransform.offsetMax = new Vector2(-12, 27);
        ConfigureAutoFit(bonus, 11, 14);

        var row = new AllyRow
        {
            Root = root,
            Index = idx,
            WeaponIcon = wIcon,
            WeaponButton = weaponBtn,
            WeaponLabel = wLabel,
            PersonalityFace = pFace,
            PersonalityButton = persBtn,
            PersonalityLabel = pLabel,
            RemoveButton = remove,
            Power = power,
            Bonus = bonus,
        };
        Array.Copy(statTexts, row.StatTexts, 5);
        return row;
    }

    private void SetNotice(string message)
    {
        if (_notice != null) _notice.text = message ?? "";
        _noticeClearAt = string.IsNullOrEmpty(message) ? 0f : Time.unscaledTime + 4f;
    }

    private static void ConfigureAutoFit(TextMeshProUGUI label, float min, float max)
    {
        label.enableAutoSizing = true;
        label.fontSizeMin = min;
        label.fontSizeMax = max;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
    }
}
