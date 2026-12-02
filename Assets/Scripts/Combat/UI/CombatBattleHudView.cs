using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WarSimulation.Combat.Map;

[DisallowMultipleComponent]
public sealed class CombatBattleHudView : MonoBehaviour
{
    private const string TemporaryControlsName = "TemporaryBattleControls";
    private const string DebugPanelName = "DebugBattlePanel";
    private const float DebugSidePanelWidth = 256f;
    private const float DebugSidePanelOuterMargin = 12f;
    private const float DebugSidePanelTopMargin = 14f;
    private const float DebugSidePanelBottomMargin = 14f;
    private const float DebugControlsWidth = 432f;
    private const float DebugControlsHeight = 56f;
    private const float DebugStoneWidth = 240f;
    private const float DebugSkillDisplaySeconds = 2.2f;

    private sealed class DebugTeamUi
    {
        public RectTransform Root;
        public TMP_Text StoneTitle;
        public TMP_Text StoneHp;
        public Image StoneFill;
        public RectTransform CharacterContent;
        public readonly List<DebugCharacterUi> Characters = new();
    }

    private sealed class DebugCharacterUi
    {
        public GameObject Root;
        public Image Background;
        public Image Frame;
        public TMP_Text Weapon;
        public TMP_Text Hp;
        public Image HpFill;
        public CombatStatusIconRow StatusIcons;
        public TMP_Text Objective;
        public TMP_Text Skills;
        public Character Character;
        public Color IdleColor;
        public Color IdleRimColor;
        public float SkillHideAt = float.NegativeInfinity;
    }

    private Button _menuButton;
    private Button _speedButton;
    private TMP_Text _speedText;
    private GameObject _controlPanel;
    private GameObject _temporaryControls;
    private Button _temporarySpeedButton;
    private TMP_Text _temporarySpeedText;
    private Button _pauseButton;
    private TMP_Text _pauseButtonText;
    private Button _returnButton;
    private GameObject _debugPanel;
    private DebugTeamUi _debugAllies;
    private DebugTeamUi _debugEnemies;
    private CombatCharacterSystem _debugCharacterSystem;
    private CombatMagicStoneSystem _debugMagicStoneSystem;
    private bool _debugUiVisible = true;
    private bool _countryBattle;
    private bool UseTeamPanels => _debugUiVisible || _countryBattle;
    private bool DebugCommandsEnabled => _debugUiVisible && !_countryBattle;
    private TMP_Text _countryClock;
    private int _lastCountrySeconds = -1;
    private float _nextTeamRefresh;
    private TMP_FontAsset _teamFont;
    private bool _listenersAttached;
    private bool _safeAreaTracked;
    private bool _isPaused;
    private bool _controlsVisible;
    private RectTransform _rockControls;
    private readonly List<Button> _rockButtons = new();
    private CombatRockPlacementView _rockPlacementView;
    private RectTransform _magicControls;
    private CombatPlayerMagicView _magicView;
    private CombatPlayerMagicCutInView _magicCutIn;
    private readonly List<Button> _magicButtons = new();
    public event Action<CombatPlayerMagicKind> PlayerMagicRequested;
    public event Action PlayerMagicClosed;
    public event Action<CombatPlayerMagicRequest> PlayerMagicCastRequested;
    private MapData _rockMap;

    public CombatRockPlacement? ConfirmedRockPlacement => _rockPlacementView != null
        ? _rockPlacementView.ConfirmedPlacement : null;
    public event Action<CombatRockShape> RockPlacementRequested;
    public event Action RockPlacementClosed;
    public event Action<CombatRockPlacement, Action<bool, string>> RockPlacementConfirmed;
    public event Action RockRemovalRequested;

    public event Action MenuRequested;
    public event Action ResumeRequested;
    public event Action ReturnToSelectionRequested;
    public event Action SpeedRequested;

    public bool IsMenuVisible => _isPaused;

    private void Awake()
    {
        EnsureBuilt();
    }

    private void OnEnable()
    {
        EnsureBuilt();
        AttachListeners();
        CombatPartyFocus.Changed -= RefreshDebugFocusVisuals;
        CombatPartyFocus.Changed += RefreshDebugFocusVisuals;
        CombatSkillUseEvents.SkillUsed -= OnDebugSkillUsed;
        CombatSkillUseEvents.SkillUsed += OnDebugSkillUsed;
    }

    private void OnDisable()
    {
        ResetRockPlacement();
        DetachListeners();
        CombatPartyFocus.Changed -= RefreshDebugFocusVisuals;
        CombatSkillUseEvents.SkillUsed -= OnDebugSkillUsed;
    }

    private void Update()
    {
        ApplyDebugPanelVisibility();
        RefreshRockControls();
        if (UseTeamPanels && _debugPanel != null && _debugPanel.activeSelf)
        {
            if (_countryBattle && Time.unscaledTime < _nextTeamRefresh) return;
            _nextTeamRefresh = Time.unscaledTime + .1f;
            RefreshDebugUi();
        }
    }

