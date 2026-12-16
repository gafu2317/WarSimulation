using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Theme = CountryGovernmentTheme;

public sealed class CountryDefensePanel : MonoBehaviour
{
    [SerializeField] private CountryWorldMapData _data;
    [SerializeField] private CountryGovernmentPanel _government;
    [SerializeField] private CountryPersonnelPanel _personnel;
    [SerializeField] private CountryExpeditionPanel _expeditions;
    [SerializeField] private CountrySettingsPanel _settings;
    [SerializeField] private GameObject _window, _formation, _alert;
    [SerializeField] private CanvasGroup _shell;
    [SerializeField] private CountryFormationView _view;
    [SerializeField] private RectTransform _raidMembers;
    [SerializeField] private TextMeshProUGUI _summary, _saveLabel, _raidTitle, _raidBody, _raidSummary;
    [SerializeField] private Button _back, _save, _edit, _fight, _personnelBack;
    [SerializeField] private Graphic _saveFrame;
    [SerializeField] private CountryRosterConfirm _confirmation;
    [SerializeField] private GameObject _raidEmptyMessage;
    private readonly System.Collections.Generic.List<(Image Icon, TextMeshProUGUI Name)> _raidTokens = new();
    private CountryWeaponSheet _weapons;
    private CountryMemberSheet _picker;
    private CountryRoster _roster;
    private CountryDefenseState _state;
    private DateManager _date;
    private CountryExpeditionDraft _draft;
    private InputAction _escape;
    private GameObject _returnFocus;
    private bool _cameraInput, _comparisonInput, _showingResult;
    private string _autoNotice;
    private float _autoNoticeUntil;
    private RectTransform _footer, _footerBackground, _footerTitle;
    public bool IsOpen => _window.activeSelf;

    private void Awake()
    {
        _back.onClick.AddListener(Back); _save.onClick.AddListener(Save);
        _edit.onClick.AddListener(EditRaid);
        _fight.onClick.AddListener(Fight);
        _personnelBack.onClick.AddListener(() => { Close(); _personnel.OpenSoldiers(); });
        _view.AddRequested += () => _picker.Open(_draft.Members, -1, SelectionReason);
        _view.PrimaryRequested += soldier => _picker.Open(_draft.Members, soldier, SelectionReason);
        _view.SecondaryRequested += soldier => { _draft.Toggle(soldier); Changed(); };
        _view.WeaponRequested += soldier => _weapons.Open(soldier);
        _view.AutoRequested += () =>
        {
            int changed = CountryCombatPower.AutoEquip(_roster, _draft.Members);
            UiSoundPlayer.Play(UiSoundKind.Equip);
            _autoNotice = changed > 0 ? $"おまかせ装備：{changed}人の装備を更新" : "装備はすでに最適です";
            _autoNoticeUntil = Time.unscaledTime + 2.5f;
            Refresh();
        };
        if (_alert != null)
        {
            CountryPopIn.Attach(_alert, _alert.transform.Find("Card") as RectTransform,
                _alert.transform.Find("Dim")?.GetComponent<Graphic>(), addTrim: false);
        }
        _view.Warning = soldier => !_roster.IsUsableWeapon(_roster.EquippedWeapon(soldier)) || !_roster.CanDeploy(soldier);
        _view.Status = soldier => _roster.CanDeploy(soldier) ? _view.Warning(soldier) ? "武器なし" : "" : SelectionReason(soldier);
        _escape = new InputAction("Close defense", InputActionType.Button, "<Keyboard>/escape");
        _escape.performed += _ =>
        {
            if (_showingResult) Close();
            else if (_confirmation.IsOpen) _confirmation.Close();
            else if (_weapons.IsOpen) _weapons.Close(); else if (_picker.IsOpen) _picker.Close();
            else Back();
        };
    }

