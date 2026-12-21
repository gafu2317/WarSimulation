using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Theme = CountryGovernmentTheme;

public sealed class CountryGovernmentPanel : MonoBehaviour
{
    private const float FooterHeight = Theme.PageBarHeight + Theme.PageBarNoticeHeight;
    private static readonly string[] PageNames = { "報告", "予算", "建設", "育成" };
    public enum Page { Income, Budget, Construction, Training }
    [SerializeField] private CountryGovernmentData _data;
    [SerializeField] private GameObject _window;
    [SerializeField] private GameObject[] _pages;
    [SerializeField] private UnityEngine.UI.Button[] _tabs;
    [SerializeField] private TextMeshProUGUI _dateText, _treasuryText, _status;
    [SerializeField] private UnityEngine.UI.Button _backButton, _confirmButton;
    [SerializeField] private TextMeshProUGUI _confirmLabel;
    [SerializeField] private UnityEngine.UI.Button _constructionCommand;
    [SerializeField] private TextMeshProUGUI _constructionCommandLabel;
    [SerializeField] private UnityEngine.UI.Button _budgetCommand, _trainingCommand;
    [SerializeField] private TextMeshProUGUI _budgetCommandLabel, _trainingCommandLabel;
    [SerializeField] private UnityEngine.UI.Graphic _confirmFrame;
    [SerializeField] private Sprite[] _resourceIcons;
    [SerializeField] private Texture2D _reportPaper;
    [SerializeField] private CountryWorldMapData _world;
    [SerializeField] private CountryRosterConfirm _details;
    [SerializeField] private UnityEngine.UI.Image _confirmIcon;
    [SerializeField] private Sprite[] _confirmIcons;
    [SerializeField] private Sprite _lockIcon;
    [SerializeField] private Sprite _reportSeal;
    [SerializeField] private UnityEngine.UI.Button _upgradeButton, _newButton;
    [SerializeField] private CountryFacilitySymbol _constructionSymbol;
    [SerializeField] private CountryTrainingView _training;
    [SerializeField] private CanvasGroup _shell;
    [SerializeField] private CountryCameraController _cameraControls;
    [SerializeField] private CountryComparisonView _comparison;
    [SerializeField] private CountryFacilityPopup _facilityPopup;
    [SerializeField] private CountryExpeditionPanel _expeditions;
    [SerializeField] private CountryDefensePanel _defense;
    private CountryGovernmentDraft _draft;
    private CountryReportView _report;
    private CountryBudgetView _budget;
    private CountryConstructionView _construction;
    private DateManager _date;
    private PlayDataManager _resources;
    private InputAction _cancel;
    private GameObject _returnFocus;
    private Page _page;
    private bool _monthlyFlow;
    private UnityEngine.UI.Button _nextPage;
    private RectTransform _headerBackground;
    private string _feedback = "";
    private bool _feedbackError;
    private int _building;
    private bool _upgrade = true, _cameraInput, _comparisonInput;
    public bool IsOpen => _window.activeSelf;
    public CountryGovernmentDraft Draft => _draft;
    public CountryCameraController CameraControls => _cameraControls;
    public CountryComparisonView Comparison => _comparison;
    public CountryFacilityPopup FacilityPopup => _facilityPopup;
    private CountryDate PlanningStart => CountryDate.From(_date).PlanningStart;
    private CountryDate FundingStart => _resources.HasAppliedFunding(PlanningStart) ? PlanningStart.AddMonths(1) : PlanningStart;
    private CountryDate ResourceStart => _page == Page.Budget ? FundingStart : PlanningStart;
    private string MonthLabel(CountryDate start) => start.MonthIndex == _date.ElapsedMonths ? "今月" : "来月";

