using NUnit.Framework;
using UnityEngine;

public sealed class CountryGovernmentDraftTests
{
    private CountryGovernmentData _data;
    private CountryGovernmentDraft _draft;

    [SetUp]
    public void SetUp()
    {
        _data = ScriptableObject.CreateInstance<CountryGovernmentData>();
        _data.Facilities = new[] {
            new CountryGovernmentFacility { Name = "戦士学校", InitialLevel = 1, TrainingSchool = true, Minimum = 100, Funding = 200,
                Upgrade = new CountryGovernmentCost { Money = 550, Wood = 100, Ore = 80, Months = 1 } },
            new CountryGovernmentFacility { Name = "教会", InitialLevel = 1, TrainingSchool = true, Minimum = 60, Funding = 100 },
            new CountryGovernmentFacility { Name = "精霊使役学校", InitialLevel = 1, Minimum = 90, Funding = 150 },
            new CountryGovernmentFacility { Name = "図書館", InitialLevel = 0, Minimum = 80,
                Construction = new CountryGovernmentCost { Money = 420, Wood = 120, Ore = 60, Months = 2 } }
        };
        _draft = new CountryGovernmentDraft(_data);
        _draft.UpdateResources(1700, 850, 1540, 970);
    }

    [TearDown] public void TearDown() => Object.DestroyImmediate(_data);

    [Test]
    public void FundingPercentagesUseTaxOrTaxAndTreasuryWithoutCountingReceivedTaxTwice()
    {
        Assert.That(_draft.FundingBasis, Is.EqualTo(850));
        Assert.That(_draft.SetUseTreasury(true), Is.True);
        Assert.That(_draft.FundingBasis, Is.EqualTo(1700));
        _draft.UpdateResources(850, 850, 1200, 800, taxIncluded: false);
        Assert.That(_draft.FundingBasis, Is.EqualTo(1700));
        _draft.UpdateResources(0, 850, 1200, 800, taxIncluded: false);
        Assert.That(_draft.FundingBasis, Is.EqualTo(850));
    }

    [Test]
    public void FundingAndConstructionPlansDoNotShrinkThePercentageBasis()
    {
        _draft.SetFunding(0, 300);
        Assert.That(_draft.FundingBasis, Is.EqualTo(850));
        _draft.SetUseTreasury(true);
        Assert.That(_draft.PlanConstruction(0, true), Is.True);
        Assert.That(_draft.FundingBasis, Is.EqualTo(1700));
        Assert.That(_draft.MaximumFunding(0), Is.LessThan(_draft.FundingBasis));
    }

    [Test]
    public void AMonthWithoutTaxHasAZeroBasisUnlessTreasuryIsEnabled()
    {
        _draft.UpdateResources(1000, 0, 1200, 800);
        Assert.That(_draft.FundingBasis, Is.Zero);
        _draft.SetUseTreasury(true);
        Assert.That(_draft.FundingBasis, Is.EqualTo(1000));
    }

    [Test]
    public void TheInitialUnreceivedTaxCanFundTheDraft()
    {
        _draft.UpdateResources(0, 850, 1200, 800, taxIncluded: false);
        Assert.That(_draft.CanConfirmFunding, Is.True);
        Assert.That(_draft.TreasuryForecast, Is.EqualTo(400));
        Assert.That(_draft.UseTreasury, Is.False);
        Assert.That(_draft.WoodForecast, Is.EqualTo(1200));
        Assert.That(_draft.OreForecast, Is.EqualTo(800));
    }

    [Test]
    public void FundingCanIncreaseAgainAfterBeingReducedToItsMinimum()
    {
        _draft.UpdateResources(0, 850, 1200, 800, taxIncluded: false);
        int maximum = _draft.MaximumFunding(0);
        _draft.SetFunding(0, 100);
        Assert.That(_draft.MaximumFunding(0), Is.EqualTo(maximum));
        _draft.SetFunding(0, 350);
        Assert.That(_draft.Funding(0), Is.EqualTo(350));
        Assert.That(_draft.MaximumFunding(0), Is.EqualTo(maximum));
        Assert.That(_draft.CanConfirmFunding, Is.True);
    }

    [Test]
    public void FundingUsesTheMinimumAsItsLowerBoundAndTaxAsItsDefaultCeiling()
    {
        _draft.SetFunding(0, -100);
        Assert.That(_draft.Funding(0), Is.EqualTo(100));
        _draft.SetFunding(0, int.MaxValue);
        Assert.That(_draft.FundingTotal, Is.EqualTo(850));
        Assert.That(_draft.UseTreasury, Is.False);
        Assert.That(_draft.RemainingTax, Is.Zero);
    }

    [Test]
    public void TreasuryIsNotCreditedAgainWhenPreviewingAlreadyReceivedTax()
    {
        Assert.That(_draft.FundingTotal, Is.EqualTo(450));
        Assert.That(_draft.TreasuryForecast, Is.EqualTo(1250));
        Assert.That(_draft.RemainingTax, Is.EqualTo(400));
    }

    [Test]
    public void TreasuryCannotBeSwitchedOffWhileTheDraftUsesIt()
    {
        Assert.That(_draft.SetUseTreasury(true), Is.True);
        _draft.SetFunding(0, 800);
        Assert.That(_draft.TreasuryUsed, Is.EqualTo(200));
        Assert.That(_draft.SetUseTreasury(false), Is.False);
        Assert.That(_draft.UseTreasury, Is.True);
        _draft.SetFunding(0, 200);
        Assert.That(_draft.SetUseTreasury(false), Is.True);
    }