    private void Start()
    {
        _date = DateManager.Instance;
        if (_date == null || PlayDataManager.Instance == null) { enabled = false; return; }
        _state = PlayDataManager.Instance.GetOrCreateDefense(_data, _view.Data, CountryDate.From(_date));
        _roster = PlayDataManager.Instance.Roster;
        _view.Initialize(_roster);
        _view.CanAdd = true;
        _view.SetActions("⇄ 入れ替え", "外す");
        _weapons = new CountryWeaponSheet(_view, _window.transform);
        _weapons.Equip += (soldier, weapon) => _roster.TryEquip(soldier, weapon);
        _picker = new CountryMemberSheet(_view, _window.transform);
        _picker.Chosen += Choose;
        _roster.Changed += Refresh;
        _footer = (RectTransform)_back.transform.parent;
        _footer.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Theme.PageBarHeight);
        var header = _personnelBack.transform.parent;
        _footerTitle = (RectTransform)header.Find("Title");
        _footerTitle.SetParent(_footer, false);
        var personnel = (RectTransform)_personnelBack.transform;
        personnel.SetParent(_footer, false);
        Theme.PlacePageItem((RectTransform)_save.transform, 1, -Theme.PageBarInset, 280);
        Theme.PlacePageItem(personnel, 1, -Theme.PageBarInset - 292, 220);
        Theme.NormalizeFooterButton(_back.transform, 0f);
        Theme.NormalizeFooterButton(_save.transform);
        Theme.NormalizeFooterButton(_personnelBack.transform);
        CountryShine.Attach((RectTransform)_save.transform);
        _saveLabel.fontSize = 32;
        _footerTitle.gameObject.SetActive(false);
        header.gameObject.SetActive(false);
        var background = new GameObject("FooterBackground", typeof(RectTransform), typeof(Image));
        _footerBackground = (RectTransform)background.transform;
        _footerBackground.SetParent(_formation.transform, false); _footerBackground.SetAsFirstSibling();
        var footerImage = _footer.GetComponent<Image>();
        var backgroundImage = background.GetComponent<Image>();
        backgroundImage.raycastTarget = false;
        Theme.StyleFooter(_footerBackground, _back);
        CountrySafeArea.FitBottomBand(_footerBackground, _footer, _footer.rect.height);
        footerImage.enabled = false;
        _summary.rectTransform.anchorMin = new Vector2(.30f, 0);
        _summary.rectTransform.anchorMax = new Vector2(.68f, 1);
        _summary.rectTransform.offsetMin = new Vector2(0, 6);
        _summary.rectTransform.offsetMax = new Vector2(0, -6);
        _summary.alignment = TextAlignmentOptions.Center;
        _summary.fontSize = 24;
        _summary.color = Theme.Muted;
        var main = (RectTransform)_formation.transform.Find("Main");
        main.offsetMin = new Vector2(main.offsetMin.x, CountryGovernmentTheme.PageBarHeight + 16);
        main.offsetMax = new Vector2(main.offsetMax.x, -24);
        _state.RaidStarted += OpenRaid;
        _state.RaidDefeated += ShowDefeat;
        if (_state.Pending != null) OpenRaid();
    }

    public void Open() => Show(true);
    private void OpenRaid() => Show(false);
    private void Show(bool formation)
    {
        if (_state == null || !isActiveAndEnabled) return;
        if (!IsOpen)
        {
            _expeditions.Close(); _settings.Close(); _personnel.Close(); _government.Close(); _government.FacilityPopup?.Close();
            _date.Pause();
            _returnFocus = EventSystem.current?.currentSelectedGameObject;
            _cameraInput = _government.CameraControls != null && _government.CameraControls.InputEnabled;
            _comparisonInput = _government.Comparison != null && _government.Comparison.InputEnabled;
            if (_government.CameraControls != null) _government.CameraControls.InputEnabled = false;
            if (_government.Comparison != null) _government.Comparison.InputEnabled = false;
            _draft = new CountryExpeditionDraft(_roster); _draft.Load(_state.Members, _state.Weapons);
            _window.SetActive(true); _escape.Enable();
            var canvas = _window.GetComponent<Canvas>(); canvas.overrideSorting = true; canvas.sortingOrder = 70;
        }
        _formation.SetActive(formation); _alert.SetActive(!formation);
        if (!formation) UiSoundPlayer.Play(UiSoundKind.Alert);
        Refresh();
        if (formation) EventSystem.current?.SetSelectedGameObject(null); else _edit.Select();
    }

    private void EditRaid() => Show(true);
    private void Choose(int replace, int soldier)
    {
        if (PlayDataManager.Instance.Battle != null || !_roster.CanDeploy(soldier)) return;
        if (replace >= 0) _draft.Replace(replace, soldier);
        else if (!_draft.Contains(soldier)) _draft.Toggle(soldier);
        _view.Select(soldier);
        Changed();
    }

    private void Changed()
    {
        if (_state.Pending != null) _state.TryRegister(_draft.Members, _draft.Weapons(), out _);
        Refresh();
    }

    private string SelectionReason(int soldier)
    {
        if (_roster.CanDeploy(soldier)) return "";
        var state = _roster.Soldiers[soldier];
        if (state.CP == 0) return "復活待ち";
        if (state.Expedition != null) return "遠征中";
        return "訓練中";
    }

    private void Refresh()
    {
        if (!IsOpen || _draft == null) return;
        bool raid = _state.Pending != null;
        _view.Show(_draft.Members, _data.DefensePercent(PlayDataManager.Instance.NationalPower));
        _personnelBack.gameObject.SetActive(!raid);
        float backWidth = raid ? 260 : Theme.PageBarBackWidth;
        Theme.PlacePageItem((RectTransform)_back.transform, 0, 0, backWidth, Theme.PageBarBackY, Theme.PageBarBackHeight);
        _back.GetComponentInChildren<TextMeshProUGUI>().text = raid ? "‹ 襲撃へ戻る" : Theme.CountryReturnText;
        Theme.PlacePageItem((RectTransform)_save.transform, 1, -Theme.PageBarInset, raid ? 304 : 280);
        _saveLabel.text = raid ? "この編成で防衛" : "登録する";
        bool valid = _state.Validate(_draft.Members, _draft.Weapons(), out string reason);
        bool canFight = valid && _draft.Members.Count > 0;
        _save.interactable = raid ? canFight : valid;
        Theme.Colors(_save, _save.interactable ? Theme.Accent : Theme.DisabledFace);
        _saveFrame.color = _save.interactable ? Theme.Accent : Theme.Border;
        _saveLabel.color = _save.interactable ? Theme.Ink : CountryGovernmentTheme.DisabledText;
        _saveLabel.fontStyle = FontStyles.Bold;
        _summary.text = !valid ? reason
            : Time.unscaledTime < _autoNoticeUntil && !string.IsNullOrEmpty(_autoNotice) ? _autoNotice
            : raid ? "変更は自動登録" : "登録した編成は次の防衛戦で使う";
        _fight.interactable = canFight;
        if (!raid) return;
        _raidTitle.text = $"{_data.Regions[_state.Pending.Region].Name}に襲撃";
        _raidBody.text = $"{_state.Pending.Date}　領内に敵部隊が侵入\n防衛メンバーを確認し、迎撃せよ";
        _raidSummary.text = valid ? "" : reason;
        while (_raidTokens.Count < _draft.Members.Count) _raidTokens.Add(RaidToken());
        for (int i = 0; i < _raidTokens.Count; i++)
        {
            bool present = i < _draft.Members.Count;
            _raidTokens[i].Icon.transform.parent.parent.parent.gameObject.SetActive(present);
            if (!present) continue;
            var soldier = _roster.Data.Soldiers[_draft.Members[i]];
            _raidTokens[i].Icon.sprite = soldier.Icon; _raidTokens[i].Name.text = soldier.Name;
        }
        _raidEmptyMessage.SetActive(_draft.Members.Count == 0);
    }

    private (Image, TextMeshProUGUI) RaidToken()
    {
        var kit = _view.UiKit;
        var token = CountryUiKit.Node("Defender", _raidMembers);
        token.gameObject.AddComponent<LayoutElement>().preferredWidth = 176;
        var icon = kit.Portrait(token, "Portrait", 88, out var ring);
        ring.color = Theme.Accent;
        CountryUiKit.Place((RectTransform)icon.transform.parent.parent, new Vector2(.5f, 1), new Vector2(0, -4), new Vector2(88, 88));
        var name = kit.Label(token, "Name", 28, Theme.Ink, TextAlignmentOptions.Center, true);
        CountryUiKit.Place(name.rectTransform, new Vector2(.5f, 0), new Vector2(0, 0), new Vector2(176, 36));
        return (icon, name);
    }

    private void Save()
    {
        if (_state.Pending != null) { Fight(); return; }
        if (!_state.Validate(_draft.Members, _draft.Weapons(), out _)) { Refresh(); return; }
        string body = $"この編成を次回の防衛メンバーとして登録する。\n\n{MemberSummary()}";
        string warnings = BattleWarnings();
        if (warnings.Length > 0) body += "\n\n" + warnings;
        _confirmation.Show("防衛メンバーを登録", body, "登録する", Register);
        void Register()
        {
            if (_state.TryRegister(_draft.Members, _draft.Weapons(), out _)) Close(); else Refresh();
        }
    }

    private string MemberSummary() => string.Join("\n", _draft.Members.Select(id =>
        $"{_roster.Data.Soldiers[id].Name}　{_roster.Weapon(_draft.Weapon(id)).Name}"));

    private string BattleWarnings() => string.Join("\n", _draft.Members
        .Select(id => _roster.BattleWarning(id, _draft.Weapon(id), _state.CPCost)).Where(text => text.Length > 0));

    private void Fight()
    {
        if (_state.Pending == null || !_state.Validate(_draft.Members, _draft.Weapons(), out _) || _draft.Members.Count == 0) { Refresh(); return; }
        string body = $"1人につきCP{_state.CPCost}・武器耐久1を消費する。\n\n" +
            MemberSummary() + "\n\nこの編成を次回の防衛メンバーにも登録する。";
        string warnings = BattleWarnings();
        if (warnings.Length > 0) body += "\n\n" + warnings;
        _confirmation.Show("防衛に出撃", body, "防衛する", () => {
            if (PlayDataManager.Instance.TryOpenDefenseBattle(_draft.Members, _draft.Weapons(), out string reason))
            {
                _shell.interactable = false;
                _escape.Disable();
            }
            else
                _confirmation.ShowDetails("防衛に出撃できなかった", reason);
        });
    }

    private void ShowDefeat(CountryRaid raid)
    {
        if (!isActiveAndEnabled) return;
        Show(false);
        ShowResult("防衛敗北", $"{_data.Regions[raid.Region].Name}への襲撃を防げなかった。\n出撃できる兵士と武器が揃っていない。");
    }

    private void ShowResult(string title, string body)
    {
        _showingResult = true;
        _alert.SetActive(false);
        _formation.SetActive(false);
        _confirmation.ShowReturnToCountry(title, body, Close);
    }

    private void Back()
    {
        if (_state.Pending != null) { Show(false); return; }
        Close();
    }

    public void Close()
    {
        _weapons?.Close(); _picker?.Close();
        if (!IsOpen) return;
        _showingResult = false;
        _confirmation.Close(); _window.SetActive(false); _escape?.Disable(); _draft = null;
        if (_government.CameraControls != null) _government.CameraControls.InputEnabled = _cameraInput;
        if (_government.Comparison != null) _government.Comparison.InputEnabled = _comparisonInput;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_returnFocus != null && _returnFocus.activeInHierarchy ? _returnFocus : null);
    }

    private void LateUpdate()
    {
        if (!string.IsNullOrEmpty(_autoNotice) && Time.unscaledTime >= _autoNoticeUntil)
        {
            _autoNotice = null;
            Refresh();
        }
        if (IsOpen && _formation.activeSelf && _footerBackground != null)
            CountrySafeArea.FitBottomBand(_footerBackground, _footer, _footer.rect.height);
    }

    private void OnEnable() { if (_state?.Pending != null) OpenRaid(); }
    private void OnDisable() => Close();
    private void OnDestroy()
    {
        _escape?.Dispose();
        if (_roster != null) _roster.Changed -= Refresh;
        if (_state == null) return;
        _state.RaidStarted -= OpenRaid;
        _state.RaidDefeated -= ShowDefeat;
    }
}