    private void Awake()
    {
        for (int i = 0; i < _tabs.Length; i++) { var page = (Page)i; _tabs[i].onClick.AddListener(() => Open(page)); }
        _backButton.onClick.AddListener(PreviousPage);
        _confirmButton.onClick.AddListener(() =>
        {
            if (_page == Page.Construction) ToggleConstruction();
            else if (_page == Page.Training) _training.ConfirmStart();
        });
        if (_constructionCommand != null) _constructionCommand.onClick.AddListener(ToggleConstruction);
        if (_trainingCommand != null) _trainingCommand.onClick.AddListener(_training.ConfirmStart);
        if (_budgetCommand != null) _budgetCommand.onClick.AddListener(NextPage);
        _upgradeButton.onClick.AddListener(() => SetConstructionMode(true));
        _newButton.onClick.AddListener(() => SetConstructionMode(false));
        _cancel = new InputAction("Close government", InputActionType.Button, "<Keyboard>/escape");
        _cancel.performed += _ => { if (_details.IsOpen) _details.Close(); else if (_training.ConfirmationOpen) _training.CloseConfirmation(); else Close(); };
        _training.Changed += Refresh;
    }

    private void Start()
    {
        _date = DateManager.Instance;
        _resources = PlayDataManager.Instance;
        if (_date == null || _resources == null)
        {
            Debug.LogError("CountryGovernmentPanel requires DateManager and PlayDataManager.", this);
            enabled = false;
            return;
        }
        _draft = _resources.GetOrCreateGovernmentDraft(_data);
        SetupPages();
        CreateRows();
        _training.Initialize(_resources.GetOrCreateRoster(_training.Data, CountryDate.From(_date)), (RectTransform)_backButton.transform.parent);
        Subscribe();
    }
    private void OnEnable()
    {
        if (_date == null || _resources == null) return;
        _draft = _resources.GetOrCreateGovernmentDraft(_data);
        Subscribe();
    }
    private void Subscribe()
    {
        _date.OnMonthChanged += MonthChanged;
        _resources.OnResourcesChanged += ResourcesChanged;
        _resources.OnGovernmentChanged += ResourcesChanged;
        ResourcesChanged();
    }

    private void CreateRows()
    {
        var coin = _tabs[0].transform.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite;
        var purse = _treasuryText.transform.parent.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite;
        _budget = _pages[(int)Page.Budget].AddComponent<CountryBudgetView>();
        var kit = new CountryUiKit(_status.font, _training.View.Rounded);
        var footer = (RectTransform)_backButton.transform.parent;
        _budget.Build(kit, _data, footer, coin, _lockIcon, purse, _constructionSymbol.IconOf,
            (id, value) => { _draft.SetFunding(id, value); Feedback(""); Refresh(); }, () => SetTreasury(!_draft.UseTreasury),
            ShowBudgetFacilityDetails);
        _report = _pages[(int)Page.Income].AddComponent<CountryReportView>();
        _report.Build(kit, _reportPaper, _resourceIcons, _reportSeal);
        var hammer = _constructionCommand.transform.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite;
        _construction = _pages[(int)Page.Construction].AddComponent<CountryConstructionView>();
        _construction.Build(kit, _data, footer, _constructionSymbol.IconOf, _resourceIcons, hammer, id => { _building = id; Feedback(""); Refresh(); },
            id => { _upgrade = _draft.Level(id) > 0; _building = id; Feedback(""); Refresh(); });
        var modes = (RectTransform)_upgradeButton.transform.parent;
        modes.SetParent(_construction.ModeSlot, false);
        CountryUiKit.Fill(modes);
        modes.GetComponent<UnityEngine.UI.Graphic>().enabled = false;
        Place(_upgradeButton.transform, 0, .5f, 4);
        Place(_newButton.transform, .5f, 1, 4);
    }

    private void MonthChanged(int month) => OpenMonthlyReport();
    internal void OpenMonthlyReport() { _monthlyFlow = true; Open(Page.Income); }
    private void ResourcesChanged()
    {
        UpdateForecast(ResourceStart);
        if (IsOpen) Refresh();
    }