    public void EnsureBuilt()
    {
        _controlPanel ??= transform.Find("ControlPanel")?.gameObject;
        _menuButton ??= transform.Find("ControlPanel/Menu/Image")?.GetComponent<Button>();
        _speedButton ??= transform.Find("ControlPanel/Speed/Image")?.GetComponent<Button>();
        _speedText ??= transform.Find("ControlPanel/Speed/Text")?.GetComponent<TMP_Text>();

        DisableUnavailableCommands();
        EnsureTemporaryControls();
        EnsureDebugPanel();
        EnsureRockControls();
        EnsureSafeAreaTracked();
        SetProductionUiVisible(!UseTeamPanels);
        ConfigureTemporaryControls(UseTeamPanels);
        ApplyDebugPanelVisibility();
        if (isActiveAndEnabled)
        {
            AttachListeners();
        }
    }

    public void SetDebugUiVisible(bool visible)
    {
        EnsureBuilt();
        _debugUiVisible = visible;
        if (!visible) ResetRockPlacement();
        RefreshRockControls();
        SetProductionUiVisible(!UseTeamPanels);
        ConfigureTemporaryControls(UseTeamPanels);
        ApplyDebugPanelVisibility();
        if (UseTeamPanels)
        {
            RefreshDebugUi();
        }
    }

    public void SetControlsVisible(bool visible)
    {
        _controlsVisible = visible;
        if (!visible) ResetRockPlacement();
        RefreshRockControls();
        if (UseTeamPanels)
        {
            if (_temporaryControls != null)
            {
                _temporaryControls.SetActive(visible);
            }

            if (!visible)
            {
                SetMenuVisible(false);
            }

            return;
        }

        if (_controlPanel != null)
        {
            _controlPanel.SetActive(visible);
        }

        if (_temporaryControls != null)
        {
            _temporaryControls.SetActive(visible);
        }

        if (!visible)
        {
            SetMenuVisible(false);
        }
    }

    public void SetMenuVisible(bool visible)
    {
        _isPaused = visible;
        if (_pauseButtonText != null)
        {
            _pauseButtonText.text = visible ? "再開" : "一時停止";
        }
        if (_pauseButton != null)
        {
            CombatHudTheme.StyleButton(_pauseButton, active: visible);
        }
    }

    internal void ConfigureCountryBattle(TMP_Text fontSource)
    {
        _countryBattle = true;
        var label = _returnButton?.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = "撤退";
        if (_temporaryControls != null)
        {
            _countryClock = CreateDebugText(_temporaryControls.transform, "CountryBattleClock", string.Empty,
                fontSource != null ? fontSource.font : _temporarySpeedText?.font, 18f, TextAlignmentOptions.Center, 34f);
            if (fontSource != null) _countryClock.fontSharedMaterial = fontSource.fontSharedMaterial;
            _countryClock.color = CombatHudTheme.TextParchment;
            _countryClock.fontStyle = FontStyles.Bold;
            _countryClock.transform.SetAsFirstSibling();
        }
        if (_debugAllies != null && UnityEngine.InputSystem.Touchscreen.current != null)
            _debugAllies.Root.offsetMin = new Vector2(DebugSidePanelOuterMargin, 228f);
        EnsureSafeAreaTracked();
    }

    internal void SetCountryTimeRemaining(int seconds)
    {
        if (_countryClock == null || seconds == _lastCountrySeconds) return;
        _lastCountrySeconds = seconds;
        _countryClock.text = $"残り {seconds / 60}:{seconds % 60:00}";
    }

    public void SetSpeedLabel(float speed)
    {
        if (_speedText != null)
        {
            _speedText.text = $"{speed:0}x";
        }

        if (_temporarySpeedText != null)
        {
            _temporarySpeedText.text = $"速度 {speed:0}x";
        }
    }

    private void DisableUnavailableCommands()
    {
        DisableButtonsUnder(transform.Find("UserCommandPanel"));
    }

    private static void DisableButtonsUnder(Transform root)
    {
        if (root == null)
        {
            return;
        }

        Button[] buttons = root.GetComponentsInChildren<Button>(includeInactive: true);
        for (int i = 0; i < buttons.Length; i++)
        {
            buttons[i].interactable = false;
        }
    }

    private void EnsureTemporaryControls()
    {
        Transform existing = transform.Find(TemporaryControlsName);
        if (existing != null)
        {
            _temporaryControls = existing.gameObject;
            ResolveTemporaryControls(existing);
            return;
        }

        TMP_FontAsset font = GetComponentInChildren<TMP_Text>(includeInactive: true)?.font;
        _temporaryControls = new GameObject(
            TemporaryControlsName,
            typeof(RectTransform),
            typeof(Image),
            typeof(HorizontalLayoutGroup));
        RectTransform controlsRect = _temporaryControls.GetComponent<RectTransform>();
        controlsRect.SetParent(transform, false);
        controlsRect.anchorMin = new Vector2(0.5f, 1f);
        controlsRect.anchorMax = new Vector2(0.5f, 1f);
        controlsRect.pivot = new Vector2(0.5f, 1f);
        controlsRect.anchoredPosition = new Vector2(0f, -150f);
        controlsRect.sizeDelta = new Vector2(620f, 76f);
        CombatHudTheme.ApplyRoundedFill(_temporaryControls.GetComponent<Image>(), CombatHudTheme.Surface);
        CombatHudTheme.EnsureBorderFrame(controlsRect, CombatHudTheme.BorderQuiet);
        CombatHudTheme.EnsureShadow(_temporaryControls, -2f, 0.35f);

        HorizontalLayoutGroup layout = _temporaryControls.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(8, 8, 7, 7);
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;

        _temporarySpeedButton = CreateButton(controlsRect, "SpeedButton", "速度 1x", font);
        _pauseButton = CreateButton(controlsRect, "PauseButton", "一時停止", font);
        _returnButton = CreateButton(controlsRect, "ReturnToSelectionButton", "編成に戻る", font);
        _temporarySpeedText = _temporarySpeedButton.GetComponentInChildren<TMP_Text>();
        _pauseButtonText = _pauseButton.GetComponentInChildren<TMP_Text>();
        _temporaryControls.SetActive(false);
    }

