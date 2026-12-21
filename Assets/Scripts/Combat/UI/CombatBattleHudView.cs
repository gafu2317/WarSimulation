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
    private const float DebugControlsWidth = 560f;
    private const float DebugControlsHeight = 76f;
    private const float DebugStoneWidth = 240f;
    private const float DebugSkillDisplaySeconds = 2.2f;

    private sealed class DebugTeamUi
    {
        public RectTransform Root;
        public RectTransform StoneRect;
        public Image StoneFrame;
        public Vector2 StoneBasePos;
        public TMP_Text StoneTitle;
        public TMP_Text StoneHp;
        public Image StoneFill;
        public Image StoneDelayFill;
        public float TargetStoneFill = 1f;
        public float DisplayedStoneFill = 1f;
        public float DelayStoneFill = 1f;
        public int LastStoneHp = -1;
        public bool HasLastStoneHp;
        public float StoneFlashTimer;
        public float StoneShakeTimer;
        public float LastStoneAlertAt = -10f;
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
        public Image HpDelayFill;
        public float TargetFill = 1f;
        public float DisplayedFill = 1f;
        public float DelayFill = 1f;
        public int LastHp = -1;
        public bool HasLastHp;
        public float FlashTimer;
        public CombatStatusIconRow StatusIcons;
        public TMP_Text Objective;
        public TMP_Text Skills;
        public Character Character;
        public Color IdleColor;
        public Color IdleRimColor;
        public float SkillHideAt = float.NegativeInfinity;
    }

    private static readonly List<CombatBattleHudView> s_activeViews = new();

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
    private bool MagicEnabled => _debugUiVisible || _countryBattle;
    private TMP_Text _countryClock;
    private int _lastCountrySeconds = -1;
    private float _nextTeamRefresh;
    private TMP_FontAsset _teamFont;
    private bool _listenersAttached;
    private bool _safeAreaTracked;
    private bool _isPaused;
    private bool _pauseHiddenByRetreat;
    private bool _controlsVisible;
    private GameObject _pauseOverlay;
    private Button _pauseOverlayResumeButton;
    private Button _pauseOverlayAudioButton;
    private Button _pauseOverlayReturnButton;
    private GameObject _retreatConfirmOverlay;
    private RectTransform _retreatConfirmCard;
    private Action _retreatConfirmCallback;
    private Action _retreatCancelCallback;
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
    public static bool IsBlockingModalOpen
    {
        get
        {
            for (int i = s_activeViews.Count - 1; i >= 0; i--)
            {
                var view = s_activeViews[i];
                if (view == null)
                {
                    s_activeViews.RemoveAt(i);
                    continue;
                }
                if (view.isActiveAndEnabled && view.HasBlockingModalOpen) return true;
            }
            return false;
        }
    }

    private bool HasBlockingModalOpen =>
        _isPaused
        || (_retreatConfirmOverlay != null && _retreatConfirmOverlay.activeSelf)
        || (_magicView != null && _magicView.IsOpen)
        || (_rockPlacementView != null && _rockPlacementView.IsOpen);

    private void Awake()
    {
        EnsureBuilt();
    }

    private void OnEnable()
    {
        if (!s_activeViews.Contains(this)) s_activeViews.Add(this);
        EnsureBuilt();
        AttachListeners();
        CombatPartyFocus.Changed -= RefreshDebugFocusVisuals;
        CombatPartyFocus.Changed += RefreshDebugFocusVisuals;
        CombatSkillUseEvents.SkillUsed -= OnDebugSkillUsed;
        CombatSkillUseEvents.SkillUsed += OnDebugSkillUsed;
    }

    private void OnDisable()
    {
        s_activeViews.Remove(this);
        ResetRockPlacement();
        DetachListeners();
        CombatPartyFocus.Changed -= RefreshDebugFocusVisuals;
        CombatSkillUseEvents.SkillUsed -= OnDebugSkillUsed;
    }

    private void OnDestroy()
    {
        s_activeViews.Remove(this);
    }

    private void Update()
    {
        ApplyDebugPanelVisibility();
        RefreshRockControls();
        AnimateHudFeedback();
        if (UseTeamPanels && _debugPanel != null && _debugPanel.activeSelf)
        {
            if (_countryBattle && Time.unscaledTime < _nextTeamRefresh) return;
            _nextTeamRefresh = Time.unscaledTime + .1f;
            RefreshDebugUi();
        }
    }

    public void EnsureBuilt()
    {
        if (isActiveAndEnabled && !s_activeViews.Contains(this)) s_activeViews.Add(this);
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
        if (_temporarySpeedButton != null)
        {
            _temporarySpeedButton.interactable = !visible;
        }
        if (visible) EnsurePauseOverlay();
        if (_pauseOverlay != null)
        {
            _pauseOverlay.SetActive(visible);
            if (visible) _pauseOverlay.transform.SetAsLastSibling();
        }
        if (!visible)
        {
            HideRetreatConfirm(restorePause: false);
        }
    }

    public void ConfirmRetreat(Action onConfirm, Action onCancel = null)
    {
        EnsureRetreatConfirm();
        if (_retreatConfirmOverlay == null)
        {
            onConfirm?.Invoke();
            return;
        }

        if (_pauseOverlay != null && _pauseOverlay.activeSelf)
        {
            _pauseOverlay.SetActive(false);
            _pauseHiddenByRetreat = true;
        }
        else
        {
            _pauseHiddenByRetreat = false;
        }
        _retreatConfirmCallback = onConfirm;
        _retreatCancelCallback = onCancel;
        _retreatConfirmOverlay.SetActive(true);
        _retreatConfirmOverlay.transform.SetAsLastSibling();
        UiSoundPlayer.Play(UiSoundKind.Alert);
    }

    private void HideRetreatConfirm(bool restorePause = false)
    {
        if (_retreatConfirmOverlay != null) _retreatConfirmOverlay.SetActive(false);
        if (restorePause && _pauseHiddenByRetreat && _isPaused && _pauseOverlay != null)
        {
            _pauseOverlay.SetActive(true);
            _pauseOverlay.transform.SetAsLastSibling();
        }
        _pauseHiddenByRetreat = false;
        _retreatConfirmCallback = null;
        _retreatCancelCallback = null;
    }

    internal void ConfigureCountryBattle(TMP_Text fontSource)
    {
        _countryBattle = true;
        var label = _returnButton?.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = "撤退";
        var pauseReturnLabel = _pauseOverlayReturnButton?.GetComponentInChildren<TMP_Text>(true);
        if (pauseReturnLabel != null) pauseReturnLabel.text = "撤退";
        if (_temporaryControls != null)
        {
            _countryClock = CreateDebugText(_temporaryControls.transform, "CountryBattleClock", string.Empty,
                fontSource != null ? fontSource.font : _temporarySpeedText?.font, 20f, TextAlignmentOptions.Center, 40f);
            if (fontSource != null) _countryClock.fontSharedMaterial = fontSource.fontSharedMaterial;
            _countryClock.color = CombatHudTheme.TextParchment;
            _countryClock.fontStyle = FontStyles.Bold;
            _countryClock.transform.SetAsFirstSibling();
            ConfigureTemporaryControls(UseTeamPanels);
        }
        if (_debugAllies != null && UnityEngine.InputSystem.Touchscreen.current != null)
            _debugAllies.Root.offsetMin = new Vector2(DebugSidePanelOuterMargin, 228f);
        EnsureSafeAreaTracked();
    }

    internal void SetCountryTimeRemaining(int seconds)
    {
        if (_countryClock == null || seconds == _lastCountrySeconds) return;
        _lastCountrySeconds = seconds;
        _countryClock.text = $"残り <mspace=0.56em>{seconds / 60}:{seconds % 60:00}</mspace>";
        _countryClock.color = seconds <= 10
            ? CombatHudTheme.HpCritical
            : seconds <= 30 ? CombatHudTheme.HpCaution : CombatHudTheme.TextParchment;
        if (seconds > 10) _countryClock.rectTransform.localScale = Vector3.one;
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

        if (_temporarySpeedButton != null)
        {
            CombatHudTheme.StyleButton(_temporarySpeedButton, active: speed > 1.01f);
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
        controlsRect.sizeDelta = new Vector2(DebugControlsWidth, DebugControlsHeight);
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
        float bottomMargin = team == CombatTeam.Ally && UnityEngine.InputSystem.Touchscreen.current != null
            ? 228f
            : DebugSidePanelBottomMargin;
        root.offsetMin = team == CombatTeam.Ally
            ? new Vector2(DebugSidePanelOuterMargin, bottomMargin)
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
        Vector2 stonePos = new Vector2(
            team == CombatTeam.Ally ? -stoneOffset : stoneOffset, -DebugSidePanelTopMargin);
        stoneRect.anchoredPosition = stonePos;
        stoneRect.sizeDelta = new Vector2(DebugStoneWidth, DebugControlsHeight);
        teamUi.StoneRect = stoneRect;
        teamUi.StoneBasePos = stonePos;
        CombatHudTheme.ApplyRoundedFill(
            stoneObject.GetComponent<Image>(),
            team == CombatTeam.Ally ? CombatHudTheme.AllySurface : CombatHudTheme.EnemySurface);
        teamUi.StoneFrame = CombatHudTheme.EnsureBorderFrame(stoneRect, CombatHudTheme.BorderQuiet);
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

        CreateDebugBar(stoneRect, "HpBar", 12f, out Image stoneFill, out Image stoneDelayFill);
        stoneFill.color = team == CombatTeam.Ally
            ? CombatHudTheme.AllyBar
            : CombatHudTheme.EnemyBar;
        teamUi.StoneFill = stoneFill;
        teamUi.StoneDelayFill = stoneDelayFill;

        teamUi.CharacterContent = CreateDebugScroll(root, "CharacterList");
        return teamUi;
    }

    private static void CreateDebugBar(
        Transform parent,
        string objectName,
        float height,
        out Image fill)
    {
        CreateDebugBar(parent, objectName, height, out fill, out _);
    }

    private static void CreateDebugBar(
        Transform parent,
        string objectName,
        float height,
        out Image fill,
        out Image delayFill)
    {
        GameObject barObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(Image),
            typeof(Mask),
            typeof(LayoutElement));
        RectTransform barRect = barObject.GetComponent<RectTransform>();
        barRect.SetParent(parent, false);
        Image backgroundImage = barObject.GetComponent<Image>();
        CombatHudTheme.ApplyRoundedFill(backgroundImage, CombatHudTheme.SurfaceRecess, pill: true);
        barObject.GetComponent<Mask>().showMaskGraphic = true;
        barObject.GetComponent<LayoutElement>().preferredHeight = height;

        GameObject delayObject = new GameObject("DelayFill", typeof(RectTransform), typeof(Image));
        RectTransform delayRect = delayObject.GetComponent<RectTransform>();
        delayRect.SetParent(barRect, false);
        delayRect.anchorMin = Vector2.zero;
        delayRect.anchorMax = Vector2.one;
        delayRect.offsetMin = new Vector2(1.5f, 1.5f);
        delayRect.offsetMax = new Vector2(-1.5f, -1.5f);
        delayFill = delayObject.GetComponent<Image>();
        delayFill.sprite = CombatWorldHealthBar.GetWhiteSprite();
        delayFill.type = Image.Type.Filled;
        delayFill.fillMethod = Image.FillMethod.Horizontal;
        delayFill.fillOrigin = 0;
        delayFill.color = new Color(1f, 0.88f, 0.65f, 0.52f);
        delayFill.raycastTarget = false;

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
        fill.raycastTarget = false;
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
        scroll.scrollSensitivity = UiScroll.Sensitivity;
        UiScrollEdgeFade.Attach(scroll, new Color32(42, 52, 64, 255));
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
        var cardMotion = cardObject.AddComponent<UiButtonMotion>();
        cardMotion.Configure(transparentTarget: false, disabledTextColor: CombatHudTheme.TextSecondary, soundOverride: UiSoundKind.Click);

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

        CreateDebugBar(cardRect, "HpBar", 9f, out Image hpFill, out Image hpDelayFill);
        hpFill.color = CombatHudTheme.HpHealthy;
        card.HpFill = hpFill;
        card.HpDelayFill = hpDelayFill;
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
        float barWidth = debug ? (_countryBattle ? 640f : DebugControlsWidth) : 620f;
        if (debug)
        {
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -DebugSidePanelTopMargin);
            rect.sizeDelta = new Vector2(barWidth, DebugControlsHeight);
        }
        else
        {
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -150f);
            rect.sizeDelta = new Vector2(620f, 76f);
        }

        UpdateStoneCardOffset(_debugAllies, -1f, barWidth);
        UpdateStoneCardOffset(_debugEnemies, 1f, barWidth);

        HorizontalLayoutGroup layout = _temporaryControls.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(8, 8, 8, 8);
        layout.spacing = 8f;

        TMP_Text[] labels = _temporaryControls.GetComponentsInChildren<TMP_Text>(includeInactive: true);
        for (int i = 0; i < labels.Length; i++)
        {
            labels[i].fontSize = debug ? 20f : 26f;
        }
    }

    private static void UpdateStoneCardOffset(DebugTeamUi teamUi, float side, float controlsWidth)
    {
        if (teamUi?.StoneRect == null) return;
        float stoneOffset = controlsWidth * 0.5f + 12f;
        Vector2 pos = new Vector2(side * stoneOffset, -DebugSidePanelTopMargin);
        teamUi.StoneBasePos = pos;
        if (teamUi.StoneShakeTimer <= 0f) teamUi.StoneRect.anchoredPosition = pos;
    }

    private void AnimateHudFeedback()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f) return;

        if (_countryBattle && _countryClock != null && _lastCountrySeconds >= 0 && _lastCountrySeconds <= 10)
        {
            float pulse = 1f + 0.06f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f));
            _countryClock.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
        }

        AnimateTeamBars(_debugAllies, dt);
        AnimateTeamBars(_debugEnemies, dt);
    }

    private static void AnimateTeamBars(DebugTeamUi teamUi, float dt)
    {
        if (teamUi == null) return;

        if (teamUi.StoneFill != null)
        {
            teamUi.DisplayedStoneFill = Mathf.MoveTowards(teamUi.DisplayedStoneFill, teamUi.TargetStoneFill, dt * 1.8f);
            teamUi.DelayStoneFill = Mathf.MoveTowards(teamUi.DelayStoneFill, teamUi.TargetStoneFill, dt * 0.55f);
            teamUi.StoneFill.fillAmount = teamUi.DisplayedStoneFill;
            if (teamUi.StoneDelayFill != null) teamUi.StoneDelayFill.fillAmount = teamUi.DelayStoneFill;
        }

        if (teamUi.StoneFlashTimer > 0f)
        {
            teamUi.StoneFlashTimer = Mathf.Max(0f, teamUi.StoneFlashTimer - dt);
            if (teamUi.StoneFrame != null)
            {
                float t = teamUi.StoneFlashTimer / 0.28f;
                teamUi.StoneFrame.color = Color.Lerp(CombatHudTheme.BorderQuiet, CombatHudTheme.HpCritical, t);
            }
        }

        if (teamUi.StoneShakeTimer > 0f && teamUi.StoneRect != null)
        {
            teamUi.StoneShakeTimer = Mathf.Max(0f, teamUi.StoneShakeTimer - dt);
            float mag = 5f * (teamUi.StoneShakeTimer / 0.32f);
            float x = Mathf.Sin(Time.unscaledTime * 55f) * mag;
            teamUi.StoneRect.anchoredPosition = teamUi.StoneBasePos + new Vector2(x, 0f);
            if (teamUi.StoneShakeTimer <= 0f) teamUi.StoneRect.anchoredPosition = teamUi.StoneBasePos;
        }

        for (int i = 0; i < teamUi.Characters.Count; i++)
        {
            DebugCharacterUi card = teamUi.Characters[i];
            if (card == null || card.Root == null || !card.Root.activeSelf) continue;

            if (card.HpFill != null)
            {
                card.DisplayedFill = Mathf.MoveTowards(card.DisplayedFill, card.TargetFill, dt * 2.4f);
                card.DelayFill = Mathf.MoveTowards(card.DelayFill, card.TargetFill, dt * 0.65f);
                card.HpFill.fillAmount = card.DisplayedFill;
                if (card.HpDelayFill != null) card.HpDelayFill.fillAmount = card.DelayFill;
            }

            if (card.FlashTimer > 0f && card.Background != null)
            {
                card.FlashTimer = Mathf.Max(0f, card.FlashTimer - dt);
                float t = card.FlashTimer / 0.2f;
                bool selected = card.Character != null && card.Character == CombatPartyFocus.Selected;
                Color baseCol = selected ? CombatHudTheme.FocusSurface : card.IdleColor;
                card.Background.color = Color.Lerp(baseCol, new Color(0.95f, 0.36f, 0.32f, 0.96f), t * 0.45f);
            }
        }
    }

    private void EnsurePauseOverlay()
    {
        if (_pauseOverlay != null) return;

        TMP_FontAsset font = _teamFont ?? GetComponentInChildren<TMP_Text>(includeInactive: true)?.font;
        var root = new GameObject("PauseOverlay", typeof(RectTransform), typeof(Image), typeof(Button));
        var rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(transform, false);
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
        var dim = root.GetComponent<Image>();
        dim.color = new Color(0.03f, 0.05f, 0.08f, 0.68f);
        var dimButton = root.GetComponent<Button>();
        dimButton.transition = Selectable.Transition.None;
        dimButton.onClick.AddListener(OnPauseClicked);

        var card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        var cardRect = card.GetComponent<RectTransform>();
        cardRect.SetParent(rootRect, false);
        cardRect.anchorMin = cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(460f, 340f);
        CombatHudTheme.ApplyRoundedFill(card.GetComponent<Image>(), CombatHudTheme.Surface);
        CombatHudTheme.EnsureBorderFrame(cardRect, CombatHudTheme.FocusBorder);
        CombatHudTheme.EnsureShadow(card, -4f, 0.45f);

        var layout = card.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(28, 28, 26, 26);
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var title = CreateDebugText(cardRect, "Title", "一時停止中", font, 30f, TextAlignmentOptions.Center, 46f);
        title.color = CombatHudTheme.TextParchment;
        title.fontStyle = FontStyles.Bold;

        _pauseOverlayResumeButton = CreateOverlayButton(cardRect, "ResumeButton", "再開", font, 62f, () => ResumeRequested?.Invoke(), active: true);
        _pauseOverlayAudioButton = CreateOverlayButton(cardRect, "AudioSettingsButton", "音量設定", font, 62f, () => CombatAudioSettingsView.Open(transform));
        _pauseOverlayReturnButton = CreateOverlayButton(
            cardRect,
            "OverlayReturnButton",
            _countryBattle ? "撤退" : "編成に戻る",
            font,
            62f,
            () => ReturnToSelectionRequested?.Invoke());

        _pauseOverlay = root;
        _pauseOverlay.SetActive(false);
    }

    private void EnsureRetreatConfirm()
    {
        if (_retreatConfirmOverlay != null) return;

        TMP_FontAsset font = _teamFont ?? GetComponentInChildren<TMP_Text>(includeInactive: true)?.font;
        var root = new GameObject("RetreatConfirmOverlay", typeof(RectTransform), typeof(Image), typeof(Button));
        var rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(transform, false);
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
        var dim = root.GetComponent<Image>();
        dim.color = new Color(0.02f, 0.03f, 0.05f, 0.84f);
        var dimBtn = root.GetComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(CancelRetreatConfirm);

        var card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        _retreatConfirmCard = card.GetComponent<RectTransform>();
        _retreatConfirmCard.SetParent(rootRect, false);
        _retreatConfirmCard.anchorMin = _retreatConfirmCard.anchorMax = new Vector2(0.5f, 0.5f);
        _retreatConfirmCard.sizeDelta = new Vector2(560f, 290f);
        CombatHudTheme.ApplyRoundedFill(card.GetComponent<Image>(), new Color32(28, 35, 45, 252));
        CombatHudTheme.EnsureBorderFrame(_retreatConfirmCard, new Color32(198, 96, 92, 230));
        CombatHudTheme.EnsureShadow(card, -4f, 0.5f);

        var layout = card.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(28, 28, 24, 24);
        layout.spacing = 14f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var title = CreateDebugText(_retreatConfirmCard, "Title", "撤退しますか？", font, 30f, TextAlignmentOptions.Center, 44f);
        title.color = CombatHudTheme.TextParchment;
        title.fontStyle = FontStyles.Bold;

        var message = CreateDebugText(
            _retreatConfirmCard,
            "Message",
            "敗北扱いとなり、出撃メンバーのCPと武器耐久が消費されます。",
            font,
            22f,
            TextAlignmentOptions.Center,
            72f);
        message.color = CombatHudTheme.TextPrimary;
        message.textWrappingMode = TextWrappingModes.Normal;

        var actions = new GameObject("Actions", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        var actionsRect = actions.GetComponent<RectTransform>();
        actionsRect.SetParent(_retreatConfirmCard, false);
        actions.GetComponent<LayoutElement>().preferredHeight = 64f;
        var actionLayout = actions.GetComponent<HorizontalLayoutGroup>();
        actionLayout.spacing = 14f;
        actionLayout.childControlWidth = actionLayout.childControlHeight = true;
        actionLayout.childForceExpandWidth = actionLayout.childForceExpandHeight = true;

        CreateOverlayButton(actionsRect, "CancelRetreatButton", "戻る", font, 64f, CancelRetreatConfirm);
        var confirm = CreateOverlayButton(actionsRect, "ConfirmRetreatButton", "撤退する", font, 64f, ConfirmRetreatAction);
        var cb = confirm.colors;
        cb.normalColor = new Color32(153, 81, 77, 255);
        cb.highlightedColor = new Color32(174, 94, 89, 255);
        cb.pressedColor = new Color32(124, 62, 59, 255);
        confirm.colors = cb;

        _retreatConfirmOverlay = root;
        _retreatConfirmOverlay.SetActive(false);
    }

    private void CancelRetreatConfirm()
    {
        Action onCancel = _retreatCancelCallback;
        HideRetreatConfirm(restorePause: true);
        onCancel?.Invoke();
    }

    private void ConfirmRetreatAction()
    {
        Action onConfirm = _retreatConfirmCallback;
        HideRetreatConfirm(restorePause: false);
        onConfirm?.Invoke();
    }

    private static Button CreateOverlayButton(
        Transform parent,
        string objectName,
        string labelValue,
        TMP_FontAsset font,
        float height,
        Action onClick,
        bool active = false)
    {
        Button button = CreateButton(parent, objectName, labelValue, font);
        var le = button.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        CombatHudTheme.StyleButton(button, active: active);
        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.fontSize = 24f;
        if (onClick != null) button.onClick.AddListener(() => onClick());
        return button;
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
            teamUi.StoneHp.text = $"<mspace=0.56em>{state.HP}/{state.MaxHP}</mspace>";
            float ratio = Mathf.Clamp01(state.HP / (float)Mathf.Max(1, state.MaxHP));
            if (!teamUi.HasLastStoneHp || !Application.isPlaying)
            {
                teamUi.HasLastStoneHp = true;
                teamUi.LastStoneHp = state.HP;
                teamUi.DisplayedStoneFill = ratio;
                teamUi.DelayStoneFill = ratio;
            }
            else if (state.HP < teamUi.LastStoneHp)
            {
                teamUi.StoneFlashTimer = 0.28f;
                teamUi.StoneShakeTimer = 0.32f;
                if (team == CombatTeam.Ally && Time.unscaledTime - teamUi.LastStoneAlertAt >= 2.5f)
                {
                    teamUi.LastStoneAlertAt = Time.unscaledTime;
                    UiSoundPlayer.Play(UiSoundKind.Alert);
                }
            }
            else if (ratio > teamUi.DelayStoneFill)
            {
                teamUi.DelayStoneFill = ratio;
            }
            teamUi.LastStoneHp = state.HP;
            teamUi.TargetStoneFill = ratio;
            teamUi.StoneFill.fillAmount = teamUi.DisplayedStoneFill;
            if (teamUi.StoneDelayFill != null) teamUi.StoneDelayFill.fillAmount = teamUi.DelayStoneFill;
        }
        else
        {
            teamUi.StoneHp.text = "HP -/-";
            teamUi.TargetStoneFill = 0f;
            teamUi.DisplayedStoneFill = 0f;
            teamUi.DelayStoneFill = 0f;
            teamUi.StoneFill.fillAmount = 0f;
            if (teamUi.StoneDelayFill != null) teamUi.StoneDelayFill.fillAmount = 0f;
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
            if (changed || !card.HasLastHp || !Application.isPlaying)
            {
                card.HasLastHp = true;
                card.LastHp = character.HP;
                card.DisplayedFill = hpRatio;
                card.DelayFill = hpRatio;
            }
            else if (character.HP < card.LastHp)
            {
                card.FlashTimer = 0.2f;
            }
            else if (hpRatio > card.DelayFill)
            {
                card.DelayFill = hpRatio;
            }
            card.LastHp = character.HP;
            card.TargetFill = hpRatio;
            card.HpFill.fillAmount = card.DisplayedFill;
            if (card.HpDelayFill != null) card.HpDelayFill.fillAmount = card.DelayFill;
            card.HpFill.color = CombatHudTheme.HpColor(hpRatio);
            card.StatusIcons.Refresh(character);
            if (!_countryBattle || changed)
            {
                string weapon = character.EquippedWeapon != null && character.EquippedWeapon.Kind == WeaponKind.Rosary
                    ? "ロザリオ"
                    : CombatAiDebugLabels.WeaponShort(character.EquippedWeapon);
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
        _rockControls.anchoredPosition = new Vector2(-186, DebugSidePanelBottomMargin);
        _rockControls.sizeDelta = new Vector2(560, 64);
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
        _magicControls.anchoredPosition = new Vector2(DebugCommandsEnabled ? 290f : 0f, DebugSidePanelBottomMargin);
        _magicControls.sizeDelta = new Vector2(360f, 64f);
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
        CombatFloatingNumberSystem.EnsureActive(font);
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
        _magicControls.gameObject.SetActive(MagicEnabled && _controlsVisible && CombatBattleFlow.IsRunning);
        _magicControls.anchoredPosition = new Vector2(DebugCommandsEnabled ? 290f : 0f, DebugSidePanelBottomMargin);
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

    public bool OpenPlayerMagic(
        CombatPlayerMagicKind kind,
        CombatMapSystem map,
        CombatCharacterSystem characters,
        bool editableParameters = true)
    {
        if (!MagicEnabled || !_controlsVisible || !CombatBattleFlow.IsRunning || _rockPlacementView.IsOpen) return false;
        return _magicView.Open(kind, map, characters, editableParameters: editableParameters);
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