    private void UpdateForecast(CountryDate start)
    {
        var receipt = _resources.LastIncomeReceipt;
        int startMonth = start.MonthIndex;
        bool hasReceipt = receipt.Recorded && receipt.MonthIndex == startMonth - 1;
        bool projectIncome = startMonth > _date.ElapsedMonths && !hasReceipt;
        var income = hasReceipt ? (receipt.Tax, receipt.Wood, receipt.Ore) : _resources.EstimateMonthlyIncome();
        _draft.UpdateResources(Forecast(_resources.Treasury, income.Tax), income.Tax,
            Forecast(_resources.Wood, income.Wood), Forecast(_resources.Ore, income.Ore),
            reserveFunding: FundingStart.CompareTo(start) == 0, reserveConstruction: PlanningStart.CompareTo(start) == 0);

        int Forecast(int balance, int gain) => projectIncome ? (int)Math.Min((long)balance + gain, int.MaxValue) : balance;
    }

    public void OpenIncome() => OpenDirect(Page.Income);
    public void OpenBudget() => OpenDirect(Page.Budget);
    public void OpenConstruction() => OpenDirect(Page.Construction);
    public void OpenTraining() => OpenDirect(Page.Training);
    private void OpenDirect(Page page) { _monthlyFlow = false; Open(page); }
    public void Open(Page page)
    {
        if (_date == null || _resources == null) return;
        _expeditions?.Close();
        _defense?.Close();
        _date.Pause();
        if (!IsOpen)
        {
            _draft = _resources.GetOrCreateGovernmentDraft(_data).Copy();
            _draft.SetUseTreasury(false);
            _facilityPopup?.Close();
            _returnFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            _cameraInput = _cameraControls != null && _cameraControls.InputEnabled;
            _comparisonInput = _comparison != null && _comparison.InputEnabled;
            if (_cameraControls != null) _cameraControls.InputEnabled = false;
            if (_comparison != null) _comparison.InputEnabled = false;
            _window.SetActive(true);
            _cancel.Enable();
        }
        _details.Close();
        _page = page;
        Feedback("");
        ResourcesChanged();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    public void Close()
    {
        if (!IsOpen) return;
        _details.Close();
        _training.CloseConfirmation();
        _monthlyFlow = false;
        _window.SetActive(false);
        _cancel?.Disable();
        if (_cameraControls != null) _cameraControls.InputEnabled = _cameraInput;
        if (_comparison != null) _comparison.InputEnabled = _comparisonInput;
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(_returnFocus != null && _returnFocus.activeInHierarchy ? _returnFocus : null);
    }

    private void SetupPages()
    {
        var footer = (RectTransform)_backButton.transform.parent;
        footer.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, FooterHeight);
        footer.GetComponent<UnityEngine.UI.Graphic>().enabled = false;
        if (footer.Find("Edge") is Transform edge) edge.gameObject.SetActive(false);
        var main = (RectTransform)_pages[0].transform.parent;
        main.offsetMin = new Vector2(main.offsetMin.x, FooterHeight + 16);
        main.offsetMax = new Vector2(main.offsetMax.x, -16);
        foreach (string path in new[] { "Construction/Content/Workboard" })
        {
            var board = (RectTransform)main.Find(path);
            if (board == null) continue;
            board.offsetMin = new Vector2(0, board.offsetMin.y);
            board.offsetMax = new Vector2(0, board.offsetMax.y);
        }

        var navigation = (RectTransform)_tabs[0].transform.parent;
        navigation.gameObject.SetActive(false);
        var header = (RectTransform)navigation.parent;
        header.SetParent(footer, false);
        header.anchorMin = Vector2.zero; header.anchorMax = Vector2.one;
        header.offsetMin = header.offsetMax = Vector2.zero;
        header.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().enabled = false;

        _dateText.gameObject.SetActive(false);
        SetupPageHeader(main, header);

        _nextPage = Instantiate(_backButton, footer);
        _nextPage.name = "NextPage";
        _nextPage.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
        _nextPage.onClick.AddListener(NextPage);
        Theme.PlacePageItem((RectTransform)_backButton.transform, 0, 0, Theme.PageBarBackWidth, Theme.PageBarBackY, Theme.PageBarBackHeight);
        Theme.NormalizeFooterButton(_backButton.transform, 0f);
        Theme.NormalizeFooterButton(_nextPage.transform);
        Theme.Colors(_nextPage, new Color32(133, 190, 179, 255));
        foreach (var button in new[] { _confirmButton, _budgetCommand, _constructionCommand, _trainingCommand })
        {
            if (button == null) continue;
            Theme.PlacePageItem((RectTransform)button.transform, 1, -Theme.PageBarInset, Theme.PageBarActionWidth);
            Theme.NormalizeFooterButton(button.transform);
            CenterCommandArt(button.transform.Find("Icon"), Theme.PageBarButtonHeight);
        }
        CenterCommandArt(_constructionCommand?.transform.Find("Surface/LeftBrace"), 84);
        CenterCommandArt(_constructionCommand?.transform.Find("Surface/RightBrace"), 84);
        CenterCommandArt(_trainingCommand?.transform.Find("Surface/Staff"), Theme.PageBarButtonHeight);
        CenterCommandArt(_budgetCommand?.transform.Find("Surface/Seal"), 60);
        if (_budgetCommand != null)
        {
            if (_budgetCommand.transform.Find("Icon") is Transform budgetIcon) budgetIcon.gameObject.SetActive(false);
            if (_budgetCommandLabel != null)
            {
                _budgetCommandLabel.rectTransform.offsetMin = new Vector2(68, 8);
                _budgetCommandLabel.rectTransform.offsetMax = new Vector2(-68, -8);
            }
        }
        _status.alignment = TextAlignmentOptions.MidlineRight;
        _status.fontSize = 30;
        _status.textWrappingMode = TextWrappingModes.NoWrap;
        _status.overflowMode = TextOverflowModes.Ellipsis;
        _status.raycastTarget = false;
    }