    private void EnsureDebugPanel()
    {
        if (_debugPanel != null && _debugAllies != null && _debugEnemies != null)
        {
            return;
        }

        Transform existing = transform.Find(DebugPanelName);
        if (existing != null)
        {
            _debugPanel = existing.gameObject;
        }

        if (_debugPanel == null)
        {
            _debugPanel = new GameObject(DebugPanelName, typeof(RectTransform));
            RectTransform panelRect = _debugPanel.GetComponent<RectTransform>();
            panelRect.SetParent(transform, false);
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
        }
        _teamFont = GetComponentInChildren<TMP_Text>(includeInactive: true)?.font;
        _debugAllies = CreateDebugTeamUi(
            "DebugAlliesPanel",
            "味方魔石",
            CombatTeam.Ally,
            _teamFont);
        _debugEnemies = CreateDebugTeamUi(
            "DebugEnemiesPanel",
            "敵魔石",
            CombatTeam.Enemy,
            _teamFont);
    }

    private DebugTeamUi CreateDebugTeamUi(
        string objectName,
        string stoneLabel,
        CombatTeam team,
        TMP_FontAsset font)
    {
        GameObject rootObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(Image),
            typeof(VerticalLayoutGroup));
        RectTransform root = rootObject.GetComponent<RectTransform>();
        root.SetParent(_debugPanel.transform, false);
        root.anchorMin = team == CombatTeam.Ally ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
        root.anchorMax = team == CombatTeam.Ally ? new Vector2(0f, 1f) : new Vector2(1f, 1f);
        root.pivot = team == CombatTeam.Ally ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
        root.offsetMin = team == CombatTeam.Ally
            ? new Vector2(DebugSidePanelOuterMargin, DebugSidePanelBottomMargin)
            : new Vector2(-DebugSidePanelWidth - DebugSidePanelOuterMargin, DebugSidePanelBottomMargin);
        root.offsetMax = team == CombatTeam.Ally
            ? new Vector2(DebugSidePanelWidth + DebugSidePanelOuterMargin, -DebugSidePanelTopMargin)
            : new Vector2(-DebugSidePanelOuterMargin, -DebugSidePanelTopMargin);

        Image rootImage = rootObject.GetComponent<Image>();
        rootImage.color = Color.clear;
        rootImage.raycastTarget = false;

        VerticalLayoutGroup layout = rootObject.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(0, 0, 0, 10);
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        DebugTeamUi teamUi = new DebugTeamUi { Root = root };
        GameObject stoneObject = new GameObject(
            team == CombatTeam.Ally ? "AllyStoneStatus" : "EnemyStoneStatus",
            typeof(RectTransform),
            typeof(Image),
            typeof(VerticalLayoutGroup));
        RectTransform stoneRect = stoneObject.GetComponent<RectTransform>();
        stoneRect.SetParent(_debugPanel.transform, false);
        stoneRect.anchorMin = stoneRect.anchorMax = new Vector2(0.5f, 1f);
        stoneRect.pivot = new Vector2(team == CombatTeam.Ally ? 1f : 0f, 1f);
        float stoneOffset = DebugControlsWidth / 2f + 12f;
        stoneRect.anchoredPosition = new Vector2(
            team == CombatTeam.Ally ? -stoneOffset : stoneOffset, -DebugSidePanelTopMargin);
        stoneRect.sizeDelta = new Vector2(DebugStoneWidth, DebugControlsHeight);
        CombatHudTheme.ApplyRoundedFill(
            stoneObject.GetComponent<Image>(),
            team == CombatTeam.Ally ? CombatHudTheme.AllySurface : CombatHudTheme.EnemySurface);
        CombatHudTheme.EnsureBorderFrame(stoneRect, CombatHudTheme.BorderQuiet);
        CombatHudTheme.EnsureShadow(stoneObject, -2f, 0.35f);

        VerticalLayoutGroup stoneLayout = stoneObject.GetComponent<VerticalLayoutGroup>();
        stoneLayout.padding = new RectOffset(12, 12, 7, 7);
        stoneLayout.spacing = 5f;
        stoneLayout.childControlWidth = true;
        stoneLayout.childControlHeight = true;
        stoneLayout.childForceExpandWidth = true;
        stoneLayout.childForceExpandHeight = false;

        GameObject stoneHeader = new GameObject(
            "StoneHeader",
            typeof(RectTransform),
            typeof(HorizontalLayoutGroup),
            typeof(LayoutElement));
        RectTransform stoneHeaderRect = stoneHeader.GetComponent<RectTransform>();
        stoneHeaderRect.SetParent(stoneRect, false);
        stoneHeader.GetComponent<LayoutElement>().preferredHeight = 24f;

        HorizontalLayoutGroup stoneHeaderLayout = stoneHeader.GetComponent<HorizontalLayoutGroup>();
        stoneHeaderLayout.childControlWidth = true;
        stoneHeaderLayout.childControlHeight = true;
        stoneHeaderLayout.childForceExpandWidth = true;
        stoneHeaderLayout.childForceExpandHeight = false;

