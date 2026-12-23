using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class CountryExpeditionPanel : MonoBehaviour
{
    [SerializeField] private CountryWorldMapData _data;
    [SerializeField] private CountryGovernmentPanel _government;
    [SerializeField] private CountryPersonnelPanel _personnel;
    [SerializeField] private CountrySettingsPanel _settings;
    [SerializeField] private CountryDefensePanel _defense;
    [SerializeField] private GameObject _window, _logWindow;
    [SerializeField] private CanvasGroup _shell;
    [SerializeField] private CountryWorldMapView _map;
    [SerializeField] private CountryFormationView _formation;
    [SerializeField] private RectTransform _logContent;
    [SerializeField] private GameObject _destinationPage, _formationPage, _route, _enemy;
    [SerializeField] private CountryExpeditionRow _rowPrefab;
    [SerializeField] private CountryRosterConfirm _confirmation, _logDetails;
    [SerializeField] private Button _open, _back, _next, _depart, _log, _logClose;
    [SerializeField] private TextMeshProUGUI _dateText, _targetName, _ownerName, _days, _schedule, _targetNotice, _enemyText, _logLabel, _logEmpty;
    [SerializeField] private TextMeshProUGUI _targetStep, _memberStep, _departureStatus;
    private readonly List<CountryExpeditionRow> _logRows = new();
    private CountryRoster _roster;
    private CountryExpeditionState _state;
    private DateManager _date;
    private CountryExpeditionDraft _draft;
    private InputAction _escape;
    private GameObject _returnFocus;
    private bool _cameraInput, _comparisonInput;
    private CountryWeaponSheet _weapons;
    private CountryMemberSheet _picker;
    private RectTransform _pageBand;
    private bool _showingMembers;
    private bool _autoOpenedSingleLog;
    private Color _nextLabelColor = Color.white;
    private string _autoNotice;
    private float _autoNoticeUntil;
    [SerializeField] private TextMeshProUGUI _hudCount, _departureNotice;
    private float _noticeUntil;
    public bool IsOpen => _window.activeSelf;
    public CountryExpeditionDraft Draft => _draft;
    public CountryExpeditionState State => _state;
    internal CountryWorldMapData WorldData => _data;
    internal CountryRosterData RosterData => _formation.Data;
    internal CountryFormationView FormationView => _formation;

    private void Awake()
    {
        _departureNotice.raycastTarget = false;
        _open.onClick.AddListener(Open); _back.onClick.AddListener(Back); _depart.onClick.AddListener(ConfirmDeparture);
        if (_hudCount != null && _hudCount.transform.parent.TryGetComponent<Button>(out var hudButton))
            hudButton.onClick.AddListener(OpenActiveFromHud);
        _next.onClick.AddListener(() => ShowPage(true));
        if (_next != null && _next.GetComponentInChildren<TMP_Text>(true) is TMP_Text nextLabel)
            _nextLabelColor = nextLabel.color;
        _log.onClick.AddListener(OpenLog); _logClose.onClick.AddListener(CloseLog);
        if (_logWindow != null)
            CountryPopIn.Attach(_logWindow, _logWindow.transform.Find("Card") as RectTransform,
                _logWindow.transform.Find("Dim")?.GetComponent<Graphic>(), addTrim: false);
        if (_logDetails != null) _logDetails.Closed += OnLogDetailsClosed;
        _formation.AddRequested += () => _picker.Open(_draft.Members, -1, SelectionReason);
        _formation.PrimaryRequested += soldier => _picker.Open(_draft.Members, soldier, SelectionReason);
        _formation.SecondaryRequested += soldier => { _draft.Toggle(soldier); Refresh(); };
        _formation.WeaponRequested += soldier => _weapons.Open(soldier);
        _formation.AutoRequested += () =>
        {
            int changed = CountryCombatPower.AutoEquip(_roster, _draft.Members);
            UiSoundPlayer.Play(UiSoundKind.Equip);
            _autoNotice = changed > 0 ? $"おまかせ装備：{changed}人の装備を更新" : "装備はすでに最適です";
            _autoNoticeUntil = Time.unscaledTime + 2.5f;
            Refresh();
        };
        _formation.Warning = soldier => !_roster.IsUsableWeapon(_roster.EquippedWeapon(soldier));
        _formation.Status = soldier => _formation.Warning(soldier) ? "武器なし" : "";
        _escape = new InputAction("Close expedition", InputActionType.Button, "<Keyboard>/escape");
        _escape.performed += _ => {
            if (_logDetails.IsOpen) _logDetails.Close(); else if (_confirmation.IsOpen) _confirmation.Close();
            else if (_weapons.IsOpen) _weapons.Close(); else if (_picker.IsOpen) _picker.Close();
            else if (_logWindow.activeSelf) CloseLog(); else Back();
        };
    }

    private void Start()
    {
        _date = DateManager.Instance;
        if (_date == null || PlayDataManager.Instance == null) { enabled = false; return; }
        _state = PlayDataManager.Instance.GetOrCreateExpeditions(_data, _formation.Data, CountryDate.From(_date));
        _roster = PlayDataManager.Instance.Roster;
        _formation.Initialize(_roster); _map.Initialize(_state, SelectRegion);
        _formation.CanAdd = true;
        _formation.SetActions("⇄ 入れ替え", "外す");
        _weapons = new CountryWeaponSheet(_formation, _window.transform);
        _weapons.Equip += (soldier, weapon) => _roster.TryEquip(soldier, weapon);
        _picker = new CountryMemberSheet(_formation, _window.transform);
        _picker.Chosen += Choose;
        var band = new GameObject("PageBarBackground", typeof(RectTransform), typeof(Image));
        _pageBand = (RectTransform)band.transform; _pageBand.SetParent(_window.transform, false); _pageBand.SetAsFirstSibling();
        band.GetComponent<Image>().raycastTarget = false;
        CountryGovernmentTheme.StyleFooter(_pageBand, _back);
        CountrySafeArea.FitBottomBand(_pageBand, (RectTransform)_shell.transform, CountryGovernmentTheme.PageBarHeight);
        if (_back.transform.parent.Find("ExpeditionTitle") is Transform title) title.gameObject.SetActive(false);
        CountryGovernmentTheme.NormalizeFooterButton(_back.transform, 0f);
        CountryGovernmentTheme.NormalizeFooterButton(_next.transform);
        CountryGovernmentTheme.NormalizeFooterButton(_depart.transform);
        _state.Changed += StateChanged;
        RefreshHud();
    }

    public void Open()
    {
        if (_state == null || IsOpen || !isActiveAndEnabled) return;
        _defense?.Close();
        _settings.Close(); _personnel.Close(); _government.Close(); _government.FacilityPopup?.Close(); _date.Pause();
        _returnFocus = EventSystem.current?.currentSelectedGameObject;
        _cameraInput = _government.CameraControls != null && _government.CameraControls.InputEnabled;
        _comparisonInput = _government.Comparison != null && _government.Comparison.InputEnabled;
        if (_government.CameraControls != null) _government.CameraControls.InputEnabled = false;
        if (_government.Comparison != null) _government.Comparison.InputEnabled = false;
        _draft = new CountryExpeditionDraft(_roster);
        _departureNotice.transform.parent.gameObject.SetActive(false);
        _window.SetActive(true); _escape.Enable();
        ShowPage(false);
    }

    public void SelectRegion(int region)
    {
        if (!IsOpen) return;
        _draft.Target = region; Refresh();
    }
    private void Choose(int replace, int soldier)
    {
        if (!_state.CanSelect(soldier, _draft.Target, out _)) return;
        if (replace >= 0) _draft.Replace(replace, soldier);
        else if (_draft.Members.Count < CountryFormationView.MaxMembers) _draft.Toggle(soldier);
        _formation.Select(soldier);
        Refresh();
    }

    private void Refresh()
    {
        if (!IsOpen || _draft == null) return;
        _dateText.text = $"{_date.CurrentMonth}月{_date.CurrentDay}日";
        _logLabel.text = $"遠征中 {_state.Active.Count}隊";
        _map.Refresh(_draft.Target);
        int target = _draft.Target;
        bool hasTarget = target >= 0, targetReady = _state.CanTarget(target);
        bool ownTerritory = hasTarget && _state.Owner(target) == 0;
        int days = hasTarget ? _data.TravelDays(target) : 0;
        _route.SetActive(hasTarget && !ownTerritory);
        _ownerName.gameObject.SetActive(hasTarget);
        var ownerRect = _ownerName.rectTransform;
        var noticeRect = _targetNotice.rectTransform;
        noticeRect.anchoredPosition = new Vector2(noticeRect.anchoredPosition.x,
            ownerRect.anchoredPosition.y - (hasTarget ? ownerRect.rect.height + 12 : 0));
        if (hasTarget)
        {
            _targetName.text = _data.Regions[target].Name;
            _ownerName.text = _data.Nations[_state.Owner(target)].Name;
            _days.text = $"{days}日";
            _targetNotice.text = targetReady ? "遠征可能・到着すると戦闘" : ownTerritory ? "自国の領地" : _state.Active.Any(trip => trip.Target == target) ? "遠征不可・すでに部隊が遠征中" : "遠征不可・自領に隣接していない";
        }
        else { _targetName.text = "領地を選ぶ"; _targetNotice.text = "明るい境界の領地へ遠征できる"; }
        _targetNotice.color = targetReady ? CountryGovernmentTheme.PositiveInk :
            hasTarget && !ownTerritory ? CountryGovernmentTheme.ErrorInk : CountryGovernmentTheme.PaperMuted;
        _schedule.text = targetReady ? $"出発　{_state.Today}\n到着　{_state.Today.AddDays(days)}\n帰還　{_state.Today.AddDays(days * 2)}" : "";
        _schedule.gameObject.SetActive(targetReady);
        _enemy.SetActive(targetReady);
        _enemyText.text = $"人数　{CountryBattle.MaxEnemies}人\n武器　" +
            string.Join("・", Enumerable.Range(0, CountryBattle.MaxEnemies).Select(i => CountryRoster.WeaponName(CountryBattle.EnemyWeapon(i))));
        if (_showingMembers) _formation.Show(_draft.Members, targetReady ? _data.Regions[target].EnemyPercent : -1);
        bool valid = _state.ValidateDeparture(_draft.Target, _draft.Members, _draft.Weapons(), out string departureReason);
        if (_next != null && _next.GetComponentInChildren<TMP_Text>(true) is TMP_Text nextLabel)
            nextLabel.color = targetReady ? _nextLabelColor : CountryGovernmentTheme.DisabledText;
        UpdateStep(_targetStep, "領地選択", !_showingMembers, targetReady);
        UpdateStep(_memberStep, "編成", _showingMembers, valid);
        _departureStatus.gameObject.SetActive(_showingMembers);
        bool showAutoNotice = Time.unscaledTime < _autoNoticeUntil && !string.IsNullOrEmpty(_autoNotice);
        _departureStatus.text = showAutoNotice ? _autoNotice
            : valid ? $"到着 {_state.Today.AddDays(days)}　帰還 {_state.Today.AddDays(days * 2)}" : departureReason;
        _departureStatus.color = showAutoNotice ? CountryGovernmentTheme.AccentText
            : valid ? CountryGovernmentTheme.Text : CountryGovernmentTheme.Error;
    }

    private static void UpdateStep(TextMeshProUGUI label, string name, bool current, bool ready)
    {
        label.text = $"{(current ? "› " : "")}{name}{(ready ? " ✓" : "")}";
        label.color = current ? CountryGovernmentTheme.AccentText : CountryGovernmentTheme.Muted;
    }

    private void ShowPage(bool formation)
    {
        if (!IsOpen || _draft == null || !_shell.interactable) return;
        _showingMembers = formation;
        _destinationPage.SetActive(!formation);
        _formationPage.SetActive(formation);
        _next.gameObject.SetActive(!formation);
        _depart.gameObject.SetActive(formation);
        _back.GetComponentInChildren<TextMeshProUGUI>().text = formation ? "‹ 領地を選ぶ" : CountryGovernmentTheme.CountryReturnText;
        float backWidth = formation ? 260 : CountryGovernmentTheme.PageBarBackWidth;
        CountryGovernmentTheme.PlacePageItem((RectTransform)_back.transform, 0, 0,
            backWidth, CountryGovernmentTheme.PageBarBackY, CountryGovernmentTheme.PageBarBackHeight);
        Refresh();
        EventSystem.current?.SetSelectedGameObject(null);
    }

    private string SelectionReason(int soldier)
    {
        if (_draft == null || _state.CanSelect(soldier, _draft.Target, out string reason)) return "";
        return reason.StartsWith("訓練開始") ? "帰還が間に合わない" : reason;
    }

    private void ConfirmDeparture()
    {
        if (!_state.ValidateDeparture(_draft.Target, _draft.Members, _draft.Weapons(), out _))
        {
            var problems = _state.DepartureProblems(_draft.Target, _draft.Members, _draft.Weapons());
            _confirmation.ShowDetails("出発できない", string.Join("\n", problems.Select(problem => "・" + problem)));
            return;
        }
        int target = _draft.Target; int[] members = _draft.Members.ToArray(), weapons = _draft.Weapons();
        var trip = new CountryExpeditionTrip(target, _state.Today, _data.TravelDays(target), members, weapons);
        string body = $"1人につきCP{_data.BattleCPCost}・武器耐久1を消費する。\n\n" +
            CountryExpeditionRow.Details(_state, trip, _roster, false) + "\n\n帰還までメンバーと装備は変更できない。";
        string warnings = string.Join("\n", members.Select((id, i) => _roster.BattleWarning(id, weapons[i], _data.BattleCPCost)).Where(text => text.Length > 0));
        if (warnings.Length > 0) body += "\n\n" + warnings;
        _confirmation.Show("遠征に出発", body, "出発する", () => {
            if (_state.TryDepart(target, members, weapons, out _)) Close(); else Refresh();
        });
    }

    internal void ShowBattleLaunchFailure() => ShowHudNotice("戦闘画面を開けなかった\n時間を進めると再試行できる");

    private void ShowHudNotice(string message)
    {
        _departureNotice.text = message;
        _departureNotice.transform.parent.gameObject.SetActive(true);
        _departureNotice.gameObject.SetActive(true);
        _noticeUntil = Time.unscaledTime + 5;
    }
    private bool _openedLogFromHud;

    private void OpenActiveFromHud()
    {
        if (_state == null || _state.Active.Count == 0 || _logWindow.activeSelf) return;
        if (IsOpen) { OpenLog(); return; }
        _defense?.Close();
        _settings.Close(); _personnel.Close(); _government.Close(); _government.FacilityPopup?.Close();
        _date?.Pause();
        _returnFocus = EventSystem.current?.currentSelectedGameObject;
        _cameraInput = _government.CameraControls != null && _government.CameraControls.InputEnabled;
        _comparisonInput = _government.Comparison != null && _government.Comparison.InputEnabled;
        if (_government.CameraControls != null) _government.CameraControls.InputEnabled = false;
        if (_government.Comparison != null) _government.Comparison.InputEnabled = false;
        _openedLogFromHud = true;
        _window.SetActive(true); _shell.gameObject.SetActive(false);
        _escape.Enable();
        OpenLog();
    }

    private void OpenLog()
    {
        _shell.interactable = _shell.blocksRaycasts = false; _logWindow.SetActive(true);
        _logEmpty.gameObject.SetActive(_state.Active.Count == 0);
        foreach (var row in _logRows) { row.gameObject.SetActive(false); Destroy(row.gameObject); } _logRows.Clear();
        _autoOpenedSingleLog = _state.Active.Count == 1;
        foreach (var trip in _state.Active)
        {
            var row = Instantiate(_rowPrefab, _logContent); _logRows.Add(row);
            void Show() => _logDetails.ShowDetails("遠征の状況", CountryExpeditionRow.Details(_state, trip, _roster, false));
            row.Bind(_state, trip, false, Show);
            if (_state.Active.Count == 1) Show();
        }
        _logClose.Select();
    }
    private void OnLogDetailsClosed()
    {
        if (!_autoOpenedSingleLog) return;
        _autoOpenedSingleLog = false;
        CloseLog();
    }
    private void CloseLog()
    {
        _autoOpenedSingleLog = false;
        if (!_logWindow.activeSelf && !_openedLogFromHud) return;
        _logDetails.Close(); _logWindow.SetActive(false); _shell.interactable = _shell.blocksRaycasts = true;
        if (_openedLogFromHud)
        {
            _openedLogFromHud = false;
            _window.SetActive(false); _shell.gameObject.SetActive(true);
            _escape.Disable();
            if (_government.CameraControls != null) _government.CameraControls.InputEnabled = _cameraInput;
            if (_government.Comparison != null) _government.Comparison.InputEnabled = _comparisonInput;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_returnFocus != null && _returnFocus.activeInHierarchy ? _returnFocus : null);
        }
    }
    private void Back()
    {
        if (_showingMembers) ShowPage(false);
        else Close();
    }
    public void Close()
    {
        _weapons?.Close(); _picker?.Close();
        if (!IsOpen) return;
        _confirmation.Close(); CloseLog(); _window.SetActive(false); _escape.Disable(); _draft = null;
        if (_government.CameraControls != null) _government.CameraControls.InputEnabled = _cameraInput;
        if (_government.Comparison != null) _government.Comparison.InputEnabled = _comparisonInput;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_returnFocus != null && _returnFocus.activeInHierarchy ? _returnFocus : null);
    }
    private void RefreshHud()
    {
        _hudCount.text = $"遠征中 {_state.Active.Count}隊";
        _hudCount.gameObject.SetActive(true); _hudCount.transform.parent.gameObject.SetActive(_state.Active.Count > 0);
    }
    private void StateChanged() { RefreshHud(); if (IsOpen) Refresh(); }
    private void Update()
    {
        if (!string.IsNullOrEmpty(_autoNotice) && Time.unscaledTime >= _autoNoticeUntil)
        {
            _autoNotice = null;
            if (IsOpen) Refresh();
        }
        if (IsOpen && _pageBand != null)
            CountrySafeArea.FitBottomBand(_pageBand, (RectTransform)_shell.transform,
                CountryGovernmentTheme.PageBarHeight);
        if (_departureNotice.transform.parent.gameObject.activeSelf && Time.unscaledTime >= _noticeUntil) _departureNotice.transform.parent.gameObject.SetActive(false);
    }
    private void OnDisable() => Close();
    private void OnDestroy()
    {
        _open?.onClick.RemoveListener(Open); _escape?.Dispose();
        if (_logDetails != null) _logDetails.Closed -= OnLogDetailsClosed;
        if (_hudCount != null && _hudCount.transform.parent.TryGetComponent<Button>(out var hudButton))
            hudButton.onClick.RemoveListener(OpenActiveFromHud);
        if (_state != null) _state.Changed -= StateChanged;
    }
}