    [Test]
    public void BuiltAndUnbuiltFacilitiesHaveDisjointConstructionCandidates()
    {
        for (int i = 0; i < _data.Facilities.Length; i++)
            Assert.That(_draft.IsCandidate(i, true), Is.Not.EqualTo(_draft.IsCandidate(i, false)));
        Assert.That(_draft.PlanConstruction(0, false), Is.False);
        Assert.That(_draft.PlanConstruction(3, true), Is.False);
    }

    [Test]
    public void TheSameTypeCannotBePlannedTwiceAndCannotBeUpgradedDuringConstruction()
    {
        Assert.That(_draft.PlanConstruction(3, false), Is.True);
        Assert.That(_draft.PlanConstruction(3, false), Is.False);
        Assert.That(_draft.PlanConstruction(3, true), Is.False);
        Assert.That(_draft.OrderCount, Is.EqualTo(1));
        Assert.That(_draft.TreasuryForecast, Is.EqualTo(830));
        Assert.That(_draft.WoodForecast, Is.EqualTo(1420));
        Assert.That(_draft.OreForecast, Is.EqualTo(910));
    }

    [Test]
    public void InsufficientResourcesCannotAddAnOrder()
    {
        _draft.UpdateResources(450, 850, 0, 970);
        Assert.That(_draft.PlanConstruction(0, true), Is.False);
        Assert.That(_draft.OrderCount, Is.Zero);
    }


