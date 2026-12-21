using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Kit = CountryUiKit;
using Theme = CountryGovernmentTheme;

public sealed class CountryPersonnelPanel : MonoBehaviour
{
    [SerializeField] private GameObject _window;
    [SerializeField] private CountryGovernmentPanel _government;
    [SerializeField] private CountryExpeditionPanel _expeditions;
    [SerializeField] private CountryDefensePanel _defense;
    [SerializeField] private UnityEngine.UI.Button _defenseTab;
    [SerializeField] private CountryFormationView _view;
    [SerializeField] private CountryRosterConfirm _confirmation;
    [SerializeField] private CanvasGroup _shell;
    [SerializeField] private RectTransform _headerBackground;
    [SerializeField] private UnityEngine.UI.Button _back;
    [SerializeField] private TextMeshProUGUI _context, _backLabel, _dataState;
    private CountryRoster _roster;
    private DateManager _date;
    private InputAction _cancel;
    private GameObject _returnFocus;
    private bool _cameraInput, _comparisonInput;
    private CountryWeaponSheet _weapons;
    private bool _noticeOpen, _noticeCamera, _noticeComparison;
    public bool IsOpen => _window.activeSelf;
    private static readonly string[] FilterNames = { "全員", "出撃できる", "遠征中", "訓練", "復活待ち" };
    private UnityEngine.UI.Image[] _filters;
    private TextMeshProUGUI[] _filterLabels;
    private UnityEngine.UI.Image[] _filterLines;
    private int _filter;
    private void Awake()
    {
        _back.onClick.AddListener(Close);
        _defenseTab.onClick.AddListener(() => _defense.Open());
        _view.WeaponRequested += soldier => _weapons.Open(soldier);
        _view.Badge = Badge;
        _cancel = new InputAction("Close soldiers", InputActionType.Button, "<Keyboard>/escape");
        _cancel.performed += _ => { if (_confirmation.IsOpen) _confirmation.Close(); else if (_weapons.IsOpen) _weapons.Close(); else Close(); };
    }
    private void Start()
    {
        _date = DateManager.Instance;
        if (_date == null || PlayDataManager.Instance == null) { enabled = false; return; }
        _roster = PlayDataManager.Instance.GetOrCreateRoster(_view.Data, CountryDate.From(_date));
        _view.Initialize(_roster);
        _view.SetActions(null, null);
        _view.ShowTop(false);
        _view.Ledger = true;
        _view.Situation = Situation;
        _roster.Changed += RosterChanged;
        _weapons = new CountryWeaponSheet(_view, _window.transform);
        _weapons.Equip += (soldier, weapon) => _roster.TryEquip(soldier, weapon);
        _confirmation.transform.SetParent(transform, false);
        _confirmation.Closed += RestoreNoticeControls;
        var footer = (RectTransform)_back.transform.parent;
        footer.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Theme.PageBarHeight);
        var header = (RectTransform)_context.transform.parent;
        header.SetParent(footer, false);
        header.anchorMin = Vector2.zero; header.anchorMax = Vector2.one;
        header.offsetMin = header.offsetMax = Vector2.zero;
        Theme.StyleFooter(_headerBackground, _back);
        _context.gameObject.SetActive(false);
        Theme.PlacePageItem((RectTransform)_back.transform, 0, 0, Theme.PageBarBackWidth, Theme.PageBarBackY, Theme.PageBarBackHeight);
        Theme.PlacePageItem((RectTransform)_defenseTab.transform, 1, -Theme.PageBarInset, Theme.PageBarActionWidth);
        Theme.NormalizeFooterButton(_back.transform, 0f);
        Theme.NormalizeFooterButton(_defenseTab.transform, 0f);
        Theme.Colors(_defenseTab, Color.white);
        if (_defenseTab.transform.Find("Label") is Transform defLabel && defLabel.TryGetComponent<TextMeshProUGUI>(out var defTmp))
        {
            defTmp.color = Theme.Text;
            defTmp.fontStyle = FontStyles.Bold;
        }
        _backLabel.text = Theme.CountryReturnText;
        var main = (RectTransform)_view.transform.parent;
        main.offsetMin = new Vector2(main.offsetMin.x, Theme.PageBarHeight + 16);
        main.offsetMax = new Vector2(main.offsetMax.x, -24);
        _dataState.gameObject.SetActive(false);
        BuildFilters();
    }
    private void ShowQueuedSaveNotice()
    {
        var game = PlayDataManager.Instance;
        if (game == null || game.Battle != null || game.Defense?.Pending != null ||
            PlaytestSceneNavigation.IsLoading || _noticeOpen || IsOpen || _government.IsOpen) return;
        string message = game.TakeCountrySaveNotice();
        if (message != null)
        {
            _date.Pause();
            ShowNotice("進行の保存", message);
        }
    }

    private void ShowNotice(string title, string body)
    {
        _noticeOpen = true;
        var camera = _government.CameraControls;
        var comparison = _government.Comparison;
        _noticeCamera = camera != null && camera.InputEnabled;
        _noticeComparison = comparison != null && comparison.InputEnabled;
        if (camera != null) camera.InputEnabled = false;
        if (comparison != null) comparison.InputEnabled = false;
        _confirmation.ShowDetails(title, body);
        _cancel.Enable();
    }

    private void RestoreNoticeControls()
    {
        if (!_noticeOpen) return;
        _noticeOpen = false;
        if (_government.CameraControls != null) _government.CameraControls.InputEnabled = _noticeCamera;
        if (_government.Comparison != null) _government.Comparison.InputEnabled = _noticeComparison;
        if (!IsOpen) _cancel.Disable();
    }

    private void RosterChanged() { if (IsOpen) ShowMembers(); }

    private void OnDestroy()
    {
        if (_roster != null) _roster.Changed -= RosterChanged;
        _cancel?.Dispose();
    }

    public void OpenSoldiers()
    {
        if (_roster == null) return;
        if (!IsOpen)
        {
            _defense?.Close();
            _expeditions?.Close();
            _government.Close(); _government.FacilityPopup?.Close(); _date.Pause();
            _returnFocus = EventSystem.current?.currentSelectedGameObject;
            _cameraInput = _government.CameraControls != null && _government.CameraControls.InputEnabled;
            _comparisonInput = _government.Comparison != null && _government.Comparison.InputEnabled;
            if (_government.CameraControls != null) _government.CameraControls.InputEnabled = false;
            if (_government.Comparison != null) _government.Comparison.InputEnabled = false;
            _window.SetActive(true); _cancel.Enable();
            var canvas = _window.GetComponent<Canvas>(); canvas.overrideSorting = true; canvas.sortingOrder = 50;
        }
        ShowMembers();
        EventSystem.current?.SetSelectedGameObject(null);
    }
    private void BuildFilters()
    {
        var kit = _view.UiKit;
        var strip = Theme.FooterStrip(kit, _back.transform.parent, "Filters");
        var items = Kit.Fill(Kit.Node("Items", strip), 8, 0, 8, 0);
        var layout = items.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        layout.spacing = 4;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = true;
        _filters = new UnityEngine.UI.Image[FilterNames.Length];
        _filterLabels = new TextMeshProUGUI[FilterNames.Length];
        _filterLines = new UnityEngine.UI.Image[FilterNames.Length];
        for (int i = 0; i < _filters.Length; i++)
        {
            int filter = i;
            var button = kit.Button(items, "Filter" + i, Color.clear, 24);
            button.onClick.AddListener(() => { _filter = filter; ShowMembers(); });
            _filters[i] = (UnityEngine.UI.Image)button.targetGraphic;
            var label = kit.Caption(button, "", 28, Theme.Text);
            label.enableAutoSizing = true; label.fontSizeMin = 20; label.fontSizeMax = 28;
            label.overflowMode = TextOverflowModes.Ellipsis;
            _filterLabels[i] = label;
            var line = kit.Box(button.transform, "Selected", Theme.Accent, 0);
            line.rectTransform.anchorMin = Vector2.zero; line.rectTransform.anchorMax = new Vector2(1, 0);
            line.rectTransform.offsetMin = new Vector2(16, 2); line.rectTransform.offsetMax = new Vector2(-16, 6);
            _filterLines[i] = line;
        }
    }

    private bool Matches(int soldier, int filter)
    {
        var state = _roster.Soldiers[soldier];
        return filter switch {
            1 => _roster.CanDeploy(soldier),
            2 => state.Expedition != null,
            3 => state.Training != null,
            4 => state.CP == 0,
            _ => true
        };
    }

    private void ShowMembers()
    {
        var all = Enumerable.Range(0, _roster.Soldiers.Count).ToArray();
        for (int i = 0; i < _filters.Length; i++)
        {
            int count = all.Count(id => Matches(id, i));
            bool selected = i == _filter;
            _filterLabels[i].text = $"{FilterNames[i]} <size=122%>{count}</size>";
            _filterLabels[i].color = selected ? Theme.AccentText : count > 0 ? Theme.Text : Kit.Faint;
            _filters[i].color = selected ? new Color(1, 1, 1, .1f) : Color.clear;
            _filterLines[i].enabled = selected;
        }
        _view.Show(all.Where(id => Matches(id, _filter)).ToArray());
    }

    private (string, Color, Color) Badge(int soldier)
    {
        var state = _roster.Soldiers[soldier];
        if (state.CP == 0) return (state.RevivalDue is { } revival ? $"復活 {revival.Month}/{revival.Day}" : "復活待ち", Kit.Loss, Theme.Ink);
        if (state.Expedition != null) return ($"遠征中 〜{state.Expedition.Return.Month}/{state.Expedition.Return.Day}", Theme.Accent, Theme.Ink);
        if (state.Training == null) return ("出撃できる", Color.clear, Kit.Gain);
        return (_roster.IsTraining(soldier) ? $"訓練中 〜{state.Training.Due.Month}/{state.Training.Due.Day}"
            : $"予約 {state.Training.Start.Month}/{state.Training.Start.Day}〜", Kit.Ally, Theme.Ink);
    }

    private string Situation(int soldier)
    {
        var state = _roster.Soldiers[soldier];
        string school = state.Training == null ? "" : $"{_view.Data.Schools[state.Training.School].Name} Lv.{state.Training.Level}";
        string Tint(Color color, string text) => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";
        if (state.CP == 0) return Tint(Kit.Loss, "復活待ち") + (state.RevivalDue is { } revival ? $"　{revival}に復活" : "");
        if (state.Expedition is { } trip)
            return Tint(Theme.AccentText, "遠征中") + $"　{_expeditions.State?.Data.Regions[trip.Target].Name}　{trip.Return}に帰還";
        if (state.Training != null && _roster.IsTraining(soldier)) return Tint(Theme.AccentText, "訓練中") + $"　{school}　{state.Training.Due}に完了";
        string ready = Tint(Kit.Gain, "出撃できる");
        return state.Training == null ? ready : ready + $"　{school}　{state.Training.Start}から訓練";
    }
    public void Close()
    {
        if (!IsOpen) return;
        _confirmation.Close(); _weapons?.Close();
        _window.SetActive(false); _cancel?.Disable();
        if (_government.CameraControls != null) _government.CameraControls.InputEnabled = _cameraInput;
        if (_government.Comparison != null) _government.Comparison.InputEnabled = _comparisonInput;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_returnFocus != null && _returnFocus.activeInHierarchy ? _returnFocus : null);
    }
    private void LateUpdate()
    {
        if (IsOpen)
            CountrySafeArea.FitBottomBand(_headerBackground, (RectTransform)_shell.transform, Theme.PageBarHeight);
        else ShowQueuedSaveNotice();
    }
    private void OnDisable() => Close();
}
