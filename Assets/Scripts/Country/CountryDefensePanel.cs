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
    [SerializeField] private CountryRosterView _view;
    [SerializeField] private RectTransform _members, _raidMembers;
    [SerializeField] private CountryRosterRow _tokenPrefab;
    [SerializeField] private GameObject _emptySlotPrefab;
    [SerializeField] private TextMeshProUGUI _context, _count, _summary, _saveLabel, _raidTitle, _raidBody, _raidSummary;
    [SerializeField] private Button _back, _save, _equipment, _edit, _fight, _personnelBack;
    [SerializeField] private Graphic _saveFrame;
    [SerializeField] private CountryRosterConfirm _confirmation;
    private CountryRosterRow[] _tokens, _raidTokens;
    private GameObject _raidEmpty;
    [SerializeField] private GameObject _raidEmptyMessage;
    private GameObject[] _emptySlots;
    private CountryRoster _roster;
    private CountryDefenseState _state;
    private DateManager _date;
    private CountryExpeditionDraft _draft;
    private InputAction _escape;
    private GameObject _returnFocus;
    private bool _cameraInput, _comparisonInput, _showingResult;
    private int _equipmentSoldier = -1;
    private CountryEquipmentPopup _equipmentPopup;
    private RectTransform _footer, _footerBackground, _footerTitle;
    public bool IsOpen => _window.activeSelf;

    private void Awake()
    {
        _back.onClick.AddListener(Back); _save.onClick.AddListener(Save);
        _equipment.onClick.AddListener(ChooseEquipment); _edit.onClick.AddListener(EditRaid);
        _fight.onClick.AddListener(Fight);
        _personnelBack.onClick.AddListener(() => { Close(); _personnel.OpenSoldiers(); });
        _view.SelectionChanged += Refresh; _view.ActionRequested += Choose;
        _escape = new InputAction("Close defense", InputActionType.Button, "<Keyboard>/escape");
        _escape.performed += _ =>
        {
            if (_showingResult) Close();
            else if (_confirmation.IsOpen) _confirmation.Close();
            else Back();
        };
    }

    private void Start()
    {
        _date = DateManager.Instance;
        if (_date == null || PlayDataManager.Instance == null) { enabled = false; return; }
        _state = PlayDataManager.Instance.GetOrCreateDefense(_data, _view.Data, CountryDate.From(_date));
        _roster = PlayDataManager.Instance.Roster;
        _view.SetMemberSelection(id => _draft != null && _draft.Contains(id), SelectionReason, "防衛メンバー");
        _view.Initialize(_roster);
        _view.PlaceMemberControls(_equipment);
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
        if (_footerTitle.TryGetComponent<TextMeshProUGUI>(out var titleTmp))
        {
            titleTmp.fontSize = 30;
            titleTmp.fontStyle = FontStyles.Bold;
            titleTmp.color = Theme.Text;
            titleTmp.alignment = TextAlignmentOptions.MidlineLeft;
        }
        Theme.AddFooterTitleAccent(_footerTitle, 44f);
        header.gameObject.SetActive(false);
        var background = new GameObject("FooterBackground", typeof(RectTransform), typeof(Image));
        _footerBackground = (RectTransform)background.transform;
        _footerBackground.SetParent(_formation.transform, false); _footerBackground.SetAsFirstSibling();
        var footerImage = _footer.GetComponent<Image>();
        var backgroundImage = background.GetComponent<Image>();
        backgroundImage.color = Theme.Panel; backgroundImage.raycastTarget = false;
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
        _equipmentPopup = new CountryEquipmentPopup(_view, _equipment, _shell, _window.transform, ChooseEquipment);
        _tokens = new CountryRosterRow[_roster.Soldiers.Count];
        _emptySlots = new GameObject[_tokens.Length];
        for (int i = 0; i < _tokens.Length; i++)
        {
            int id = i;
            _tokens[i] = Instantiate(_tokenPrefab, _members); _tokens[i].name = $"Defender{i + 1:00}";
            _tokens[i].SetCaptionVisible(true); _tokens[i].Bind(() => _view.SelectSoldier(id));
            _tokens[i].gameObject.SetActive(false);
        }
        for (int i = 0; i < _emptySlots.Length; i++) _emptySlots[i] = Instantiate(_emptySlotPrefab, _members);
        _view.EnableMemberDrag((RectTransform)_members.parent);
        for (int i = 0; i < _tokens.Length; i++)
        {
            int id = i;
            _view.BindMemberClicks(_tokens[i], id, memberSlot: true);
            _tokens[i].EnableDrag(_view.ListViewport, () => { if (_draft != null && _draft.Contains(id) && _equipmentSoldier < 0) { _view.SelectSoldier(id); Choose(); } });
        }
        _raidTokens = new CountryRosterRow[_tokens.Length];
        for (int i = 0; i < _raidTokens.Length; i++)
        {
            var token = Instantiate(_tokenPrefab, _raidMembers);
            token.SetCaptionVisible(true); token.GetComponent<Button>().enabled = false;
            foreach (var graphic in token.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            token.gameObject.SetActive(false); _raidTokens[i] = token;
        }
        _raidEmpty = Instantiate(_emptySlotPrefab, _raidMembers);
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
        _equipmentSoldier = -1; _formation.SetActive(formation); _alert.SetActive(!formation);
        _view.ShowSoldiers(); Refresh();
        if (formation) _back.Select(); else _edit.Select();
    }

    private void EditRaid() => Show(true);
    private void ChooseEquipment()
    {
        if (_equipmentSoldier >= 0)
        {
            _view.SelectSoldier(_equipmentSoldier); _equipmentSoldier = -1; _equipmentPopup.Close(); _view.ShowSoldiers(); Refresh(); return;
        }
        if (_roster.Soldiers[_view.SelectedSoldier].Expedition != null) return;
        _equipmentSoldier = _view.SelectedSoldier; _equipmentPopup.Open(); _view.ShowWeapons(); Refresh();
    }

    private void Choose()
    {
        if (PlayDataManager.Instance.Battle != null) return;
        if (_equipmentSoldier >= 0)
        {
            int weapon = _view.SelectedWeapon;
            if (!_roster.IsUsableWeapon(weapon)) return;
            int owner = _roster.WeaponOwner(weapon);
            if (owner >= 0 && _roster.Soldiers[owner].Expedition != null) return;
            if (_roster.TryEquip(_equipmentSoldier, weapon)) ChooseEquipment(); else Refresh();
        }
        else
        {
            int soldier = _view.SelectedSoldier;
            if (!_draft.Contains(soldier) && !_roster.CanDeploy(soldier)) return;
            _draft.Toggle(soldier);
        }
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
        _context.text = _equipmentSoldier >= 0 ? $"{_roster.Data.Soldiers[_equipmentSoldier].Name}の武器を選ぶ"
            : raid ? $"{_data.Regions[_state.Pending.Region].Name}の防衛編成" : "防衛メンバーの登録";
        _count.text = $"防衛メンバー　{_draft.Members.Count} / 26人";
        _personnelBack.gameObject.SetActive(!raid);
        float backWidth = raid ? 260 : Theme.PageBarBackWidth;
        Theme.PlacePageItem((RectTransform)_back.transform, 0, 0, backWidth, Theme.PageBarBackY, Theme.PageBarBackHeight);
        Theme.PlacePageItem(_footerTitle, 0, backWidth + 24, 240, Theme.PageBarBackY, Theme.PageBarBackHeight);
        _back.GetComponentInChildren<TextMeshProUGUI>().text = raid ? "‹ 襲撃へ戻る" : Theme.CountryReturnText;
        _saveLabel.text = raid ? "この編成で防衛" : "登録する";
        for (int i = 0; i < _tokens.Length; i++)
        {
            bool selected = _draft.Contains(i); _tokens[i].gameObject.SetActive(selected);
            if (!selected) continue;
            int weapon = _draft.Weapon(i);
            _tokens[i].Refresh(_roster.Data.Soldiers[i].Name, _roster.Data.Soldiers[i].Icon,
                weapon < 0 ? "武器を選ぶ" : _roster.Weapon(weapon).Name, _view.SelectedSoldier == i, !_roster.CanDeploy(i) || weapon < 0);
        }
        for (int i = 0; i < _emptySlots.Length; i++) _emptySlots[i].SetActive(i < _tokens.Length - _draft.Members.Count);
        _view.PreviewEquipment(_draft, "防衛メンバー");
        _view.PreviewWeapon(_equipmentSoldier, _view.SelectedWeapon);
        _equipment.GetComponentInChildren<TextMeshProUGUI>().text = _equipmentSoldier >= 0 ? "‹ 兵士に戻る" : "武器を変更";
        _equipment.interactable = _equipmentSoldier >= 0 || _roster.Soldiers[_view.SelectedSoldier].Expedition == null;
        if (_equipmentSoldier >= 0)
        {
            int owner = _roster.WeaponOwner(_view.SelectedWeapon);
            bool available = _roster.IsUsableWeapon(_view.SelectedWeapon) && (owner < 0 || _roster.Soldiers[owner].Expedition == null);
            _view.SetAction("この武器を装備", available, available ? "選択すると装備を変更する" : "帰還まで持ち出し中");
        }
        else
        {
            int soldier = _view.SelectedSoldier; bool selected = _draft.Contains(soldier), available = _roster.CanDeploy(soldier);
            _view.SetAction(selected ? "メンバーから外す" : "防衛メンバーに加える", selected || available,
                available ? "兵士と武器を組み合わせて登録する" : "遠征中・訓練中・復活待ちは参加できない", chooseMember: true);
        }
        bool valid = _state.Validate(_draft.Members, _draft.Weapons(), out string reason);
        bool canFight = valid && _draft.Members.Count > 0;
        _save.interactable = raid ? canFight : valid;
        Theme.Colors(_save, _save.interactable ? Theme.Accent : Theme.DisabledFace);
        _saveFrame.color = _save.interactable ? Theme.Accent : Theme.Border;
        _saveLabel.color = _save.interactable ? Theme.Ink : CountryGovernmentTheme.DisabledText;
        _saveLabel.fontStyle = FontStyles.Bold;
        _summary.text = !valid ? reason : raid ? "変更は自動登録" : "登録した編成は次の防衛戦で使う";
        _fight.interactable = canFight;
        if (!raid) return;
        _raidTitle.text = $"{_data.Regions[_state.Pending.Region].Name}に襲撃";
        _raidBody.text = $"{_state.Pending.Date}　領内に敵部隊が侵入\n防衛メンバーを確認し、迎撃せよ";
        _raidSummary.text = valid ? "" : reason;
        for (int i = 0; i < _raidTokens.Length; i++)
        {
            bool present = i < _draft.Members.Count; var token = _raidTokens[i];
            token.gameObject.SetActive(present);
            if (!present) continue;
            var soldier = _roster.Data.Soldiers[_draft.Members[i]];
            token.Refresh(soldier.Name, soldier.Icon, soldier.Name, false);
            token.transform.Find("State").GetComponent<TextMeshProUGUI>().color = new Color32(52, 38, 34, 255);
        }
        _raidEmpty.SetActive(_draft.Members.Count == 0);
        _raidEmptyMessage.SetActive(_draft.Members.Count == 0);
    }

    private void Save()
    {
        if (_state.Pending != null) { Fight(); return; }
        if (!_state.Validate(_draft.Members, _draft.Weapons(), out _)) { Refresh(); return; }
        string warnings = BattleWarnings();
        if (warnings.Length == 0) Register();
        else _confirmation.Show("防衛メンバーを登録", warnings, "登録する", Register);
        void Register()
        {
            if (_state.TryRegister(_draft.Members, _draft.Weapons(), out _)) Close(); else Refresh();
        }
    }

    private string BattleWarnings() => string.Join("\n", _draft.Members
        .Select(id => _roster.BattleWarning(id, _draft.Weapon(id), _state.CPCost)).Where(text => text.Length > 0));

    private void Fight()
    {
        if (_state.Pending == null || !_state.Validate(_draft.Members, _draft.Weapons(), out _) || _draft.Members.Count == 0) { Refresh(); return; }
        string members = string.Join("\n", _draft.Members.Select(id =>
            $"{_roster.Data.Soldiers[id].Name}　{_roster.Weapon(_draft.Weapon(id)).Name}"));
        string body = $"1人につきCP{_state.CPCost}・武器耐久1を消費する。\n\n" +
            members + "\n\nこの編成を次回の防衛メンバーにも登録する。";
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
        var notices = _roster.TakeBattleNotices();
        if (notices.Count > 0) body += "\n\n" + string.Join("\n", notices);
        _showingResult = true;
        _alert.SetActive(false);
        _formation.SetActive(false);
        _confirmation.ShowReturnToCountry(title, body, Close);
    }

    private void Back()
    {
        if (_equipmentSoldier >= 0) { ChooseEquipment(); return; }
        if (_state.Pending != null) { Show(false); return; }
        Close();
    }

    public void Close()
    {
        _equipmentPopup?.Close();
        if (!IsOpen) return;
        _showingResult = false;
        _confirmation.Close(); _window.SetActive(false); _escape?.Disable(); _view.PreviewEquipment(null); _draft = null;
        if (_government.CameraControls != null) _government.CameraControls.InputEnabled = _cameraInput;
        if (_government.Comparison != null) _government.Comparison.InputEnabled = _comparisonInput;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_returnFocus != null && _returnFocus.activeInHierarchy ? _returnFocus : null);
    }

    private void LateUpdate()
    {
        if (IsOpen && _formation.activeSelf && _footerBackground != null)
            CountrySafeArea.FitBottomBand(_footerBackground, _footer, _footer.rect.height);
    }

    private void OnEnable() { if (_state?.Pending != null) OpenRaid(); }
    private void OnDisable() => Close();
    private void OnDestroy()
    {
        _escape?.Dispose();
        if (_state == null) return;
        _state.RaidStarted -= OpenRaid;
        _state.RaidDefeated -= ShowDefeat;
    }
}