    [Test]
    public void GovernmentSpendsAndCompletesEachConfirmedOrderExactlyOnce()
    {
        var go = new GameObject();
        try
        {
            var resources = go.AddComponent<PlayDataManager>();
            resources.SetResources(8500, 1000, 300, 150);
            var draft = resources.GetOrCreateGovernmentDraft(_data).Copy();
            draft.UpdateResources(1000, 850, 300, 150);
            Assert.That(draft.PlanConstruction(3, false), Is.True);
            var today = new CountryDate(0, 1, 2);
            var start = today.PlanningStart;
            resources.ConfirmGovernment(draft, today, start, true, true);
            Assert.That(resources.Treasury, Is.EqualTo(1000));
            Assert.That(resources.GetOrCreateGovernmentDraft(_data).IsCandidate(3, false), Is.False);

            resources.ProcessConstruction(start);
            resources.ProcessConstruction(start);
            resources.ApplyFunding(start);
            resources.ApplyFunding(start);
            Assert.That(resources.Treasury, Is.EqualTo(130));
            Assert.That(resources.Wood, Is.EqualTo(180));
            Assert.That(resources.Ore, Is.EqualTo(90));
            Assert.That(resources.FacilityLevel("図書館"), Is.Zero);
            resources.ProcessConstruction(start.AddMonths(1));
            Assert.That(resources.FacilityLevel("図書館"), Is.Zero);
            resources.ProcessConstruction(start.AddMonths(2));
            resources.ProcessConstruction(start.AddMonths(2));
            Assert.That(resources.FacilityLevel("図書館"), Is.EqualTo(1));
            Assert.That(resources.GovernmentReport.Count, Is.EqualTo(1));
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void GovernmentCancelsAnUnaffordableOrderWithoutPartialSpend()
    {
        var go = new GameObject();
        try
        {
            var resources = go.AddComponent<PlayDataManager>();
            var draft = resources.GetOrCreateGovernmentDraft(_data).Copy();
            draft.UpdateResources(1000, 850, 300, 150);
            Assert.That(draft.PlanConstruction(3, false), Is.True);
            var today = new CountryDate(0, 1, 2);
            var start = today.PlanningStart;
            resources.ConfirmGovernment(draft, today, start, false, true);
            resources.SetResources(8500, 1000, 300, 0);
            resources.ProcessConstruction(start);
            Assert.That(resources.Treasury, Is.EqualTo(1000));
            Assert.That(resources.Wood, Is.EqualTo(300));
            Assert.That(resources.FacilityLevel("図書館"), Is.Zero);
            Assert.That(resources.GetOrCreateGovernmentDraft(_data).IsCandidate(3, false), Is.True);
            Assert.That(resources.GovernmentReport.Count, Is.EqualTo(1));
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void SpiritSchoolCompletionIncreasesCPOnceAndKeepsRevivalOnItsScheduledDay()
    {
        var host = new GameObject();
        var data = ScriptableObject.CreateInstance<CountryRosterData>();
        try
        {
            data.Government = _data;
            data.Soldiers = new[] {
                new CountrySoldierDefinition { Id = "ready" },
                new CountrySoldierDefinition { Id = "reviving" }
            };
            var game = host.AddComponent<PlayDataManager>();
            var today = new CountryDate(0, 1, 1);
            var roster = game.GetOrCreateRoster(data, today);
            Assert.That(roster.TrySetCP(0, 60), Is.True);
            Assert.That(roster.TrySetCP(1, 0), Is.True);
            int spirit = _data.FindFacility(CountryGovernmentData.SpiritSchool);
            _data.Facilities[spirit].Upgrade = new CountryGovernmentCost { Money = 10, Months = 1 };
            game.SetResources(8500, 1000, 300, 150);

            var draft = game.GovernmentDraft.Copy();
            draft.UpdateResources(1000, 850, 300, 150);
            Assert.That(draft.PlanConstruction(spirit, true), Is.True);
            game.ConfirmGovernment(draft, today, today, false, true);
            Assert.That(roster.MaxCP(0), Is.EqualTo(100));
            var complete = today.AddMonths(1);
            game.ProcessConstruction(complete);
            game.ProcessConstruction(complete);
            Assert.That(roster.MaxCP(0), Is.EqualTo(110));
            Assert.That(roster.Soldiers[0].CP, Is.EqualTo(70));
            Assert.That(roster.Soldiers[1].CP, Is.Zero);
            Assert.That(roster.Soldiers[1].RevivalDue, Is.EqualTo(complete));

            roster.AdvanceTo(complete);
            Assert.That(roster.Soldiers[1].CP, Is.EqualTo(110));
            game.SaveFacilityLevelChange(FacilityType.SpiritSchool, 3);
            Assert.That(roster.MaxCP(0), Is.EqualTo(140));
            Assert.That(roster.Soldiers[0].CP, Is.EqualTo(100));
            Assert.That(roster.Soldiers[1].CP, Is.EqualTo(140));
        }
        finally
        {
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(data);
        }
    }

    [Test]
    public void BudgetShareShowsTreasuryIconOnRemainingAreaWithoutPercentageAndHidesCommandIcon()
    {
        RunBudgetViewTest((gov, budget, cam) =>
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var bar = (RectTransform)typeof(CountryBudgetView).GetField("_bar", flags).GetValue(budget);
            Assert.That(bar.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true), Is.Empty);

            var reserveZone = (RectTransform)typeof(CountryBudgetView).GetField("_reserveZone", flags).GetValue(budget);
            var reservePurse = (UnityEngine.UI.Image)typeof(CountryBudgetView).GetField("_reservePurse", flags).GetValue(budget);
            Assert.That(reserveZone.gameObject.activeSelf, Is.True);
            Assert.That(reserveZone.anchorMax.x, Is.EqualTo(1f).Within(.001f));
            Assert.That(reserveZone.anchorMin.x, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(reservePurse.enabled, Is.True);

            var budgetCommand = (UnityEngine.UI.Button)typeof(CountryGovernmentPanel).GetField("_budgetCommand", flags).GetValue(gov);
            if (budgetCommand != null)
            {
                var cmdIcon = budgetCommand.transform.Find("Icon");
                Assert.That(cmdIcon == null || !cmdIcon.gameObject.activeSelf, Is.True);
            }
        });
    }

    [Test]
    public void LockedBudgetSliderShowsCoinAndLockWithoutRedTint()
    {
        RunBudgetViewTest((gov, budget, cam) =>
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            PlayDataManager.Instance.SetResources(PlayDataManager.Instance.Population, 1000, 500, 500);
            typeof(CountryGovernmentPanel).GetMethod("ResourcesChanged", flags).Invoke(gov, null);
            var draft = gov.Draft;
            var data = (CountryGovernmentData)typeof(CountryGovernmentPanel).GetField("_data", flags).GetValue(gov);
            for (int i = 0; i < data.Facilities.Length; i++) draft.SetFunding(i, data.Facilities[i].Minimum);
            draft.SetFunding(0, draft.MaximumFunding(0));
            typeof(CountryGovernmentPanel).GetMethod("Refresh", flags).Invoke(gov, null);
            Canvas.ForceUpdateCanvases(); cam.Render();

            var rows = budget.GetComponentsInChildren<UnityEngine.UI.Slider>(true);
            Assert.That(rows.Length, Is.GreaterThan(1));
            Assert.That(rows[0].interactable, Is.True);
            Assert.That(rows[0].handleRect.Find("Lock").GetComponent<UnityEngine.UI.Image>().enabled, Is.False);

            UnityEngine.UI.Slider locked = null;
            foreach (var s in rows) if (!s.interactable) { locked = s; break; }
            Assert.That(locked, Is.Not.Null);
            Assert.That(locked.colors.disabledColor, Is.EqualTo(Color.white));
            var lockImage = locked.handleRect.Find("Lock").GetComponent<UnityEngine.UI.Image>();
            Assert.That(lockImage.sprite, Is.Not.Null);
            Assert.That(lockImage.enabled, Is.True);
        });
    }

    [Test]
    public void ConstructionRowsCanBeSelectedByClickingUnselectedRow()
    {
        RunGovernmentViewTest(gov => gov.OpenConstruction(), (gov, cam) =>
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var construction = (CountryConstructionView)typeof(CountryGovernmentPanel).GetField("_construction", flags).GetValue(gov);
            var raycaster = construction.GetComponentInParent<UnityEngine.UI.GraphicRaycaster>();
            var eventSystem = new GameObject("Construction test events", typeof(UnityEngine.EventSystems.EventSystem));
            try
            {
                void AssertClicksSecondRow()
                {
                    Canvas.ForceUpdateCanvases(); cam.Render();
                    var buttons = construction.Scroll.content.GetComponentsInChildren<UnityEngine.UI.Button>(false);
                    Assert.That(buttons.Length, Is.GreaterThan(1));
                    var second = buttons[1];
                    var secondFace = second.transform.Find("Face").GetComponent<UnityEngine.UI.Graphic>();
                    Assert.That(secondFace.enabled, Is.False);

                    var rect = (RectTransform)second.transform;
                    var worldCenter = rect.TransformPoint(rect.rect.center);
                    var pointer = new UnityEngine.EventSystems.PointerEventData(eventSystem.GetComponent<UnityEngine.EventSystems.EventSystem>())
                    {
                        position = RectTransformUtility.WorldToScreenPoint(cam, worldCenter)
                    };
                    var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                    raycaster.Raycast(pointer, hits);
                    Assert.That(hits.Count, Is.GreaterThan(0));
                    Assert.That(hits[0].gameObject.transform.IsChildOf(second.transform), Is.True);

                    UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(secondFace.enabled, Is.True);
                }

                AssertClicksSecondRow();
                var newButton = (UnityEngine.UI.Button)typeof(CountryGovernmentPanel).GetField("_newButton", flags).GetValue(gov);
                newButton.onClick.Invoke();
                AssertClicksSecondRow();
            }
            finally { Object.DestroyImmediate(eventSystem); }
        });
    }

    private static void RunBudgetViewTest(System.Action<CountryGovernmentPanel, CountryBudgetView, Camera> assert)
        => RunGovernmentViewTest(gov => gov.OpenBudget(), (gov, cam) =>
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var budget = (CountryBudgetView)typeof(CountryGovernmentPanel).GetField("_budget", flags).GetValue(gov);
            assert(gov, budget, cam);
        });