        teamUi.StoneTitle = CreateDebugText(
            stoneHeaderRect,
            "Title",
            stoneLabel,
            font,
            15f,
            TextAlignmentOptions.Left,
            24f);
        teamUi.StoneTitle.color = CombatHudTheme.TextPrimary;
        teamUi.StoneTitle.fontStyle = FontStyles.Bold;

        teamUi.StoneHp = CreateDebugText(
            stoneHeaderRect,
            "Hp",
            "HP -/-",
            font,
            14f,
            TextAlignmentOptions.Right,
            24f);
        teamUi.StoneHp.color = CombatHudTheme.TextSecondary;
        teamUi.StoneHp.fontStyle = FontStyles.Bold;

        CreateDebugBar(stoneRect, "HpBar", 10f, out Image stoneFill);
        stoneFill.color = team == CombatTeam.Ally
            ? CombatHudTheme.AllyBar
            : CombatHudTheme.EnemyBar;
        teamUi.StoneFill = stoneFill;

        teamUi.CharacterContent = CreateDebugScroll(root, "CharacterList");
        return teamUi;
    }

    private static void CreateDebugBar(
        Transform parent,
        string objectName,
        float height,
        out Image fill)
    {
        GameObject barObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(Image),
            typeof(LayoutElement));
        RectTransform barRect = barObject.GetComponent<RectTransform>();
        barRect.SetParent(parent, false);
        Image backgroundImage = barObject.GetComponent<Image>();
        CombatHudTheme.ApplyRoundedFill(backgroundImage, CombatHudTheme.SurfaceRecess, pill: true);
        barObject.GetComponent<LayoutElement>().preferredHeight = height;

        GameObject fillObject = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        RectTransform fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.SetParent(barRect, false);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(1.5f, 1.5f);
        fillRect.offsetMax = new Vector2(-1.5f, -1.5f);
        fill = fillObject.GetComponent<Image>();
        fill.sprite = CombatWorldHealthBar.GetWhiteSprite();
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
    }

    private static RectTransform CreateDebugScroll(Transform parent, string objectName)
    {
        GameObject scrollObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(Image),
            typeof(ScrollRect),
            typeof(LayoutElement));
        RectTransform scrollRect = scrollObject.GetComponent<RectTransform>();
        scrollRect.SetParent(parent, false);
        scrollObject.GetComponent<Image>().color = Color.clear;
        scrollObject.GetComponent<LayoutElement>().flexibleHeight = 1f;

        GameObject viewportObject = new GameObject(
            "Viewport",
            typeof(RectTransform),
            typeof(Image),
            typeof(RectMask2D));
        RectTransform viewport = viewportObject.GetComponent<RectTransform>();
        viewport.SetParent(scrollRect, false);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = Vector2.zero;
        viewport.offsetMax = Vector2.zero;
        viewportObject.GetComponent<Image>().color = Color.clear;

        GameObject contentObject = new GameObject(
            "Content",
            typeof(RectTransform),
            typeof(VerticalLayoutGroup),
            typeof(ContentSizeFitter));
        RectTransform content = contentObject.GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;

        VerticalLayoutGroup contentLayout = contentObject.GetComponent<VerticalLayoutGroup>();
        contentLayout.spacing = 6f;
        contentLayout.childControlWidth = true;
        contentLayout.childControlHeight = true;
        contentLayout.childForceExpandWidth = true;
        contentLayout.childForceExpandHeight = false;

        ContentSizeFitter contentFitter = contentObject.GetComponent<ContentSizeFitter>();
        contentFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = scrollObject.GetComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        return content;
    }

    private DebugCharacterUi CreateDebugCharacterUi(
        Transform parent,
        bool isAlly,
        TMP_FontAsset font)
    {
        Color teamColor = isAlly ? CombatHudTheme.AllySurface : CombatHudTheme.EnemySurface;
        Color rimColor = CombatHudTheme.BorderQuiet;
        GameObject cardObject = new GameObject(
            isAlly ? "AllyCharacter" : "EnemyCharacter",
            typeof(RectTransform),
            typeof(Image),
            typeof(Button),
            typeof(VerticalLayoutGroup));
        RectTransform cardRect = cardObject.GetComponent<RectTransform>();
        cardRect.SetParent(parent, false);

        Image background = cardObject.GetComponent<Image>();
        CombatHudTheme.ApplyRoundedFill(background, teamColor);
        Image frame = CombatHudTheme.EnsureBorderFrame(cardRect, rimColor);
        CombatHudTheme.EnsureShadow(cardObject, -2f, 0.30f);

        Button button = cardObject.GetComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = background;

        VerticalLayoutGroup layout = cardObject.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(10, 10, 6, 6);
        layout.spacing = 3f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        float statusIconSize = _countryBattle ? 30f : 40f;
        float nameRowHeight = _countryBattle ? 34f : 48f;
        float nameFontSize = _countryBattle ? 23f : 27f;
        float detailHeight = _countryBattle ? 29f : 44f;
        DebugCharacterUi card = new DebugCharacterUi
        {
            Root = cardObject,
            Background = background,
            Frame = frame,
            IdleColor = teamColor,
            IdleRimColor = rimColor,
        };

        GameObject weaponHpRow = new GameObject(
            "WeaponHpRow",
            typeof(RectTransform),
            typeof(HorizontalLayoutGroup),
            typeof(LayoutElement));
        RectTransform weaponHpRect = weaponHpRow.GetComponent<RectTransform>();
        weaponHpRect.SetParent(cardRect, false);
        weaponHpRow.GetComponent<LayoutElement>().preferredHeight = nameRowHeight;

        HorizontalLayoutGroup weaponHpLayout = weaponHpRow.GetComponent<HorizontalLayoutGroup>();
        weaponHpLayout.spacing = 4f;
        weaponHpLayout.childControlWidth = true;
        weaponHpLayout.childControlHeight = true;
        weaponHpLayout.childForceExpandWidth = true;
        weaponHpLayout.childForceExpandHeight = false;

        card.Weapon = CreateDebugText(weaponHpRect, "Weapon", string.Empty, font, nameFontSize, TextAlignmentOptions.Left, nameRowHeight);
        card.Weapon.color = CombatHudTheme.TextPrimary;
        card.Weapon.fontStyle = FontStyles.Bold;

        card.Hp = CreateDebugText(weaponHpRect, "Hp", string.Empty, font, nameFontSize, TextAlignmentOptions.Right, nameRowHeight);
        card.Hp.color = CombatHudTheme.TextPrimary;
        card.Hp.fontStyle = FontStyles.Bold;

        if (_countryBattle)
        {
            card.Weapon.textWrappingMode = TextWrappingModes.NoWrap;
            card.Weapon.GetComponent<LayoutElement>().flexibleWidth = 1f;
            card.Hp.GetComponent<LayoutElement>().preferredWidth = 68f;
            weaponHpLayout.childForceExpandWidth = false;
        }

        CreateDebugBar(cardRect, "HpBar", 9f, out Image hpFill);
        hpFill.color = CombatHudTheme.HpHealthy;
        card.HpFill = hpFill;
        var statusRow = new GameObject("StatusEffectsRow", typeof(RectTransform), typeof(LayoutElement));
        statusRow.transform.SetParent(cardRect, false);
        LayoutElement statusLayout = statusRow.GetComponent<LayoutElement>();
        statusLayout.minHeight = statusLayout.preferredHeight = statusIconSize;
        var statusIcons = new GameObject("StatusEffects", typeof(RectTransform));
        RectTransform statusRect = statusIcons.GetComponent<RectTransform>();
        statusRect.SetParent(statusRow.transform, false);
        statusRect.anchorMin = Vector2.zero;
        statusRect.anchorMax = Vector2.one;
        statusRect.offsetMin = statusRect.offsetMax = Vector2.zero;
        card.StatusIcons = new CombatStatusIconRow(statusRect, statusIconSize, 3f, TextAnchor.MiddleLeft);
        card.Objective = CreateDebugText(
            cardRect,
            "Objective",
            string.Empty,
            font,
            _countryBattle ? 20f : 25f,
            TextAlignmentOptions.Left,
            detailHeight);
        card.Objective.color = CombatHudTheme.TextSecondary;
        card.Objective.textWrappingMode = TextWrappingModes.NoWrap;
        card.Objective.overflowMode = TextOverflowModes.Ellipsis;
        card.Skills = CreateDebugText(
            cardRect,
            "Skills",
            string.Empty,
            font,
            _countryBattle ? 20f : 25f,
            TextAlignmentOptions.Left,
            detailHeight);
        card.Skills.color = CombatHudTheme.TextParchment;
        card.Skills.fontStyle = FontStyles.Bold;
        card.Skills.textWrappingMode = TextWrappingModes.Normal;
        card.Skills.overflowMode = TextOverflowModes.Ellipsis;

        button.onClick.AddListener(() => OnDebugCharacterClicked(card));
        cardObject.SetActive(false);
        return card;
    }

    private static TMP_Text CreateDebugText(
        Transform parent,
        string objectName,
        string value,
        TMP_FontAsset font,
        float fontSize,
        TextAlignmentOptions alignment,
        float height)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(TextMeshProUGUI),
            typeof(LayoutElement));
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.SetParent(parent, false);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = font;
        if (font != null)
        {
            text.fontSharedMaterial = font.material;
        }
        text.text = value;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        textObject.GetComponent<LayoutElement>().preferredHeight = height;
        return text;
    }

    private void SetProductionUiVisible(bool visible)
    {
        SetUiObjectVisible("Environment", visible);
        SetUiObjectVisible("MagicStoneStatusRoot", visible);
        SetUiObjectVisible("AlliesColumn", visible);
        SetUiObjectVisible("EnemiesColumn", visible);
        SetUiObjectVisible("UserCommandPanel", visible);
        SetUiObjectVisible("ControlPanel", visible);
    }

    private void SetUiObjectVisible(string objectName, bool visible)
    {
        Transform child = FindDescendant(transform, objectName);
        if (child != null)
        {
            child.gameObject.SetActive(visible);
        }
    }

    private static Transform FindDescendant(Transform root, string objectName)
    {
        if (root == null)
        {
            return null;
        }

        if (root.name == objectName)
        {
            return root;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = FindDescendant(root.GetChild(i), objectName);
            if (child != null)
            {
                return child;
            }
        }

        return null;
    }

    private void ConfigureTemporaryControls(bool debug)
    {
        if (_temporaryControls == null)
        {
            return;
        }

        RectTransform rect = _temporaryControls.GetComponent<RectTransform>();
        if (debug)
        {
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -DebugSidePanelTopMargin);
            rect.sizeDelta = new Vector2(DebugControlsWidth, DebugControlsHeight);
        }
        else
        {
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -150f);
            rect.sizeDelta = new Vector2(620f, 76f);
        }

        HorizontalLayoutGroup layout = _temporaryControls.GetComponent<HorizontalLayoutGroup>();
        layout.padding = debug ? new RectOffset(6, 6, 6, 6) : new RectOffset(8, 8, 8, 8);
        layout.spacing = debug ? 6f : 8f;

        TMP_Text[] labels = _temporaryControls.GetComponentsInChildren<TMP_Text>(includeInactive: true);
        for (int i = 0; i < labels.Length; i++)
        {
            labels[i].fontSize = debug ? 17f : 28f;
        }
    }

    private void ApplyDebugPanelVisibility()
    {
        if (_debugPanel != null)
        {
            bool visible = UseTeamPanels && CombatBattleFlow.IsRunning;
            if (_debugPanel.activeSelf != visible)
            {
                _debugPanel.SetActive(visible);
            }
        }
    }

    private void RefreshDebugUi()
    {
        ResolveDebugDependencies();
        RefreshDebugStone(_debugAllies, CombatTeam.Ally);
        RefreshDebugStone(_debugEnemies, CombatTeam.Enemy);
        RefreshDebugCharacters(
            _debugAllies,
            _debugCharacterSystem != null ? _debugCharacterSystem.AllyCharacters : null,
            isAlly: true);
        RefreshDebugCharacters(
            _debugEnemies,
            _debugCharacterSystem != null ? _debugCharacterSystem.EnemyCharacters : null,
            isAlly: false);
        RefreshDebugFocusVisuals();
    }

    private void ResolveDebugDependencies()
    {
        _debugCharacterSystem ??= FindAnyObjectByType<CombatCharacterSystem>();
        _debugMagicStoneSystem ??= CombatMagicStoneSystemResolver.Resolve();
    }

    private void RefreshDebugStone(DebugTeamUi teamUi, CombatTeam team)
    {
        if (teamUi == null)
        {
            return;
        }

        FeatureType type = team == CombatTeam.Ally
            ? FeatureType.OwnMainStone
            : FeatureType.EnemyMainStone;
        if (_debugMagicStoneSystem != null &&
            _debugMagicStoneSystem.TryGetState(type, out MagicStoneRuntimeState state))
        {
            teamUi.StoneHp.text = $"{state.HP}/{state.MaxHP}";
            teamUi.StoneFill.fillAmount = Mathf.Clamp01(state.HP / (float)Mathf.Max(1, state.MaxHP));
        }
        else
        {
            teamUi.StoneHp.text = "HP -/-";
            teamUi.StoneFill.fillAmount = 0f;
        }
    }

    private void RefreshDebugCharacters(
        DebugTeamUi teamUi,
        IReadOnlyList<Character> characters,
        bool isAlly)
    {
        if (teamUi == null)
        {
            return;
        }

        int count = characters != null ? characters.Count : 0;
        while (teamUi.Characters.Count < count)
        {
            teamUi.Characters.Add(CreateDebugCharacterUi(teamUi.CharacterContent, isAlly, _teamFont));
        }

        for (int i = 0; i < teamUi.Characters.Count; i++)
        {
            DebugCharacterUi card = teamUi.Characters[i];
            Character character = characters != null && i < count ? characters[i] : null;
            bool changed = card.Character != character;
            if (changed)
            {
                ClearDebugSkill(card);
            }

            card.Character = character;
            card.Root.SetActive(character != null);
            if (character == null)
            {
                continue;
            }

            int maxHp = Mathf.Max(1, character.MaxHP);
            float hpRatio = Mathf.Clamp01(character.HP / (float)maxHp);
            card.Hp.SetText("{0}", character.HP);
            card.HpFill.fillAmount = hpRatio;
            card.HpFill.color = CombatHudTheme.HpColor(hpRatio);
            card.StatusIcons.Refresh(character);
            if (!_countryBattle || changed)
            {
                string weapon = CombatAiDebugLabels.WeaponShort(character.EquippedWeapon);
                string personality = CombatAiDebugLabels.PersonalityShort(character.PersonalityProfile);
                card.Weapon.text = _countryBattle ? character.DisplayName : $"{weapon} {personality}";
                if (_countryBattle) card.Objective.text = $"{character.RuntimeWeaponName ?? weapon}　{personality}";
            }
            if (!_countryBattle)
            {
                CombatAiBrain aiBrain = character.GetComponent<CombatAiBrain>();
                CombatObjective objective = aiBrain != null ? aiBrain.LastPlan.Objective : CombatObjective.Search;
                card.Objective.text = $"AI目的: {CombatAiDebugLabels.ObjectiveShort(objective)}";
            }
            if (card.SkillHideAt != float.NegativeInfinity && Time.unscaledTime >= card.SkillHideAt)
            {
                ClearDebugSkill(card);
            }
        }
    }

    private void OnDebugSkillUsed(Character user, string skillName)
    {
        ShowDebugSkill(_debugAllies, user, skillName);
        ShowDebugSkill(_debugEnemies, user, skillName);
    }

    private static void ShowDebugSkill(DebugTeamUi teamUi, Character user, string skillName)
    {
        if (teamUi == null || user == null || string.IsNullOrWhiteSpace(skillName))
        {
            return;
        }

        for (int i = 0; i < teamUi.Characters.Count; i++)
        {
            DebugCharacterUi card = teamUi.Characters[i];
            if (card.Character != user)
            {
                continue;
            }

            card.Skills.text = $"スキル: {skillName}";
            card.SkillHideAt = Time.unscaledTime + DebugSkillDisplaySeconds;
            return;
        }
    }

    private static void ClearDebugSkill(DebugCharacterUi card)
    {
        card.Skills.text = string.Empty;
        card.SkillHideAt = float.NegativeInfinity;
    }

    private void OnDebugCharacterClicked(DebugCharacterUi card)
    {
        if (card == null || card.Character == null)
        {
            return;
        }

        CombatPartyFocus.Toggle(card.Character);
        CombatCharacterFocusMarker.EnsureFor(card.Character);
    }

    private void RefreshDebugFocusVisuals()
    {
        RefreshDebugFocusVisuals(_debugAllies);
        RefreshDebugFocusVisuals(_debugEnemies);
    }

    private static void RefreshDebugFocusVisuals(DebugTeamUi teamUi)
    {
        if (teamUi == null)
        {
            return;
        }

        for (int i = 0; i < teamUi.Characters.Count; i++)
        {
            DebugCharacterUi card = teamUi.Characters[i];
            if (card?.Background == null)
            {
                continue;
            }

            bool selected = card.Character != null && card.Character == CombatPartyFocus.Selected;
            bool defeated = card.Character != null && card.Character.HP <= 0;
            card.Background.color = selected
                ? CombatHudTheme.FocusSurface
                : defeated ? CombatHudTheme.DefeatedSurface : card.IdleColor;
            if (card.Frame != null)
            {
                card.Frame.color = selected
                    ? CombatHudTheme.FocusBorder
                    : defeated ? CombatHudTheme.DefeatedBorder : card.IdleRimColor;
            }
        }
    }

    private void ResolveTemporaryControls(Transform controls)
    {
        _temporarySpeedButton = controls.Find("SpeedButton")?.GetComponent<Button>();
        _pauseButton = controls.Find("PauseButton")?.GetComponent<Button>();
        _returnButton = controls.Find("ReturnToSelectionButton")?.GetComponent<Button>();
        _temporarySpeedText = _temporarySpeedButton?.GetComponentInChildren<TMP_Text>();
        _pauseButtonText = _pauseButton?.GetComponentInChildren<TMP_Text>();
    }

    private void EnsureRockControls()
    {
        if (_rockControls != null) return;
        TMP_FontAsset font = GetComponentInChildren<TMP_Text>(includeInactive: true)?.font;
        _rockControls = CombatBattleMapView.Rect("RockPlacementControls", _debugPanel.transform);
        _rockControls.anchorMin = _rockControls.anchorMax = new Vector2(0.5f, 0);
        _rockControls.pivot = new Vector2(0.5f, 0);
        _rockControls.anchoredPosition = new Vector2(-176, DebugSidePanelBottomMargin);
        _rockControls.sizeDelta = new Vector2(560, 52);
        var layout = _rockControls.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 8;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        for (int i = 0; i < 4; i++)
        {
            CombatRockShape shape = (CombatRockShape)i;
            Button button = CombatBattleMapView.Button(_rockControls, "Rock" + shape,
                CombatRockShapeGraphic.Label(shape), font, () => RockPlacementRequested?.Invoke(shape));
            RectTransform label = button.transform.Find("Text") as RectTransform;
            label.offsetMin = new Vector2(42, 0);
            RectTransform icon = CombatBattleMapView.Rect("Shape", button.transform);
            icon.anchorMin = icon.anchorMax = new Vector2(0, 0.5f);
            icon.pivot = new Vector2(0, 0.5f);
            icon.anchoredPosition = new Vector2(8, 0);
            icon.sizeDelta = new Vector2(32, 32);
            var graphic = icon.gameObject.AddComponent<CombatRockShapeGraphic>();
            graphic.Shape = shape;
            graphic.raycastTarget = false;
            graphic.color = CombatHudTheme.TextSecondary;
            CombatHudTheme.StyleButton(button);
            _rockButtons.Add(button);
        }
        _magicControls = CombatBattleMapView.Rect("PlayerMagicControls", _debugPanel.transform);
        _magicControls.anchorMin = _magicControls.anchorMax = new Vector2(.5f, 0);
        _magicControls.pivot = new Vector2(.5f, 0);
        _magicControls.anchoredPosition = new Vector2(280, DebugSidePanelBottomMargin);
        _magicControls.sizeDelta = new Vector2(332, 52);
        var magicLayout = _magicControls.gameObject.AddComponent<HorizontalLayoutGroup>();
        magicLayout.spacing = 8; magicLayout.childControlWidth = magicLayout.childControlHeight = true;
        magicLayout.childForceExpandWidth = true;
        foreach (CombatPlayerMagicKind kind in Enum.GetValues(typeof(CombatPlayerMagicKind)))
        {
            var magicKind = kind;
            Button magicButton = CombatBattleMapView.Button(_magicControls, kind.ToString(),
                kind == CombatPlayerMagicKind.Area ? "広範囲魔法" : "全員無敵", font,
                () => PlayerMagicRequested?.Invoke(magicKind));
            CombatHudTheme.StyleButton(magicButton);
            _magicButtons.Add(magicButton);
        }
        _magicView = CombatPlayerMagicView.Create(transform, font);
        _magicCutIn = CombatPlayerMagicCutInView.Create(transform, font);
        _magicView.Closed += () => PlayerMagicClosed?.Invoke();
        _magicView.CastRequested += request => PlayerMagicCastRequested?.Invoke(request);
        _rockPlacementView = CombatRockPlacementView.Create(transform, font);
        _rockPlacementView.Closed += () => RockPlacementClosed?.Invoke();
        _rockPlacementView.PlacementRequested += (placement, completed) =>
        {
            if (RockPlacementConfirmed != null) RockPlacementConfirmed.Invoke(placement, completed);
            else completed(true, null);
        };
        _rockPlacementView.RemovalRequested += () => RockRemovalRequested?.Invoke();
        RefreshRockControls();
    }

    private void RefreshRockControls()
    {
        if (_rockControls == null) return;
        CombatMapSystem mapSystem = CombatSceneContext.Instance != null ? CombatSceneContext.Instance.MapSystem : null;
        MapData map = mapSystem != null ? mapSystem.CurrentMap : null;
        if (_rockMap != map)
        {
            ResetRockPlacement();
            _rockMap = map;
        }
        bool visible = DebugCommandsEnabled && _controlsVisible && CombatBattleFlow.IsRunning;
        _rockControls.gameObject.SetActive(visible);
        _magicControls.gameObject.SetActive(visible);
        foreach (Button button in _magicButtons) button.interactable = map != null;
        foreach (Button button in _rockButtons) button.interactable = map != null;
        if (!visible) ResetRockPlacement();
    }

    public bool OpenRockPlacement(CombatRockShape shape, CombatMapSystem mapSystem, CombatCharacterSystem characters)
    {
        if (!DebugCommandsEnabled || !_controlsVisible || !CombatBattleFlow.IsRunning) return false;
        return _rockPlacementView != null && !_magicView.IsOpen && _rockPlacementView.Open(shape, mapSystem, characters);
    }

    public void ShowPlayerMagicCutIn(SkillId id) => _magicCutIn.Show(id);

    public bool OpenPlayerMagic(CombatPlayerMagicKind kind, CombatMapSystem map, CombatCharacterSystem characters)
    {
        if (!DebugCommandsEnabled || !_controlsVisible || !CombatBattleFlow.IsRunning || _rockPlacementView.IsOpen) return false;
        return _magicView.Open(kind, map, characters);
    }

    public void ResetRockPlacement()
    {
        if (_rockPlacementView != null) _rockPlacementView.Clear();
        if (_magicView != null) _magicView.Clear();
        if (_magicCutIn != null) _magicCutIn.Clear();
    }

    private void EnsureSafeAreaTracked()
    {
        if (_safeAreaTracked) return;
        if (_debugPanel == null || _temporaryControls == null) return;
        Canvas canvas = GetComponentInParent<Canvas>(true);
        if (canvas == null) return;
        CountrySafeArea.Track(_debugPanel.transform as RectTransform);
        CountrySafeArea.Track(_temporaryControls.transform as RectTransform);
        _safeAreaTracked = true;
    }

    private static Button CreateButton(
        Transform parent,
        string objectName,
        string labelValue,
        TMP_FontAsset font)
    {
        GameObject buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);

        GameObject labelObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.SetParent(rect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(8f, 4f);
        labelRect.offsetMax = new Vector2(-8f, -4f);

        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.font = font;
        if (font != null)
        {
            label.fontSharedMaterial = font.material;
        }
        label.text = labelValue;
        label.fontSize = 28f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = CombatHudTheme.TextPrimary;
        label.raycastTarget = false;

        Button button = buttonObject.GetComponent<Button>();
        CombatHudTheme.StyleButton(button);
        return button;
    }

    private void AttachListeners()
    {
        if (_listenersAttached)
        {
            return;
        }

        _menuButton?.onClick.AddListener(OnMenuClicked);
        _speedButton?.onClick.AddListener(OnSpeedClicked);
        _temporarySpeedButton?.onClick.AddListener(OnSpeedClicked);
        _pauseButton?.onClick.AddListener(OnPauseClicked);
        _returnButton?.onClick.AddListener(OnReturnClicked);
        _listenersAttached = true;
    }

    private void DetachListeners()
    {
        if (!_listenersAttached)
        {
            return;
        }

        _menuButton?.onClick.RemoveListener(OnMenuClicked);
        _speedButton?.onClick.RemoveListener(OnSpeedClicked);
        _temporarySpeedButton?.onClick.RemoveListener(OnSpeedClicked);
        _pauseButton?.onClick.RemoveListener(OnPauseClicked);
        _returnButton?.onClick.RemoveListener(OnReturnClicked);
        _listenersAttached = false;
    }

    private void OnMenuClicked() => MenuRequested?.Invoke();
    private void OnSpeedClicked() => SpeedRequested?.Invoke();
    private void OnPauseClicked()
    {
        if (_isPaused)
        {
            ResumeRequested?.Invoke();
            return;
        }

        MenuRequested?.Invoke();
    }
    private void OnReturnClicked() => ReturnToSelectionRequested?.Invoke();
}