    private static void CenterCommandArt(Transform part, float maxHeight)
    {
        if (part is not RectTransform rect) return;
        float height = Mathf.Min(rect.rect.height, maxHeight);
        rect.anchorMin = new Vector2(rect.anchorMin.x, .5f);
        rect.anchorMax = new Vector2(rect.anchorMax.x, .5f);
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
        rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, (rect.pivot.y - .5f) * height);
    }

    private void SetupPageHeader(RectTransform main, RectTransform header)
    {
        var headerImage = header.GetComponent<UnityEngine.UI.Image>();
        var background = new GameObject("HeaderBackground", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
        _headerBackground = (RectTransform)background.transform;
        _headerBackground.SetParent(_window.transform, false); _headerBackground.SetAsFirstSibling();
        var backgroundImage = background.GetComponent<UnityEngine.UI.Image>();
        backgroundImage.raycastTarget = false;
        Theme.StyleFooter(_headerBackground, _backButton);
        headerImage.enabled = false;
        UpdateHeaderBackground();

        _treasuryText.transform.parent.gameObject.SetActive(false);

        var selection = (RectTransform)_training.transform.Find("Selection"); selection.offsetMax = new Vector2(selection.offsetMax.x, 0);
    }

    private void LateUpdate()
    {
        if (_headerBackground != null && IsOpen) UpdateHeaderBackground();
    }

    private void UpdateHeaderBackground()
    {
        CountrySafeArea.FitBottomBand(_headerBackground, (RectTransform)_shell.transform, Theme.PageBarHeight);
    }

    private static void Place(Transform child, float left, float right, float inset = 0)
    {
        var rect = (RectTransform)child;
        rect.anchorMin = new Vector2(left, 0); rect.anchorMax = new Vector2(right, 1);
        rect.offsetMin = new Vector2(inset, 0); rect.offsetMax = new Vector2(-inset, 0);
    }

    private void UpdatePageControls()
    {
        bool report = _page == Page.Income;
        bool budget = _page == Page.Budget;
        bool usePaper = !_monthlyFlow && budget && _budgetCommand != null;
        bool directConfirm = !_monthlyFlow && budget;
        _nextPage.gameObject.SetActive((_monthlyFlow || directConfirm) && !usePaper);
        _backButton.gameObject.SetActive(true);
        _backButton.GetComponentInChildren<TextMeshProUGUI>(true).text = !_monthlyFlow || report ? Theme.CountryReturnText : $"‹ {PageNames[(int)_page - 1]}へ";
        _nextPage.GetComponentInChildren<TextMeshProUGUI>().text = directConfirm ? "決定" : _page == Page.Training ? "完了" : $"{PageNames[(int)_page + 1]}へ ›";
        float nextInset = Theme.PageBarInset;
        float nextWidth = !_monthlyFlow && (report || budget) ? Theme.PageBarActionWidth : Theme.PageBarBackWidth;
        Theme.PlacePageItem((RectTransform)_nextPage.transform, 1, -nextInset, nextWidth);
        var command = _page == Page.Construction ? _constructionCommand ?? _confirmButton :
            _page == Page.Training ? _trainingCommand ?? _confirmButton : null;
        float commandInset = Theme.PageBarInset + (_monthlyFlow ? nextWidth + 12 : 0);
        if (command != null) Theme.PlacePageItem((RectTransform)command.transform, 1, -commandInset, Theme.PageBarActionWidth);
        float stripRight = command != null ? commandInset + Theme.PageBarActionWidth + 40 : Theme.StripRight;
        foreach (var strip in new[] { _construction.Plan, _training.Footer })
            strip.offsetMax = new Vector2(-stripRight, strip.offsetMax.y);
        Theme.PlacePageItem(_status.rectTransform, 1, -Theme.PageBarInset, 900, Theme.PageBarHeight + Theme.PageBarNoticeHeight / 2 + 4, Theme.PageBarNoticeHeight + 18);
        if (_budgetCommand != null)
        {
            _budgetCommand.gameObject.SetActive(usePaper);
            if (usePaper) _budgetCommandLabel.text = _monthlyFlow ? "建設へ ›" : "決定";
        }
    }
    private void PreviousPage()
    {
        if (!_monthlyFlow || _page == Page.Income) { Close(); return; }
        Open((Page)((int)_page - 1));
    }
    private void NextPage()
    {
        if (!_monthlyFlow || _page == Page.Training) { Complete(); return; }
        Open((Page)((int)_page + 1));
    }

    private void ToggleConstruction()
    {
        if (_building < 0) return;
        Feedback("");
        int building = _building;
        bool upgrade = _upgrade;
        bool ordered = _draft.IsOrdered(building);
        if (!ordered && !_draft.CanConstruct(building, upgrade)) return;
        var facility = _data.Facilities[building];
        if (ordered)
        {
            string kind = _draft.Level(building) > 0 ? $"Lv.{_draft.Level(building) + 1}への強化" : "新築";
            _details.Show($"{facility.Name}の計画を外す", $"{facility.Name}（{kind}）の建設計画を取り消す。", "計画を外す",
                () => ApplyConstruction(building, upgrade, true));
            return;
        }
        var cost = _draft.Cost(building, upgrade);
        int level = _draft.Level(building);
        var finish = PlanningStart.AddMonths(Math.Max(1, cost.Months));
        string state = (upgrade ? $"Lv.{level} → Lv.{level + 1}" : "新築 → Lv.1") + $"　{finish}完成";
        string costs = $"費用　金 {CountryResourceDisplay.Format(cost.Money)}　木材 {CountryResourceDisplay.Format(cost.Wood)}　鉱石 {CountryResourceDisplay.Format(cost.Ore)}　工期 {cost.Months}か月";
        string note = _monthlyFlow ? "月初政務の完了で着工する。" : "確定するとすぐ計画を保存する。";
        string verb = upgrade ? "強化を計画" : "新築を計画";
        _details.Show($"{facility.Name}の{(upgrade ? "強化" : "新築")}を計画", $"{state}\n{costs}\n\n{note}", verb,
            () => ApplyConstruction(building, upgrade, false));
    }

    private void ApplyConstruction(int building, bool upgrade, bool remove)
    {
        if (remove) _draft.RemoveConstruction(building);
        else _draft.PlanConstruction(building, upgrade);
        if (!_monthlyFlow)
        {
            _resources.ConfirmGovernment(_draft, CountryDate.From(_date), FundingStart, false, true);
            _draft.ClearConstruction();
        }
        Refresh();
    }

    private void Complete()
    {
        bool funding = _monthlyFlow || _page == Page.Budget;
        bool construction = _monthlyFlow || _page == Page.Construction;
        if (funding)
        {
            UpdateForecast(FundingStart);
            bool canFund = _draft.CanConfirmFunding;
            UpdateForecast(ResourceStart);
            if (!canFund) { Feedback("配分に必要な資金が不足している", true); return; }
        }
        if ((_monthlyFlow || _page == Page.Training) && !_training.ValidateDrafts(out string reason)) { Feedback(reason, true); return; }
        if (_monthlyFlow)
        {
            _details.Show("今月の政務を完了", BuildMonthlySummary(), "完了する", () => ApplyComplete(funding, construction));
            return;
        }
        _details.Show($"{MonthLabel(FundingStart)} {FundingStart.Month}月の予算を確定", BuildBudgetSummary(), "決定する",
            () => ApplyComplete(funding, construction));
    }

    private void ApplyComplete(bool funding, bool construction)
    {
        if ((_monthlyFlow || _page == Page.Training) && !_training.CommitDrafts(out string reason)) { Feedback(reason, true); return; }
        _resources.ConfirmGovernment(_draft, CountryDate.From(_date), FundingStart, funding, construction);
        Close();
    }

    private string BuildBudgetSummary()
    {
        var receipt = _resources.LastIncomeReceipt;
        string taxLabel = _monthlyFlow && _date.CurrentDay == 1 && receipt.Recorded ? "税収" : "税収見込";
        var lines = new List<string> {
            $"{taxLabel}　{CountryResourceDisplay.Format(_draft.Tax)}",
            $"施設へ配分　−{CountryResourceDisplay.Format(_draft.FundingTotal)}",
            _draft.TreasuryUsed > 0
                ? $"国庫から補填　−{CountryResourceDisplay.Format(_draft.TreasuryUsed)}"
                : $"国庫へ　+{CountryResourceDisplay.Format(_draft.RemainingTax)}",
            $"国庫　{CountryResourceDisplay.Format(_draft.TreasuryBefore)} → {CountryResourceDisplay.Format(_draft.TreasuryForecast)}",
            ""
        };
        for (int i = 0; i < _data.Facilities.Length; i++)
            if (_draft.Level(i) > 0)
                lines.Add($"{_data.Facilities[i].Name}　{CountryResourceDisplay.Format(_draft.Funding(i))}");
        return string.Join("\n", lines);
    }

    private string BuildMonthlySummary()
    {
        var lines = new List<string> {
            $"{MonthLabel(FundingStart)} {FundingStart.Month}月の予算配分　{CountryResourceDisplay.Format(_draft.FundingTotal)}",
            _draft.TreasuryUsed > 0
                ? $"国庫から補填　−{CountryResourceDisplay.Format(_draft.TreasuryUsed)}"
                : $"国庫へ　+{CountryResourceDisplay.Format(_draft.RemainingTax)}"
        };
        if (_draft.Orders.Count == 0) lines.Add("建設計画　なし");
        else
            foreach (var order in _draft.Orders)
            {
                string name = _data.Facilities[order.Key].Name;
                int level = _draft.Level(order.Key);
                var finish = PlanningStart.AddMonths(Math.Max(1, order.Value.Months));
                lines.Add($"建設計画　{name}（{(level > 0 ? $"Lv.{level} → Lv.{level + 1}" : "新築 → Lv.1")}・{finish}完成）");
            }
        string training = _training.DraftSummary();
        if (!string.IsNullOrEmpty(training)) lines.Add($"訓練の確定\n{training}");
        return string.Join("\n", lines);
    }

    private void SetTreasury(bool value)
    {
        if (!_draft.SetUseTreasury(value)) Feedback($"国庫を{CountryResourceDisplay.Format(_draft.TreasuryUsed)}使用中。税収内に戻すとOFFにできる", true);
        else Feedback("");
        Refresh();
    }

    private void SetConstructionMode(bool upgrade)
    {
        _upgrade = upgrade;
        _building = -1;
        Feedback("");
        Refresh();
        Canvas.ForceUpdateCanvases();
        _construction.Scroll.verticalNormalizedPosition = 1;
    }

    private void RefreshReport()
    {
        var today = CountryDate.From(_date);
        var state = _resources.GetOrCreateExpeditions(_world, _training.Data, today);
        var entries = CountryReportView.Entries(state, _resources.GovernmentReport, _date.ElapsedMonths,
            trip => () => _details.ShowDetails("遠征の帰還", CountryExpeditionRow.Details(state, trip, _resources.Roster, true)));
        _report.Refresh(today, _resources.LastIncomeReceipt, _resources.Treasury, _resources.Wood, _resources.Ore, entries);
    }

    private void Refresh()
    {
        if (_resources == null) return;
        for (int i = 0; i < _pages.Length; i++)
        {
            _pages[i].SetActive(i == (int)_page);
        }
        UpdatePageControls();
        var receipt = _resources.LastIncomeReceipt;
        if (_page == Page.Income) RefreshReport();
        if (_page == Page.Budget)
            _budget.Refresh(_draft, $"{MonthLabel(FundingStart)} {FundingStart.Month}月の予算", _monthlyFlow && _date.CurrentDay == 1 && receipt.Recorded ? "税収" : "税収見込");
        RefreshConstruction();
        _training.Refresh();
        bool ordered = _building >= 0 && _draft.IsOrdered(_building);
        bool canConstruct = _building >= 0 && _draft.CanConstruct(_building, _upgrade);
        string construction = ordered ? "計画を外す" : _upgrade ? "強化を計画" : "新築を計画";
        string training = _date.CurrentDay == 1 ? "訓練を開始" : "訓練を予約";
        if (_constructionCommand != null)
            ShowCommand(_constructionCommand, _constructionCommandLabel, _page == Page.Construction, ordered || canConstruct, construction);
        if (_trainingCommand != null)
            ShowCommand(_trainingCommand, _trainingCommandLabel, _page == Page.Training, _training.CanStart, training);
        bool fallback = (_page == Page.Construction && _constructionCommand == null) || (_page == Page.Training && _trainingCommand == null);
        ShowCommand(_confirmButton, _confirmLabel, fallback,
            _page == Page.Construction ? ordered || canConstruct : _training.CanStart,
            _page == Page.Construction ? construction : training);
        if (fallback)
        {
            _confirmFrame.color = Theme.Border;
            _confirmIcon.gameObject.SetActive(_page != Page.Budget);
            if (_page != Page.Budget) _confirmIcon.sprite = _confirmIcons[(int)_page];
        }

        string notice = _feedback;
        bool error = _feedbackError;
        if (string.IsNullOrEmpty(notice))
        {
            if (_page == Page.Budget && !_draft.CanConfirmFunding)
            {
                notice = "配分に必要な資金が不足している";
                error = true;
            }
        }
        SetNotice(notice, error);
    }

    private static void ShowCommand(UnityEngine.UI.Button button, TextMeshProUGUI label, bool visible, bool available, string text)
    {
        button.interactable = available;
        label.text = text;
        button.gameObject.SetActive(visible);
    }

    private void RefreshConstruction()
    {
        if (_building < 0 || !_draft.IsCandidate(_building, _upgrade))
        {
            _building = -1;
            for (int i = 0; i < _data.Facilities.Length; i++) if (_draft.IsCandidate(i, _upgrade)) { _building = i; break; }
        }
        SetSelected(_upgradeButton, _upgrade); SetSelected(_newButton, !_upgrade);
        var facility = _building < 0 ? null : _data.Facilities[_building];
        int months = _building < 0 ? 0 : _draft.Cost(_building, _upgrade).Months;
        _construction.Refresh(_draft, _data, $"{MonthLabel(PlanningStart)} {PlanningStart.Month}月の建設", _upgrade, _building,
            PlanningStart.AddMonths(months).Month, facility == null ? null : ConstructionChanges(facility), facility?.Role);
    }

    private CountryConstructionView.Change[] ConstructionChanges(CountryGovernmentFacility facility)
    {
        if (!_upgrade) return null;
        int level = _draft.Level(_building);
        if (facility.Name == CountryGovernmentData.SpiritSchool)
            return new[] { Change("全員の最大CP", $"+{CountryGovernmentData.SpiritCPBonus(level)}", $"+{CountryGovernmentData.SpiritCPBonus(level + 1)}") };
        if (!facility.TrainingSchool) return null;
        return new[] {
            Change("訓練定員", $"{Mathf.Min(7, level + 2)}人", $"{Mathf.Min(7, level + 3)}人"),
            Change("習得できる学校Lv", $"{level}", $"{Mathf.Min(5, level + 1)}")
        };

        static CountryConstructionView.Change Change(string label, string before, string after) => new() { Label = label, Before = before, After = after };
    }

    private void ShowBudgetFacilityDetails(int id)
    {
        var facility = _data.Facilities[id];
        int level = _draft.Level(id);
        int amount = _draft.Funding(id);
        var lines = new List<string>();
        if (!string.IsNullOrEmpty(facility.Role)) lines.Add(facility.Role);
        if (facility.Name == CountryGovernmentData.Blacksmith && _resources.Roster != null)
        {
            lines.Add(amount < facility.Minimum
                ? "配分不足・製作なし"
                : $"最高段階の出現率　{_resources.Roster.HighestTierChance(level, amount, facility.Minimum):P0}");
        }
        else if (facility.TrainingSchool)
        {
            lines.Add($"訓練定員　{Mathf.Min(7, level + 2)}人");
            lines.Add($"習得できる学校Lv　{level}");
        }
        else if (facility.Name == CountryGovernmentData.SpiritSchool)
        {
            lines.Add($"全員の最大CP　+{CountryGovernmentData.SpiritCPBonus(level)}");
        }
        if (lines.Count > 0) lines.Add("");
        lines.Add($"現在の配分　{CountryResourceDisplay.Format(amount)}（最低 {CountryResourceDisplay.Format(facility.Minimum)}）");
        if (amount > facility.Minimum)
            lines.Add($"最低額からの増額　+{CountryResourceDisplay.Format(amount - facility.Minimum)}");
        _details.ShowDetails($"{facility.Name}　Lv.{level}", string.Join("\n", lines));
    }

    private void Feedback(string message, bool error = false)
    {
        _feedback = message;
        _feedbackError = error;
        SetNotice(message, error);
    }

    private void SetNotice(string message, bool error)
    {
        if (!_status.gameObject.activeSelf && !string.IsNullOrEmpty(message)) _status.gameObject.SetActive(true);
        if (_status.text != message) _status.text = message;
        _status.color = error ? Theme.Error : Theme.Text;
    }
    private static void SetSelected(UnityEngine.UI.Button button, bool selected)
    {
        CountryGovernmentTheme.SelectTab(button, selected);
    }

    private void OnDisable()
    {
        if (_date != null) _date.OnMonthChanged -= MonthChanged;
        if (_resources != null)
        {
            _resources.OnResourcesChanged -= ResourcesChanged;
            _resources.OnGovernmentChanged -= ResourcesChanged;
        }
        Close();
    }
    private void OnDestroy() => _cancel?.Dispose();
}