    private static void RunGovernmentViewTest(System.Action<CountryGovernmentPanel> open, System.Action<CountryGovernmentPanel, Camera> assert)
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var rt = RenderTexture.GetTemporary(2532, 1170, 24);
        var camGo = new GameObject("Budget test cam", typeof(Camera));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, scene);
        var cam = camGo.GetComponent<Camera>(); cam.scene = scene; cam.targetTexture = rt;
        var stateGo = new GameObject("Budget test state");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(stateGo, scene);
        var date = stateGo.AddComponent<DateManager>();
        var resources = stateGo.AddComponent<PlayDataManager>();
        var hud = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Country/UI/CountryHud.prefab"));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(hud, scene);
        var canvas = hud.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam;
        var gov = hud.GetComponentInChildren<CountryGovernmentPanel>(true);
        var prevDate = DateManager.Instance; var prevRes = PlayDataManager.Instance;
        try
        {
            typeof(ManagerBase<DateManager>).GetProperty("Instance").SetValue(null, date);
            typeof(ManagerBase<PlayDataManager>).GetProperty("Instance").SetValue(null, resources);
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var details = (CountryRosterConfirm)typeof(CountryGovernmentPanel).GetField("_details", flags).GetValue(gov);
            if (details != null) typeof(CountryRosterConfirm).GetMethod("Awake", flags).Invoke(details, null);
            typeof(CountryGovernmentPanel).GetMethod("Awake", flags).Invoke(gov, null);
            typeof(CountryGovernmentPanel).GetMethod("Start", flags).Invoke(gov, null);
            open(gov);
            Canvas.ForceUpdateCanvases(); cam.Render();

            assert(gov, cam);
        }
        finally
        {
            if (gov != null) gov.Close();
            typeof(ManagerBase<DateManager>).GetProperty("Instance").SetValue(null, prevDate);
            typeof(ManagerBase<PlayDataManager>).GetProperty("Instance").SetValue(null, prevRes);
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    [Test]
    public void MonthlyReportUsesWaxSealClassicFrameAndNonOverlappingDetailPrompt()
    {
        RunGovernmentViewTest(gov => gov.OpenIncome(), (gov, cam) =>
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            var report = (CountryReportView)typeof(CountryGovernmentPanel).GetField("_report", flags).GetValue(gov);
            var entries = new CountryReportView.Entry[] {
                new("遠征", Color.green, "白峰領の遠征から帰還", "勝利・領地を獲得　5人　2月5日に帰還", () => {}),
                new("鍛冶", Color.gray, "完成した武器", "剣Ⅱ、杖Ⅱ")
            };
            var receiptCtor = typeof(CountryIncomeReceipt).GetConstructors(flags)[0];
            var receipt = (CountryIncomeReceipt)receiptCtor.Invoke(new object[] { 1, 850, 170, 85 });
            report.Refresh(new CountryDate(0, 2, 1), receipt, 950, 470, 235, entries);
            Canvas.ForceUpdateCanvases(); cam.Render();

            var sheet = report.transform.Find("Sheet");
            Assert.That(sheet.Find("Fold"), Is.Null);
            Assert.That(sheet.GetComponentInChildren<CountryReportFrame>(true), Is.Not.Null);
            var wax = sheet.Find("Seal/Wax").GetComponent<UnityEngine.UI.Image>();
            Assert.That(wax.enabled, Is.True);
            Assert.That(wax.sprite, Is.Not.Null);

            var more = System.Linq.Enumerable.Single(report.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true),
                label => label.name == "More");
            Assert.That(more.text, Is.EqualTo("〔詳 細〕"));
            var scrollbar = (RectTransform)report.GetComponentInChildren<UnityEngine.UI.Scrollbar>(true).transform;
            Assert.That(more.rectTransform.offsetMax.x, Is.LessThan(-scrollbar.rect.width));
            Assert.That(sheet.Find("Date").GetComponent<TMPro.TextMeshProUGUI>().text, Does.StartWith("第1年"));
        });
    }

    [Test]
    public void NewFacilityCompletionInitializesFundingToAtLeastMinimum()
    {
        var go = new GameObject("NewFacilityTest");
        try
        {
            var game = go.AddComponent<PlayDataManager>();
            game.SetResources(8500, 2000, 300, 150);
            var draft = game.GetOrCreateGovernmentDraft(_data);
            int library = _data.FindFacility("図書館");
            Assert.That(draft.Funding(library), Is.Zero);
            draft.UpdateResources(2000, 850, 300, 150);
            Assert.That(draft.PlanConstruction(library, false), Is.True);

            var today = new CountryDate(0, 1, 2);
            var start = today.PlanningStart;
            game.ConfirmGovernment(draft, today, start, true, true);
            game.ProcessConstruction(start);
            game.ProcessConstruction(start.AddMonths(2));
            Assert.That(game.FacilityLevel("図書館"), Is.EqualTo(1));

            var updated = game.GetOrCreateGovernmentDraft(_data);
            Assert.That(updated.Funding(library), Is.EqualTo(_data.Facilities[library].Minimum));
            updated.UpdateResources(2000, 850, 300, 150);
            updated.SetFunding(library, 0);
            Assert.That(updated.Funding(library), Is.EqualTo(_data.Facilities[library].Minimum));
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void RestoreFundingEnforcesMinimumForAllBuiltFacilitiesIncludingBlacksmith()
    {
        var facilities = new CountryGovernmentFacility[_data.Facilities.Length + 1];
        System.Array.Copy(_data.Facilities, facilities, _data.Facilities.Length);
        int blacksmith = _data.Facilities.Length;
        facilities[blacksmith] = new CountryGovernmentFacility {
            Name = CountryGovernmentData.Blacksmith, InitialLevel = 1, Minimum = 70, Funding = 85
        };
        var data = ScriptableObject.CreateInstance<CountryGovernmentData>();
        data.Facilities = facilities;
        try
        {
            var draft = new CountryGovernmentDraft(data, _ => 1);
            draft.UpdateResources(2000, 850, 300, 150);
            var zeros = new int[facilities.Length];
            draft.RestoreFunding(zeros, false);
            Assert.That(draft.Funding(0), Is.EqualTo(facilities[0].Minimum));
            Assert.That(draft.Funding(3), Is.EqualTo(facilities[3].Minimum));
            Assert.That(draft.Funding(blacksmith), Is.EqualTo(70));
            draft.SetFunding(blacksmith, 0);
            Assert.That(draft.Funding(blacksmith), Is.EqualTo(70));
        }
        finally { Object.DestroyImmediate(data); }
    }

    [Test]
    public void DecisionActionsInGovernmentPanelRequireConfirmationModal()
    {
        RunGovernmentViewTest(gov =>
        {
            PlayDataManager.Instance.SetResources(8500, 2000, 500, 500);
            gov.OpenBudget();
        }, (gov, cam) =>
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            var details = (CountryRosterConfirm)typeof(CountryGovernmentPanel).GetField("_details", flags).GetValue(gov);
            var confirmBtn = (UnityEngine.UI.Button)typeof(CountryRosterConfirm).GetField("_confirm", flags).GetValue(details);
            var cancelBtn = (UnityEngine.UI.Button)typeof(CountryRosterConfirm).GetField("_cancel", flags).GetValue(details);
            var titleText = (TMPro.TextMeshProUGUI)typeof(CountryRosterConfirm).GetField("_title", flags).GetValue(details);

            var budgetCommand = (UnityEngine.UI.Button)typeof(CountryGovernmentPanel).GetField("_budgetCommand", flags).GetValue(gov);
            var nextPage = (UnityEngine.UI.Button)typeof(CountryGovernmentPanel).GetField("_nextPage", flags).GetValue(gov);
            var triggerBudget = budgetCommand != null && budgetCommand.gameObject.activeSelf ? budgetCommand : nextPage;
            triggerBudget.onClick.Invoke();
            Assert.That(details.IsOpen, Is.True);
            Assert.That(titleText.text, Does.Contain("予算を確定"));
            Assert.That(gov.IsOpen, Is.True);
            cancelBtn.onClick.Invoke();
            Assert.That(details.IsOpen, Is.False);
            Assert.That(gov.IsOpen, Is.True);
            triggerBudget.onClick.Invoke();
            confirmBtn.onClick.Invoke();
            Assert.That(details.IsOpen, Is.False);
            Assert.That(gov.IsOpen, Is.False);

            gov.OpenConstruction();
            var constructionCommand = (UnityEngine.UI.Button)typeof(CountryGovernmentPanel).GetField("_constructionCommand", flags).GetValue(gov);
            var confirmFallback = (UnityEngine.UI.Button)typeof(CountryGovernmentPanel).GetField("_confirmButton", flags).GetValue(gov);
            var triggerConstruction = constructionCommand != null && constructionCommand.gameObject.activeSelf ? constructionCommand : confirmFallback;
            int building = (int)typeof(CountryGovernmentPanel).GetField("_building", flags).GetValue(gov);
            Assert.That(gov.Draft.IsOrdered(building), Is.False);
            triggerConstruction.onClick.Invoke();
            Assert.That(details.IsOpen, Is.True);
            Assert.That(gov.Draft.IsOrdered(building), Is.False);
            cancelBtn.onClick.Invoke();
            Assert.That(details.IsOpen, Is.False);
            Assert.That(gov.Draft.IsCandidate(building, true), Is.True);
            triggerConstruction.onClick.Invoke();
            Assert.That(details.IsOpen, Is.True);
            confirmBtn.onClick.Invoke();
            Assert.That(gov.Draft.IsOrdered(building), Is.False);
            Assert.That(gov.Draft.IsCandidate(building, true), Is.False);
            gov.Close();

            gov.OpenMonthlyReport();
            nextPage.onClick.Invoke();
            nextPage.onClick.Invoke();
            int monthlyBuilding = (int)typeof(CountryGovernmentPanel).GetField("_building", flags).GetValue(gov);
            Assert.That(gov.Draft.IsOrdered(monthlyBuilding), Is.False);
            triggerConstruction.onClick.Invoke();
            Assert.That(details.IsOpen, Is.True);
            confirmBtn.onClick.Invoke();
            Assert.That(gov.Draft.IsOrdered(monthlyBuilding), Is.True);
            triggerConstruction.onClick.Invoke();
            Assert.That(details.IsOpen, Is.True);
            Assert.That(titleText.text, Does.Contain("計画を外す"));
            confirmBtn.onClick.Invoke();
            Assert.That(gov.Draft.IsOrdered(monthlyBuilding), Is.False);

            nextPage.onClick.Invoke();
            Assert.That(details.IsOpen, Is.False);
            nextPage.onClick.Invoke();
            Assert.That(details.IsOpen, Is.True);
            Assert.That(titleText.text, Is.EqualTo("今月の政務を完了"));
            Assert.That(gov.IsOpen, Is.True);
            confirmBtn.onClick.Invoke();
            Assert.That(gov.IsOpen, Is.False);
        });
    }

    [Test]
    public void DefenseSaveShowsConfirmationModalEvenWithoutWarnings()
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var stateGo = new GameObject("Defense test state");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(stateGo, scene);
        var date = stateGo.AddComponent<DateManager>();
        var resources = stateGo.AddComponent<PlayDataManager>();
        var hud = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Country/UI/CountryHud.prefab"));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(hud, scene);
        var defense = hud.GetComponentInChildren<CountryDefensePanel>(true);
        var prevDate = DateManager.Instance; var prevRes = PlayDataManager.Instance;
        try
        {
            typeof(ManagerBase<DateManager>).GetProperty("Instance").SetValue(null, date);
            typeof(ManagerBase<PlayDataManager>).GetProperty("Instance").SetValue(null, resources);
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var confirmation = (CountryRosterConfirm)typeof(CountryDefensePanel).GetField("_confirmation", flags).GetValue(defense);
            typeof(CountryRosterConfirm).GetMethod("Awake", flags).Invoke(confirmation, null);
            typeof(CountryDefensePanel).GetMethod("Awake", flags).Invoke(defense, null);
            typeof(CountryDefensePanel).GetMethod("Start", flags).Invoke(defense, null);
            defense.Open();

            resources.Roster.TryEquip(0, 0);
            var draft = (CountryExpeditionDraft)typeof(CountryDefensePanel).GetField("_draft", flags).GetValue(defense);
            draft.Toggle(0);
            typeof(CountryDefensePanel).GetMethod("Refresh", flags).Invoke(defense, null);

            var save = (UnityEngine.UI.Button)typeof(CountryDefensePanel).GetField("_save", flags).GetValue(defense);
            save.onClick.Invoke();
            Assert.That(confirmation.IsOpen, Is.True);
            Assert.That(defense.IsOpen, Is.True);
            Assert.That(resources.Defense.Members, Is.Empty);

            var confirmBtn = (UnityEngine.UI.Button)typeof(CountryRosterConfirm).GetField("_confirm", flags).GetValue(confirmation);
            confirmBtn.onClick.Invoke();
            Assert.That(confirmation.IsOpen, Is.False);
            Assert.That(defense.IsOpen, Is.False);
            Assert.That(resources.Defense.Members, Is.EqualTo(new[] { 0 }));
        }
        finally
        {
            if (defense != null) defense.Close();
            typeof(ManagerBase<DateManager>).GetProperty("Instance").SetValue(null, prevDate);
            typeof(ManagerBase<PlayDataManager>).GetProperty("Instance").SetValue(null, prevRes);
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    [Test]
    public void GovernmentFooterNoticeFitsWithoutVerticalTruncation()
    {
        RunGovernmentViewTest(gov =>
        {
            PlayDataManager.Instance.SetResources(8500, 2000, 500, 500);
            gov.OpenBudget();
        }, (gov, cam) =>
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(CountryGovernmentPanel).GetMethod("SetNotice", flags).Invoke(gov, new object[] { "配分に必要な資金が不足している", true });
            Canvas.ForceUpdateCanvases();
            var status = (TMPro.TextMeshProUGUI)typeof(CountryGovernmentPanel).GetField("_status", flags).GetValue(gov);
            status.ForceMeshUpdate(true, true);
            Assert.That(status.isTextTruncated, Is.False);
            Assert.That(status.textInfo.lineCount, Is.EqualTo(1));
        });
    }

    [Test]
    public void BudgetLedgerUnifiesTextStyleRemovesAvailableRowAndShowsTreasuryTransition()
    {
        RunBudgetViewTest((gov, budget, cam) =>
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var resources = PlayDataManager.Instance;
            DateManager.Instance.Resume();
            DateManager.Instance.AdvanceTime(1);
            resources.SetResources(8500, 0, 500, 500);
            typeof(CountryGovernmentPanel).GetMethod("ResourcesChanged", flags).Invoke(gov, null);
            Canvas.ForceUpdateCanvases();

            var ledger = (RectTransform)budget.transform.Find("Ledger");
            Assert.That(ledger.Find("BasisCaption"), Is.Null);
            foreach (var label in ledger.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
                Assert.That(label.text, Does.Not.Contain("使える額"));

            var taxCaption = (TMPro.TextMeshProUGUI)typeof(CountryBudgetView).GetField("_taxCaption", flags).GetValue(budget);
            var tax = (TMPro.TextMeshProUGUI)typeof(CountryBudgetView).GetField("_tax", flags).GetValue(budget);
            var spentCaption = ledger.Find("SpentCaption").GetComponent<TMPro.TextMeshProUGUI>();
            var spent = (TMPro.TextMeshProUGUI)typeof(CountryBudgetView).GetField("_spent", flags).GetValue(budget);
            var flowCaption = (TMPro.TextMeshProUGUI)typeof(CountryBudgetView).GetField("_flowCaption", flags).GetValue(budget);
            var flow = (TMPro.TextMeshProUGUI)typeof(CountryBudgetView).GetField("_flow", flags).GetValue(budget);
            var afterCaption = ledger.Find("AfterRow/AfterCaption").GetComponent<TMPro.TextMeshProUGUI>();
            var after = (TMPro.TextMeshProUGUI)typeof(CountryBudgetView).GetField("_after", flags).GetValue(budget);

            Assert.That(new[] { taxCaption.fontSize, spentCaption.fontSize, flowCaption.fontSize, afterCaption.fontSize }, Is.All.EqualTo(32f));
            Assert.That(new[] { taxCaption.fontStyle, spentCaption.fontStyle, flowCaption.fontStyle, afterCaption.fontStyle }, Is.All.EqualTo(TMPro.FontStyles.Normal));
            Assert.That(new[] { tax.fontSize, spent.fontSize, flow.fontSize, after.fontSizeMax }, Is.All.EqualTo(40f));
            Assert.That(new[] { tax.fontStyle, spent.fontStyle, flow.fontStyle, after.fontStyle }, Is.All.EqualTo(TMPro.FontStyles.Bold));

            var draft = gov.Draft;
            Assert.That(draft.TreasuryBefore, Is.Zero);
            Assert.That(draft.TreasuryBefore + draft.RemainingTax - draft.TreasuryUsed, Is.EqualTo(draft.TreasuryForecast));
            after.ForceMeshUpdate(true, true);
            Assert.That(after.GetParsedText(), Is.EqualTo($"{draft.TreasuryBefore} → {draft.TreasuryForecast}"));

            resources.SetResources(8500, 200, 500, 500);
            typeof(CountryGovernmentPanel).GetMethod("SetTreasury", flags).Invoke(gov, new object[] { true });
            draft = gov.Draft;
            draft.SetFunding(0, draft.MaximumFunding(0));
            typeof(CountryGovernmentPanel).GetMethod("Refresh", flags).Invoke(gov, null);
            Canvas.ForceUpdateCanvases();
            after.ForceMeshUpdate(true, true);

            Assert.That(draft.TreasuryUsed, Is.GreaterThan(0));
            Assert.That(draft.TreasuryBefore, Is.EqualTo(200));
            Assert.That(draft.TreasuryForecast, Is.LessThan(200));
            Assert.That(after.GetParsedText(), Is.EqualTo($"200 → {draft.TreasuryForecast}"));
        });
    }

    [Test]
    public void BudgetRowsHideDescriptionsAndScalePercentagesAlignCoinsAndOpenDetailsOnClick()
    {
        RunBudgetViewTest((gov, budget, cam) =>
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var resources = PlayDataManager.Instance;
            DateManager.Instance.Resume();
            DateManager.Instance.AdvanceTime(1);
            resources.SetResources(8500, 500, 500, 500);
            typeof(CountryGovernmentPanel).GetMethod("ResourcesChanged", flags).Invoke(gov, null);
            var draft = gov.Draft;
            var data = (CountryGovernmentData)typeof(CountryGovernmentPanel).GetField("_data", flags).GetValue(gov);
            for (int i = 0; i < data.Facilities.Length; i++) draft.SetFunding(i, data.Facilities[i].Minimum);
            draft.SetFunding(0, data.Facilities[0].Minimum + 30);
            typeof(CountryGovernmentPanel).GetMethod("Refresh", flags).Invoke(gov, null);
            Canvas.ForceUpdateCanvases();

            foreach (var scale in budget.GetComponentsInChildren<CountrySliderScale>(true))
                Assert.That(scale.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true), Is.Empty);

            var rows = (System.Collections.IList)typeof(CountryBudgetView).GetField("_rows", flags).GetValue(budget);
            float? coinX = null;
            int activeCount = 0;
            RectTransform fourthSlider = null, fourthCoin = null;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var rowType = row.GetType();
                var root = (GameObject)rowType.GetField("Root").GetValue(row);
                if (!root.activeSelf) continue;

                var facility = (CountryGovernmentFacility)rowType.GetField("Facility").GetValue(row);
                var title = (TMPro.TextMeshProUGUI)rowType.GetField("Title").GetValue(row);
                var amount = (TMPro.TextMeshProUGUI)rowType.GetField("Amount").GetValue(row);
                var bonus = (TMPro.TextMeshProUGUI)rowType.GetField("Bonus").GetValue(row);
                var coin = (RectTransform)rowType.GetField("Coin").GetValue(row);
                if (activeCount == 3)
                {
                    fourthSlider = (RectTransform)((UnityEngine.UI.Slider)rowType.GetField("Slider").GetValue(row)).transform;
                    fourthCoin = coin;
                }
                activeCount++;

                if (!string.IsNullOrEmpty(facility.Role)) Assert.That(title.text, Does.Not.Contain(facility.Role));
                float worldCoinX = coin.TransformPoint(coin.rect.center).x;
                if (coinX.HasValue) Assert.That(worldCoinX, Is.EqualTo(coinX.Value).Within(0.001f));
                else coinX = worldCoinX;

                Assert.That(bonus.alignment, Is.EqualTo(TMPro.TextAlignmentOptions.MidlineRight));
                Assert.That(amount.alignment, Is.EqualTo(TMPro.TextAlignmentOptions.MidlineLeft));
                Assert.That(bonus.rectTransform.anchoredPosition.x, Is.LessThan(coin.anchoredPosition.x - coin.rect.width));
                Assert.That(amount.rectTransform.anchoredPosition.x - amount.rectTransform.rect.width, Is.GreaterThan(coin.anchoredPosition.x));
            }

            var safeArea = budget.GetComponentInParent<Canvas>(true).rootCanvas.GetComponent<CountrySafeArea>();
            Assert.That(safeArea, Is.Not.Null);
            safeArea.Apply(new Rect(132, 63, 2268, 1107), new Vector2Int(2532, 1170));
            Canvas.ForceUpdateCanvases();
            budget.Scroll.verticalNormalizedPosition = 1f;
            Canvas.ForceUpdateCanvases();

            Assert.That(fourthSlider, Is.Not.Null);
            Assert.That(fourthCoin, Is.Not.Null);
            var viewportCorners = new Vector3[4];
            var sliderCorners = new Vector3[4];
            var coinCorners = new Vector3[4];
            budget.Scroll.viewport.GetWorldCorners(viewportCorners);
            fourthSlider.GetWorldCorners(sliderCorners);
            fourthCoin.GetWorldCorners(coinCorners);
            Assert.That(sliderCorners[1].y, Is.LessThan(viewportCorners[0].y));
            Assert.That(coinCorners[0].y, Is.GreaterThan(viewportCorners[0].y));

            var details = (CountryRosterConfirm)typeof(CountryGovernmentPanel).GetField("_details", flags).GetValue(gov);
            var detailTitle = (TMPro.TextMeshProUGUI)typeof(CountryRosterConfirm).GetField("_title", flags).GetValue(details);
            var detailBody = (TMPro.TextMeshProUGUI)typeof(CountryRosterConfirm).GetField("_body", flags).GetValue(details);
            var firstRoot = (GameObject)rows[0].GetType().GetField("Root").GetValue(rows[0]);
            var firstFacility = (CountryGovernmentFacility)rows[0].GetType().GetField("Facility").GetValue(rows[0]);

            firstRoot.transform.Find("DetailButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Assert.That(details.IsOpen, Is.True);
            Assert.That(detailTitle.text, Does.Contain(firstFacility.Name));
            Assert.That(detailBody.text, Does.Contain(firstFacility.Role).And.Contain("現在の配分"));
            details.Close();

            firstRoot.transform.Find("Symbol/SymbolButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Assert.That(details.IsOpen, Is.True);
        });
    }

    [Test]
    public void DefaultGovernmentDataInitializesAllFacilitiesToMinimumFunding()
    {
        var data = UnityEditor.AssetDatabase.LoadAssetAtPath<CountryGovernmentData>(
            "Assets/Data/Country/CountryGovernmentExample.asset");
        Assert.That(data, Is.Not.Null);
        Assert.That(data.Facilities, Is.Not.Empty);

        var draft = new CountryGovernmentDraft(data);
        for (int i = 0; i < data.Facilities.Length; i++)
        {
            var facility = data.Facilities[i];
            Assert.That(facility.Funding, Is.EqualTo(facility.Minimum), facility.Name);
            int expected = facility.InitialLevel > 0 ? facility.Minimum : 0;
            Assert.That(draft.Funding(i), Is.EqualTo(expected), facility.Name);
        }
    }

    [Test]
    public void ConstructionViewShowsRotatable3DBuildingPreviewForEveryFacility()
    {
        var data = UnityEditor.AssetDatabase.LoadAssetAtPath<CountryGovernmentData>(
            "Assets/Data/Country/CountryGovernmentExample.asset");
        Assert.That(data, Is.Not.Null);
        Assert.That(data.Facilities.Length, Is.EqualTo(15));
        foreach (var facility in data.Facilities)
        {
            Assert.That(facility.PreviewPrefabs, Is.Not.Empty, facility.Name);
            Assert.That(facility.PreviewPrefabFor(1), Is.Not.Null, facility.Name);
            if (facility.Name == "戦士学校" || facility.Name == "魔法学校" || facility.Name == "精霊使役学校")
                Assert.That(facility.PreviewPrefabs.Length, Is.EqualTo(5), facility.Name);
        }

        RunGovernmentViewTest(gov => gov.OpenConstruction(), (gov, cam) =>
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var cons = (CountryConstructionView)typeof(CountryGovernmentPanel).GetField("_construction", flags).GetValue(gov);
            var preview = (CountryBuildingPreview)typeof(CountryConstructionView).GetField("_preview", flags).GetValue(cons);
            Assert.That(preview, Is.Not.Null);

            var raw = preview.GetComponent<UnityEngine.UI.RawImage>();
            Assert.That(raw.enabled, Is.True);
            Assert.That(raw.texture, Is.Not.Null);
            Assert.That(preview.CurrentPrefab, Is.EqualTo(data.Facilities[0].PreviewPrefabFor(2)));

            float startYaw = preview.Yaw;
            float startPitch = preview.Pitch;
            var drag = new UnityEngine.EventSystems.PointerEventData(null) { delta = new Vector2(120f, -40f) };
            preview.OnBeginDrag(drag);
            preview.OnDrag(drag);
            preview.OnEndDrag(drag);
            Assert.That(preview.Yaw, Is.GreaterThan(startYaw));
            Assert.That(preview.Pitch, Is.GreaterThan(startPitch).And.LessThanOrEqualTo(42f));

            var dragExtreme = new UnityEngine.EventSystems.PointerEventData(null) { delta = new Vector2(0f, -1000f) };
            preview.OnDrag(dragExtreme);
            Assert.That(preview.Pitch, Is.EqualTo(42f));

            var newButton = (UnityEngine.UI.Button)typeof(CountryGovernmentPanel).GetField("_newButton", flags).GetValue(gov);
            newButton.onClick.Invoke();
            Canvas.ForceUpdateCanvases();
            Assert.That(preview.CurrentPrefab, Is.EqualTo(data.Facilities[5].PreviewPrefabFor(1)));

            var stage = (Transform)typeof(CountryBuildingPreview).GetField("_stage", flags).GetValue(preview);
            Assert.That(stage, Is.Not.Null);
            cons.gameObject.SetActive(false);
            typeof(CountryBuildingPreview).GetMethod("OnDisable", flags).Invoke(preview, null);
            Assert.That(stage.gameObject.activeSelf, Is.False);
        });
    }
}
