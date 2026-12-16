using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class CountryExpeditionPageTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private Scene _scene;
    private GameObject _hud, _stateRoot;
    private Camera _camera;
    private RenderTexture _target;
    private CountryExpeditionPanel _panel;
    private CountryFormationView _view;
    private CountryRoster _roster;
    private CountryExpeditionState _state;
    private GameObject _formation;
    private int _destination;

    [SetUp]
    public void SetUp()
    {
        Assert.That(EditorApplication.isPlaying, Is.False);
        _scene = EditorSceneManager.NewPreviewScene();
        _target = RenderTexture.GetTemporary(2532, 1170, 24);
        var cameraRoot = new GameObject("Expedition page test camera", typeof(Camera));
        SceneManager.MoveGameObjectToScene(cameraRoot, _scene);
        _camera = cameraRoot.GetComponent<Camera>(); _camera.scene = _scene; _camera.targetTexture = _target;
        _camera.aspect = 2532f / 1170; _camera.transform.position = new Vector3(0, 0, -10);
        _camera.clearFlags = CameraClearFlags.SolidColor; _camera.backgroundColor = CountryGovernmentTheme.Background;
        _stateRoot = new GameObject("Expedition page test state"); SceneManager.MoveGameObjectToScene(_stateRoot, _scene);
        var date = _stateRoot.AddComponent<DateManager>();
        var resources = _stateRoot.AddComponent<PlayDataManager>();
        _hud = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Country/UI/CountryHud.prefab"));
        SceneManager.MoveGameObjectToScene(_hud, _scene);
        var canvas = _hud.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = _camera; canvas.planeDistance = 5;
        _panel = _hud.GetComponentInChildren<CountryExpeditionPanel>(true);
        Call(_panel, "Awake");
        var previousDate = DateManager.Instance; var previousResources = PlayDataManager.Instance;
        try
        {
            typeof(ManagerBase<DateManager>).GetProperty("Instance").SetValue(null, date);
            typeof(ManagerBase<PlayDataManager>).GetProperty("Instance").SetValue(null, resources);
            Call(_panel, "Start");
        }
        finally
        {
            typeof(ManagerBase<DateManager>).GetProperty("Instance").SetValue(null, previousDate);
            typeof(ManagerBase<PlayDataManager>).GetProperty("Instance").SetValue(null, previousResources);
        }
        _roster = resources.Roster; _state = resources.Expeditions;
        _view = Field<CountryFormationView>(_panel, "_formation");
        _formation = Field<GameObject>(_panel, "_formationPage");
        Call(Field<CountryRosterConfirm>(_panel, "_confirmation"), "Awake");
        Call(Field<CountryRosterConfirm>(_panel, "_logDetails"), "Awake");
        _panel.Open(); Layout();
        _destination = Enumerable.Range(0, _state.Data.Regions.Length).First(_state.CanTarget);
    }

    [TearDown]
    public void TearDown()
    {
        if (_panel != null) _panel.Close();
        EditorSceneManager.ClosePreviewScene(_scene);
        RenderTexture.ReleaseTemporary(_target);
    }

    [Test]
    public void SideButtonsShowOnePageAtATimeAndProgressDoesNotNavigate()
    {
        var map = Field<GameObject>(_panel, "_destinationPage");
        var next = Field<Button>(_panel, "_next");
        var depart = Field<Button>(_panel, "_depart");
        Assert.That(map.activeInHierarchy && next.gameObject.activeInHierarchy, Is.True);
        Assert.That(_formation.activeInHierarchy || depart.gameObject.activeInHierarchy, Is.False);

        next.onClick.Invoke(); Layout();
        Assert.That(map.activeInHierarchy || next.gameObject.activeInHierarchy, Is.False);
        Assert.That(_formation.activeInHierarchy && depart.gameObject.activeInHierarchy, Is.True);

        var back = Field<Button>(_panel, "_back");
        Assert.That(back.GetComponentInChildren<TextMeshProUGUI>().text, Does.Contain("領地を選ぶ"));
        foreach (string field in new[] { "_targetStep", "_memberStep" })
        {
            var step = Field<TextMeshProUGUI>(_panel, field);
            Assert.That(step.GetComponentInParent<Button>(), Is.Null);
            Assert.That(step.raycastTarget, Is.False);
            ExecuteEvents.ExecuteHierarchy(step.gameObject, Pointer(Vector2.zero), ExecuteEvents.pointerClickHandler);
            Assert.That(_formation.activeInHierarchy, Is.True);
        }
        Back();
        Assert.That(map.activeInHierarchy, Is.True);
        next.onClick.Invoke();
        Assert.That(_formation.activeInHierarchy, Is.True);
    }

    [Test]
    public void ReturningToTheMapPreservesTheDraft()
    {
        _panel.SelectRegion(_destination); OpenMembers(); AddFirstMember();
        Back();
        Assert.That(Field<GameObject>(_panel, "_destinationPage").activeInHierarchy, Is.True);
        Assert.That(_panel.Draft.Target, Is.EqualTo(_destination));
        OpenMembers();
        Assert.That(_panel.Draft.Members, Is.EqualTo(new[] { 0 }));
        Assert.That(_view.Members, Is.EqualTo(new[] { 0 }));
    }

    [Test]
    public void WeaponSheetListsWeaponsHeldByOthersLastAndEquipsTheRecommendedOne()
    {
        _panel.SelectRegion(_destination); OpenMembers(); AddFirstMember();
        _roster.TryEquip(0, -1);
        int recommended = CountryCombatPower.Recommended(_roster, 0);
        Field<Button>(_view, "_weapon").onClick.Invoke();
        var sheet = Field<CountryWeaponSheet>(_panel, "_weapons");
        Assert.That(sheet.IsOpen, Is.True);
        int free = Enumerable.Range(0, _roster.WeaponCount).Count(id => _roster.IsUsableWeapon(id) && _roster.WeaponOwner(id) < 0);
        int used = Enumerable.Range(0, _roster.WeaponCount).Count(id => _roster.IsUsableWeapon(id) && _roster.WeaponOwner(id) >= 0);
        Assert.That(ActiveChildren(Field<RectTransform>(sheet, "_free")), Is.EqualTo(free));
        Assert.That(ActiveChildren(Field<RectTransform>(sheet, "_used")), Is.EqualTo(used));
        Field<Button>(sheet, "Confirm").onClick.Invoke();
        Assert.That(_roster.EquippedWeapon(0), Is.EqualTo(recommended));
        Assert.That(sheet.IsOpen, Is.False);
        Back(); OpenMembers();
        Assert.That(_panel.Draft.Weapon(0), Is.EqualTo(recommended));
    }

    [Test]
    public void ReturningToTheCountryDiscardsTheDraft()
    {
        _panel.SelectRegion(_destination); OpenMembers(); AddFirstMember();
        Back();
        Back();
        Assert.That(_panel.IsOpen, Is.False);
        _panel.Open(); Layout();
        Assert.That(_panel.Draft.Target, Is.EqualTo(-1));
        Assert.That(_panel.Draft.Members, Is.Empty);
        Assert.That(Field<GameObject>(_panel, "_destinationPage").activeInHierarchy, Is.True);
    }

    [Test]
    public void DepartureConfirmationKeepsThePageBlockedUntilCancelled()
    {
        _panel.SelectRegion(_destination); OpenMembers(); AddFirstMember();
        Field<Button>(_panel, "_depart").onClick.Invoke();
        var confirmation = Field<CountryRosterConfirm>(_panel, "_confirmation");
        Assert.That(confirmation.IsOpen, Is.True);
        Assert.That(Field<CanvasGroup>(_panel, "_shell").blocksRaycasts, Is.False);
        Back();
        Assert.That(_formation.activeInHierarchy, Is.True);
        Field<Button>(confirmation, "_cancel").onClick.Invoke();
        Assert.That(Field<CanvasGroup>(_panel, "_shell").blocksRaycasts, Is.True);
        Assert.That(_panel.Draft.Contains(0), Is.True); Assert.That(_state.Active, Is.Empty);
    }

    [Test]
    public void DepartingLeavesNoNoticeOverTheBadgeAndPressingItShowsTheOnlyTroopsDetails()
    {
        int weapon = Enumerable.Range(0, _roster.Data.Weapons.Length).First(i => _roster.WeaponOwner(i) < 0 && _roster.IsUsableWeapon(i));
        Assert.That(_roster.TryEquip(0, weapon), Is.True);
        _panel.SelectRegion(_destination); OpenMembers(); AddFirstMember();
        Field<Button>(_panel, "_depart").onClick.Invoke();
        var confirmation = Field<CountryRosterConfirm>(_panel, "_confirmation");
        Field<Button>(confirmation, "_confirm").onClick.Invoke();
        Assert.That(_state.Active, Has.Count.EqualTo(1));
        var notice = Field<TextMeshProUGUI>(_panel, "_departureNotice");
        Assert.That(notice.transform.parent.gameObject.activeSelf, Is.False);

        var badge = Field<TextMeshProUGUI>(_panel, "_hudCount").GetComponentInParent<Button>();
        badge.onClick.Invoke();
        var details = Field<CountryRosterConfirm>(_panel, "_logDetails");
        Assert.That(Field<GameObject>(_panel, "_logWindow").activeInHierarchy, Is.True);
        Assert.That(details.IsOpen && details.gameObject.activeInHierarchy, Is.True);
        Assert.That(Field<TextMeshProUGUI>(details, "_body").text, Does.Contain(_state.Data.Regions[_destination].Name));
        _panel.Close();
        Assert.That(_panel.IsOpen, Is.False);
    }

    [Test]
    public void EnemyOutlineAppearsOnlyForDestinationsThatCanBeAttacked()
    {
        var enemy = Field<GameObject>(_panel, "_enemy");
        _panel.SelectRegion(-1); Layout();
        Assert.That(enemy.activeInHierarchy, Is.False);
        _panel.SelectRegion(_destination); Layout();
        Assert.That(enemy.activeInHierarchy, Is.True);
        string text = Field<TextMeshProUGUI>(_panel, "_enemyText").text;
        Assert.That(text, Does.Contain($"人数　{CountryBattle.MaxEnemies}人").And.Contain("剣・盾・杖・魔導書・聖書"));
        Assert.That(text, Does.Not.Contain("出撃人数と同数"));
    }

    [Test]
    public void EnemyPowerAndChipsStayFixedRegardlessOfAllyCount()
    {
        _panel.SelectRegion(_destination);
        OpenMembers();
        var enemyPower = Field<TextMeshProUGUI>(_view, "_enemyPower");
        var enemyChips = Field<System.Collections.Generic.List<Image>>(_view, "_enemyChips");
        var allyChips = Field<System.Collections.Generic.List<Image>>(_view, "_allyChips");
        var alliesArea = Field<RectTransform>(_view, "_allies");
        var allyFill = Field<RectTransform>(_view, "_allyFill");
        var enemyFill = Field<RectTransform>(_view, "_enemyFill");
        var verdictBadge = Field<RectTransform>(_view, "_verdictBadge");
        var gauge = Field<RectTransform>(_view, "_gauge");
        string expected = CountryCombatPower.Enemies(_state.Data.Regions[_destination].EnemyPercent).ToString("N0");

        Assert.That(gauge.Find("AllyTotal").GetComponent<TextMeshProUGUI>().text, Is.EqualTo("戦力合計"));
        Assert.That(gauge.Find("EnemyTotal").GetComponent<TextMeshProUGUI>().text, Is.EqualTo("戦力合計"));
        Assert.That(gauge.Find("Icons/VS").GetComponent<TextMeshProUGUI>().text, Is.EqualTo("VS"));
        Assert.That(enemyPower.text, Is.EqualTo(expected));
        Assert.That(enemyChips.Count(icon => icon.gameObject.activeSelf), Is.EqualTo(CountryBattle.MaxEnemies));
        Assert.That(Field<RectTransform>(_view, "_enemies").GetComponentsInChildren<TextMeshProUGUI>(true), Is.Empty);
        Assert.That(verdictBadge.gameObject.activeSelf, Is.True);
        Assert.That(Field<TextMeshProUGUI>(_view, "_verdict").text, Is.EqualTo("劣勢"));
        Assert.That(allyFill.gameObject.activeSelf, Is.False);
        Assert.That(enemyFill.gameObject.activeSelf, Is.True);
        Assert.That(enemyFill.anchorMin.x, Is.EqualTo(0f).Within(.001f));
        Assert.That(enemyFill.anchorMax.x, Is.EqualTo(1f).Within(.001f));
        Assert.That(gauge.Find("Bar/AllyArea").GetComponent<CountrySlantGraphic>(), Is.Null);
        Assert.That(gauge.Find("Bar/EnemyArea").GetComponent<CountrySlantGraphic>(), Is.Null);
        var auto = Field<Button>(_view, "_auto");
        Assert.That(auto.transform.parent, Is.EqualTo(Field<RectTransform>(_view, "_top")));
        Assert.That(auto.gameObject.activeSelf, Is.True);

        AddFirstMember();
        Field<Button>(_view, "_auto").onClick.Invoke();
        _view.Refresh();
        Layout();
        var oneAllies = allyChips.Where(icon => icon.gameObject.activeSelf).ToArray();
        Assert.That(oneAllies.Length, Is.EqualTo(1));
        Assert.That(oneAllies[0].enabled, Is.True);
        Assert.That(oneAllies[0].rectTransform.anchoredPosition.x + oneAllies[0].rectTransform.rect.width,
            Is.EqualTo(alliesArea.rect.width).Within(.01f));

        int allyOne = CountryCombatPower.Allies(_roster, _panel.Draft.Members);
        int enemyOne = CountryCombatPower.Enemies(_state.Data.Regions[_destination].EnemyPercent);
        Assert.That(allyOne, Is.GreaterThan(0).And.LessThan(enemyOne));
        Assert.That(enemyPower.text, Is.EqualTo(expected));
        Assert.That(verdictBadge.anchorMin.x, Is.EqualTo(.5f).Within(.001f));
        Assert.That(verdictBadge.anchorMax.x, Is.EqualTo(.5f).Within(.001f));
        Assert.That(allyFill.anchorMax.x, Is.EqualTo(1f).Within(.001f));
        Assert.That(allyFill.anchorMin.x, Is.EqualTo(1f - allyOne / (float)enemyOne).Within(.001f));
        Assert.That(enemyFill.anchorMin.x, Is.EqualTo(0f).Within(.001f));
        Assert.That(enemyFill.anchorMax.x, Is.EqualTo(1f).Within(.001f));

        for (int i = 1; i < CountryFormationView.MaxMembers; i++)
            _panel.GetType().GetMethod("Choose", Private).Invoke(_panel, new object[] { -1, i });
        Field<Button>(_view, "_auto").onClick.Invoke();
        Assert.That(_roster.TryEquip(_panel.Draft.Members[^1], -1), Is.True);
        _view.Refresh();
        Layout();
        Assert.That(enemyPower.text, Is.EqualTo(expected));
        Assert.That(verdictBadge.anchorMin.x, Is.EqualTo(.5f).Within(.001f));
        int allyAll = CountryCombatPower.Allies(_roster, _panel.Draft.Members);
        int enemyAll = CountryCombatPower.Enemies(_state.Data.Regions[_destination].EnemyPercent);
        int peakAll = Math.Max(allyAll, enemyAll);
        Assert.That(allyFill.anchorMin.x, Is.EqualTo(1f - allyAll / (float)peakAll).Within(.001f));
        Assert.That(allyFill.anchorMax.x, Is.EqualTo(1f).Within(.001f));
        Assert.That(enemyFill.anchorMin.x, Is.EqualTo(0f).Within(.001f));
        Assert.That(enemyFill.anchorMax.x, Is.EqualTo(enemyAll / (float)peakAll).Within(.001f));
        var activeAllies = allyChips.Where(icon => icon.gameObject.activeSelf).ToArray();
        Assert.That(activeAllies.Length, Is.EqualTo(CountryFormationView.MaxMembers));
        Assert.That(activeAllies[^1].enabled, Is.False);
        Assert.That(activeAllies[^1].transform.Find("Empty").GetComponent<CountryCircleGraphic>().enabled, Is.True);
        Assert.That(activeAllies[0].rectTransform.anchoredPosition.x, Is.EqualTo(0f).Within(.01f));
        Assert.That(activeAllies[1].rectTransform.anchoredPosition.x - activeAllies[0].rectTransform.anchoredPosition.x,
            Is.LessThan(activeAllies[0].rectTransform.rect.width));
        Assert.That(activeAllies[^1].rectTransform.anchoredPosition.x + activeAllies[^1].rectTransform.rect.width,
            Is.EqualTo(alliesArea.rect.width).Within(.01f));
    }

    [Test]
    public void PressingDepartWithoutReadyConditionsExplainsEverythingMissing()
    {
        OpenMembers();
        var depart = Field<Button>(_panel, "_depart");
        Assert.That(depart.interactable, Is.True);
        depart.onClick.Invoke();
        var confirmation = Field<CountryRosterConfirm>(_panel, "_confirmation");
        Assert.That(confirmation.IsOpen, Is.True);
        string body = Field<TextMeshProUGUI>(confirmation, "_body").text;
        Assert.That(body, Does.Contain("行き先").And.Contain("メンバー"));
        Assert.That(_state.Active, Is.Empty);
    }

    [Test]
    public void MapDefersRouteChangesUntilTheLayoutRebuildFinishes()
    {
        _panel.SelectRegion(_destination);
        var map = Field<CountryWorldMapView>(_panel, "_map");
        var route = Field<CountryWorldRouteGraphic>(map, "_route");
        Assert.That(route.gameObject.activeSelf, Is.True);
        var change = new MapLayoutChange(map);
        CanvasUpdateRegistry.RegisterCanvasElementForLayoutRebuild(change);
        Canvas.ForceUpdateCanvases();
        Assert.That(change.InvokedDuringLayout, Is.True);
        Assert.That(route.gameObject.activeSelf, Is.True);
        Call(map, "LateUpdate");
        Assert.That(route.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void SixCharacterSoldierNameIsNeverTruncatedAcrossResolutions()
    {
        _panel.SelectRegion(_destination);
        OpenMembers();
        for (int i = 0; i < 16; i++)
            _panel.GetType().GetMethod("Choose", Private).Invoke(_panel, new object[] { -1, i });
        int ingrid = Array.FindIndex(_roster.Data.Soldiers, soldier => soldier.Name == "イングリッド");
        Assert.That(ingrid, Is.GreaterThanOrEqualTo(0));
        _view.Select(ingrid);

        var resolutions = new[]
        {
            new Vector2Int(2532, 1170),
            new Vector2Int(1920, 1080),
            new Vector2Int(1280, 720),
            new Vector2Int(2048, 1536),
            new Vector2Int(1024, 768)
        };
        var rowsContent = Field<RectTransform>(_view, "_rowsContent");
        var table = Field<RectTransform>(_view, "_table");
        var detail = Field<RectTransform>(_view, "_detail");
        var safeArea = _hud.GetComponent<CountrySafeArea>();

        foreach (var size in resolutions)
        {
            RenderTexture.ReleaseTemporary(_target);
            _target = RenderTexture.GetTemporary(size.x, size.y, 24);
            _camera.targetTexture = _target;
            _camera.aspect = size.x / (float)size.y;
            float notchSide = size.x > size.y * 1.9f ? size.x * (141f / 2532f) : 0f;
            float notchBottom = size.x > size.y * 1.9f ? size.y * (63f / 1170f) : 0f;
            safeArea.Apply(Rect.MinMaxRect(notchSide, notchBottom, size.x - notchSide, size.y), size);
            Layout();
            Layout();

            var ingridRow = rowsContent.GetComponentsInChildren<TextMeshProUGUI>(true)
                .First(label => label.name == "Name" && label.text == "イングリッド");
            ingridRow.ForceMeshUpdate(true);
            Assert.That(ingridRow.isTextTruncated, Is.False, $"Truncated at {size.x}x{size.y}");

            var tableCorners = new Vector3[4];
            var detailCorners = new Vector3[4];
            var rowCorners = new Vector3[4];
            var rowRect = (RectTransform)ingridRow.transform.parent.parent;
            var tableContent = Field<RectTransform>(_view, "_tableContent");
            var soldierW = Field<float>(_view, "_soldierColumnWidth");
            var fittedW = Field<Vector2>(_view, "_fittedTableSize").x;
            var fittedScale = Field<float>(_view, "_fittedScale");
            var required = (float)_view.GetType().GetMethod("RequiredTableWidth", Private).Invoke(_view, new object[] { true });
            table.GetWorldCorners(tableCorners);
            detail.GetWorldCorners(detailCorners);
            rowRect.GetWorldCorners(rowCorners);
            string diag = $"size={size} tableW={table.rect.width:F1} contentW={tableContent.rect.width:F1} scale={tableContent.localScale.x:F3} fittedW={fittedW:F1} fittedS={fittedScale:F3} req={required:F1} rowW={rowRect.rect.width:F1} soldierW={soldierW:F1} nameW={ingridRow.rectTransform.rect.width:F1}";
            Assert.That(rowCorners[2].x, Is.LessThanOrEqualTo(detailCorners[0].x + 0.01f), $"Row overlapped detail at {size.x}x{size.y} ({diag})");
            Assert.That(rowCorners[2].x, Is.LessThanOrEqualTo(tableCorners[2].x + 0.01f), $"Row overflowed table at {size.x}x{size.y} ({diag})");

            ingridRow.text = "イングリッドあいう";
            ingridRow.ForceMeshUpdate(true);
            Assert.That(ingridRow.isTextTruncated, Is.True, $"Over-6-char name should truncate at {size.x}x{size.y}");
            ingridRow.text = "イングリッド";
        }
    }

    [Test]
    public void UnusedStatsAreGrayedOutInTableAndDetailByEquippedWeapon()
    {
        int FindWeapon(WeaponKind kind) => Enumerable.Range(0, _roster.WeaponCount).First(i => _roster.Weapon(i).Kind == kind);
        Assert.That(_roster.TryEquip(0, FindWeapon(WeaponKind.Sword)), Is.True);
        Assert.That(_roster.TryEquip(1, FindWeapon(WeaponKind.Wand)), Is.True);
        Assert.That(_roster.TryEquip(2, FindWeapon(WeaponKind.Bible)), Is.True);
        _roster.TryEquip(3, -1);

        _panel.SelectRegion(_destination);
        OpenMembers();
        for (int i = 0; i < 4; i++)
            _panel.GetType().GetMethod("Choose", Private).Invoke(_panel, new object[] { -1, i });
        _view.Select(1);
        Layout();

        var rows = Field<RectTransform>(_view, "_rowsContent");
        Color[] StatColors(int soldier)
        {
            var row = rows.Cast<Transform>()
                .First(t => t.gameObject.activeSelf && t.Find("Soldier/Name")?.GetComponent<TextMeshProUGUI>().text == _roster.Data.Soldiers[soldier].Name);
            return new[] { "HP", "STR", "INT", "FAI", "AGI" }
                .Select(stat => row.Find(stat + "/Value").GetComponent<TextMeshProUGUI>().color).ToArray();
        }

        var sword = StatColors(0);
        Assert.That(sword[1], Is.Not.EqualTo((Color)CountryUiKit.Unused));
        Assert.That(sword[2], Is.EqualTo((Color)CountryUiKit.Unused));
        Assert.That(sword[3], Is.EqualTo((Color)CountryUiKit.Unused));

        var wand = StatColors(1);
        Assert.That(wand[1], Is.EqualTo((Color)CountryUiKit.Unused));
        Assert.That(wand[2], Is.Not.EqualTo((Color)CountryUiKit.Unused));
        Assert.That(wand[3], Is.EqualTo((Color)CountryUiKit.Unused));

        var bible = StatColors(2);
        Assert.That(bible[1], Is.EqualTo((Color)CountryUiKit.Unused));
        Assert.That(bible[2], Is.EqualTo((Color)CountryUiKit.Unused));
        Assert.That(bible[3], Is.Not.EqualTo((Color)CountryUiKit.Unused));

        var unarmed = StatColors(3);
        Assert.That(unarmed[0], Is.Not.EqualTo((Color)CountryUiKit.Unused));
        Assert.That(unarmed[1], Is.EqualTo((Color)CountryUiKit.Unused));
        Assert.That(unarmed[2], Is.EqualTo((Color)CountryUiKit.Unused));
        Assert.That(unarmed[3], Is.EqualTo((Color)CountryUiKit.Unused));
        Assert.That(unarmed[4], Is.Not.EqualTo((Color)CountryUiKit.Unused));

        var detail = Field<object>(_view, "_info");
        var detailValues = Field<TextMeshProUGUI[]>(detail, "Values");
        var detailLabels = Field<TextMeshProUGUI[]>(detail, "StatLabels");
        Assert.That(detailLabels[1].color, Is.EqualTo((Color)CountryUiKit.Unused));
        Assert.That(detailValues[1].color, Is.EqualTo((Color)CountryUiKit.Unused));
        Assert.That(detailLabels[2].color, Is.EqualTo((Color)CountryUiKit.Faint));
        Assert.That(detailValues[2].color, Is.EqualTo((Color)CountryGovernmentTheme.Text));
        Assert.That(detailLabels[3].color, Is.EqualTo((Color)CountryUiKit.Unused));
        Assert.That(detailValues[3].color, Is.EqualTo((Color)CountryUiKit.Unused));
    }

    [Test]
    public void DetailRadarUsesThreeSeriesForInitialTrainedAndEquippedStats()
    {
        var baseStats = _roster.BattleStats(0, -1);
        Assert.That(_roster.TryStartTraining(0, new[] { 0 }, out var reason), Is.True, reason);
        _roster.AdvanceTo(_roster.Today.PlanningStart.AddMonths(2));
        var trainedStats = _roster.BattleStats(0, -1);
        Assert.That(
            trainedStats.HP != baseStats.HP ||
            trainedStats.STR != baseStats.STR ||
            trainedStats.INT != baseStats.INT ||
            trainedStats.FAI != baseStats.FAI ||
            trainedStats.AGI != baseStats.AGI,
            Is.True);

        var weaponIndex = _roster.EquippedWeapon(0);
        var current = weaponIndex >= 0 ? _roster.BattleStats(0, weaponIndex) : trainedStats;
        var hasChangedByWeapon =
            current.HP != trainedStats.HP ||
            current.STR != trainedStats.STR ||
            current.INT != trainedStats.INT ||
            current.FAI != trainedStats.FAI ||
            current.AGI != trainedStats.AGI;
        if (!hasChangedByWeapon)
        {
            weaponIndex = -1;
            for (var i = 0; i < _roster.WeaponCount; i++)
            {
                var equipped = _roster.BattleStats(0, i);
                if ((equipped.HP != trainedStats.HP ||
                    equipped.STR != trainedStats.STR ||
                    equipped.INT != trainedStats.INT ||
                    equipped.FAI != trainedStats.FAI ||
                    equipped.AGI != trainedStats.AGI) &&
                    _roster.TryEquip(0, i))
                {
                    weaponIndex = i;
                    break;
                }
            }
            Assert.That(weaponIndex, Is.GreaterThanOrEqualTo(0));
        }

        OpenMembers();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        typeof(CountryFormationView).GetField("_selected", flags)?.SetValue(_view, 0);
        typeof(CountryFormationView).GetMethod("Refresh", flags)?.Invoke(_view, null);

        var detail = Field<object>(_view, "_info");
        var radar = Field<CountryRadarGraphic>(detail, "Radar");
        var series = Field<System.Collections.IList>(radar, "_series");
        Assert.That(series.Count, Is.EqualTo(3));

        var s0 = (CountryRadarGraphic.Series)series[0];
        var s1 = (CountryRadarGraphic.Series)series[1];
        var s2 = (CountryRadarGraphic.Series)series[2];

        Assert.That(s0.InnerValues, Is.Null);
        Assert.That(s1.InnerValues, Is.EqualTo(s0.Values));
        Assert.That(s2.InnerValues, Is.EqualTo(s1.Values));
        Assert.That(s0.Line, Is.EqualTo(Color.clear));
        Assert.That(s1.Line, Is.EqualTo(Color.clear));
        Assert.That(s2.Line, Is.EqualTo(Color.clear));
        Assert.That(s0.Fill.r, Is.EqualTo(((Color)CountryUiKit.Ally).r).Within(0.01f));
        Assert.That(s1.Fill.g, Is.EqualTo(((Color)CountryUiKit.Gain).g).Within(0.01f));
        Assert.That(s2.Fill.r, Is.EqualTo(((Color)CountryGovernmentTheme.Accent).r).Within(0.01f));
        Assert.That(s2.NegativeFill.r, Is.EqualTo(((Color)CountryUiKit.Loss).r).Within(0.01f));

        using (var vh = new VertexHelper())
        {
            var unchanged = new CountryRadarGraphic.Series(
                new[] { 0.5f, 0.5f, 0.5f, 0.5f, 0.5f },
                Color.green,
                Color.green,
                innerValues: new[] { 0.5f, 0.5f, 0.5f, 0.5f, 0.5f });
            radar.Show(unchanged);
            typeof(CountryRadarGraphic).GetMethod("OnPopulateMesh", flags, null, new[] { typeof(VertexHelper) }, null)
                ?.Invoke(radar, new object[] { vh });
            int gridOnlyVerts = vh.currentVertCount;

            var crossSeries = new CountryRadarGraphic.Series(
                new[] { 0.7f, 0.3f, 0.5f, 0.8f, 0.2f },
                Color.clear,
                Color.yellow,
                innerValues: new[] { 0.4f, 0.6f, 0.5f, 0.5f, 0.5f },
                negativeFill: Color.red);
            radar.Show(crossSeries);
            typeof(CountryRadarGraphic).GetMethod("OnPopulateMesh", flags, null, new[] { typeof(VertexHelper) }, null)
                ?.Invoke(radar, new object[] { vh });
            Assert.That(vh.currentVertCount, Is.GreaterThan(gridOnlyVerts));
        }
    }

    [Test]
    public void PowerCountsOnlyWeaponUsedStatsAndShowsDashWhenUnarmed()
    {
        int wand = Enumerable.Range(0, _roster.WeaponCount)
            .First(i => _roster.Weapon(i).Kind == WeaponKind.Wand && _roster.TryEquip(0, i));
        OpenMembers();
        AddFirstMember();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        typeof(CountryFormationView).GetField("_selected", flags)?.SetValue(_view, 0);
        typeof(CountryFormationView).GetMethod("Refresh", flags)?.Invoke(_view, null);

        var detail = Field<object>(_view, "_info");
        var detailPower = Field<TextMeshProUGUI>(detail, "Power");
        var rows = Field<System.Collections.IList>(_view, "_rowViews");
        var rowPower = Field<TextMeshProUGUI>(rows[0], "Power");
        int expectedWand = CountryCombatPower.Of(_roster, 0, wand);
        Assert.That(detailPower.text, Is.EqualTo(expectedWand.ToString()));
        Assert.That(rowPower.text, Is.EqualTo(expectedWand.ToString()));

        Assert.That(_roster.TryEquip(0, -1), Is.True);
        typeof(CountryFormationView).GetMethod("Refresh", flags)?.Invoke(_view, null);
        Assert.That(detailPower.text, Is.EqualTo("-"));
        Assert.That(rowPower.text, Is.EqualTo("-"));
    }

    [Test]
    public void ComparisonSheetRadarMatchesDetailThreeColorAndUnusedSpec()
    {
        int wand = Enumerable.Range(0, _roster.WeaponCount)
            .First(i => _roster.Weapon(i).Kind == WeaponKind.Wand);
        OpenMembers();
        AddFirstMember();

        var sheet = Field<CountryWeaponSheet>(_panel, "_weapons");
        sheet.Open(0);
        var baseFlags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        typeof(CountryWeaponSheet).GetField("_weapon", baseFlags)?.SetValue(sheet, wand);
        typeof(CountryWeaponSheet).GetMethod("Refresh", baseFlags)?.Invoke(sheet, null);
        Layout();

        var radar = (CountryRadarGraphic)typeof(CountryFormationSheet).GetField("_radar", baseFlags)?.GetValue(sheet);
        var series = Field<System.Collections.IList>(radar, "_series");
        Assert.That(series.Count, Is.EqualTo(3));
        var s0 = (CountryRadarGraphic.Series)series[0];
        var s1 = (CountryRadarGraphic.Series)series[1];
        var s2 = (CountryRadarGraphic.Series)series[2];
        Assert.That(s0.Line, Is.EqualTo(Color.clear));
        Assert.That(s1.Line, Is.EqualTo(Color.clear));
        Assert.That(s2.Line, Is.EqualTo(Color.clear));
        Assert.That(s1.InnerValues, Is.EqualTo(s0.Values));
        Assert.That(s2.InnerValues, Is.EqualTo(s1.Values));

        var labels = (TextMeshProUGUI[])typeof(CountryFormationSheet).GetField("_radarLabels", baseFlags)?.GetValue(sheet);
        Assert.That(labels[1].color, Is.EqualTo((Color)CountryUiKit.Unused));
        Assert.That(labels[2].color, Is.EqualTo((Color)CountryUiKit.Faint));
        Assert.That(labels[3].color, Is.EqualTo((Color)CountryUiKit.Unused));

        var compareRoot = (RectTransform)typeof(CountryFormationSheet).GetField("CompareRoot", baseFlags)?.GetValue(sheet);
        var sheetContent = (RectTransform)typeof(CountryFormationSheet).GetField("Content", baseFlags)?.GetValue(sheet);
        var compareCorners = new Vector3[4];
        var contentCorners = new Vector3[4];
        compareRoot.GetWorldCorners(compareCorners);
        sheetContent.GetWorldCorners(contentCorners);
        Assert.That(contentCorners[2].x, Is.LessThanOrEqualTo(compareCorners[0].x + 0.01f));
        Assert.That(compareRoot.Find("Legend"), Is.Not.Null);
        sheet.Close();
    }

    [Test]
    public void AddButtonsRespondOnlyInsideCircle()
    {
        OpenMembers();
        var raycaster = _hud.GetComponent<GraphicRaycaster>();
        var empty = Field<Button>(_view, "_empty");
        var emptyCircle = (RectTransform)empty.transform.Find("Plus");
        Assert.That(HitButton(emptyCircle.TransformPoint(emptyCircle.rect.center)), Is.EqualTo(empty));
        Assert.That(HitButton(emptyCircle.TransformPoint(new Vector3(emptyCircle.rect.xMin + 2, emptyCircle.rect.yMin + 2))), Is.Null);
        Assert.That(HitButton(empty.transform.Find("Label").position), Is.Null);

        AddFirstMember();
        var add = Field<Button>(_view, "_add");
        var addCircle = (RectTransform)add.transform.Find("Plus");
        Assert.That(HitButton(addCircle.TransformPoint(addCircle.rect.center)), Is.EqualTo(add));
        Assert.That(HitButton(addCircle.TransformPoint(new Vector3(addCircle.rect.xMin + 2, addCircle.rect.yMin + 2))), Is.Null);
        Assert.That(HitButton(add.transform.Find("Label").position), Is.Null);

        Button HitButton(Vector3 worldPoint)
        {
            var screenPoint = _camera.WorldToScreenPoint(worldPoint);
            var graphics = _hud.GetComponentsInChildren<Graphic>(false);
            for (int i = graphics.Length - 1; i >= 0; i--)
            {
                var g = graphics[i];
                if (!g.raycastTarget) continue;
                if (!RectTransformUtility.RectangleContainsScreenPoint(g.rectTransform, screenPoint, _camera)) continue;
                if (!g.Raycast(screenPoint, _camera)) continue;
                return g.GetComponentInParent<Button>();
            }
            return null;
        }
    }

    [Test]
    public void DetailSkillsListShowsLearnedAndBasicSkillsWithWeaponMatchesFirst()
    {
        int shield = Enumerable.Range(0, _roster.WeaponCount)
            .First(i => _roster.Weapon(i).Kind == WeaponKind.Shield && _roster.TryEquip(0, i));
        Assert.That(shield, Is.GreaterThanOrEqualTo(0));
        OpenMembers();
        AddFirstMember();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        typeof(CountryFormationView).GetField("_selected", flags)?.SetValue(_view, 0);
        typeof(CountryFormationView).GetMethod("Refresh", flags)?.Invoke(_view, null);

        var skillsRoot = Field<RectTransform>(_view, "_skills");
        Assert.That(skillsRoot.gameObject.activeSelf, Is.True);
        Assert.That(skillsRoot.Find("Caption").GetComponent<TextMeshProUGUI>().text, Is.EqualTo("習得スキル"));

        var skillLines = Field<System.Collections.IList>(_view, "_skillLines");
        var activeLines = Enumerable.Range(0, skillLines.Count)
            .Select(i => skillLines[i])
            .Where(line => Field<Button>(line, "Button").gameObject.activeSelf)
            .ToArray();
        Assert.That(activeLines.Length, Is.EqualTo(CountryRoster.BasicSkills.Count));

        var firstName = Field<TextMeshProUGUI>(activeLines[0], "Name");
        var otherName = Field<TextMeshProUGUI>(activeLines[^1], "Name");
        Assert.That(firstName.color, Is.EqualTo((Color)CountryGovernmentTheme.Text));
        Assert.That(otherName.color, Is.EqualTo((Color)CountryUiKit.Faint));

        Field<Button>(activeLines[0], "Button").onClick.Invoke();
        var firstBtn = Field<Button>(activeLines[0], "Button").transform;
        var secondBtn = Field<Button>(activeLines[1], "Button").transform;
        var note = Field<TextMeshProUGUI>(_view, "_skillNote");
        Assert.That(note.gameObject.activeSelf, Is.True);
        Assert.That(note.text, Is.Not.Empty);
        Assert.That(note.transform.GetSiblingIndex(), Is.EqualTo(firstBtn.GetSiblingIndex() + 1));
        Assert.That(secondBtn.GetSiblingIndex(), Is.EqualTo(note.transform.GetSiblingIndex() + 1));
    }

    [Test]
    public void DetailStandingArtFrameDoesNotOverlapInfoUiForAllSoldiers()
    {
        OpenMembers();
        AddFirstMember();
        var flags = Private | BindingFlags.Public;
        var detailScroll = Field<RectTransform>(_view, "_detailScroll");
        var profile = (RectTransform)detailScroll.Find("Profile");
        var info = (RectTransform)profile.Find("Info");
        var artFrame = (RectTransform)profile.Find("ArtFrame");
        Assert.That(info, Is.Not.Null);
        Assert.That(artFrame, Is.Not.Null);
        Assert.That(artFrame.GetComponent<RectMask2D>(), Is.Not.Null);
        var art = (RectTransform)artFrame.Find("StandingArt");

        var pTagRect = (RectTransform)info.Find("Personality");
        var pLabel = pTagRect.Find("Label").GetComponent<TextMeshProUGUI>();
        var nameRect = (RectTransform)info.Find("Name");
        var powerRect = (RectTransform)info.Find("Power");
        var cpBarRect = (RectTransform)info.Find("CPBar");

        var artCorners = new Vector3[4];
        var itemCorners = new Vector3[4];
        foreach (int id in Enumerable.Range(0, _view.Data.Soldiers.Length))
        {
            var soldier = _view.Data.Soldiers[id];
            if (soldier.StandingArt == null) continue;
            typeof(CountryFormationView).GetField("_selected", flags)?.SetValue(_view, id);
            typeof(CountryFormationView).GetMethod("Refresh", flags)?.Invoke(_view, null);
            CountryFormationView.SetPersonality(pLabel, CombatAiPersonalityKind.Reckless);
            Layout();

            artFrame.GetWorldCorners(artCorners);
            float artLeft = artCorners[0].x;
            foreach (var rect in new[] { nameRect, powerRect, pTagRect, cpBarRect })
            {
                rect.GetWorldCorners(itemCorners);
                Assert.That(itemCorners[2].x, Is.LessThanOrEqualTo(artLeft + 0.01f), $"{soldier.Name} {rect.name}");
            }

            var bounds = soldier.StandingArtBounds.width > 0 ? soldier.StandingArtBounds : new Rect(0, 0, 1, 1);
            Assert.That(art.rect.width * bounds.width, Is.LessThanOrEqualTo(artFrame.rect.width + 0.01f), soldier.Name);
        }
    }

    [Test]
    public void DepartureStatusNoticeFitsWithoutVerticalTruncation()
    {
        OpenMembers();
        var status = Field<TextMeshProUGUI>(_panel, "_departureStatus");
        status.ForceMeshUpdate(true, true);
        Assert.That(status.isTextTruncated, Is.False);
        Assert.That(status.textInfo.lineCount, Is.EqualTo(1));
    }

    private sealed class MapLayoutChange : ICanvasElement
    {
        private readonly CountryWorldMapView _map;
        public bool InvokedDuringLayout { get; private set; }
        public Transform transform => _map.transform;
        public MapLayoutChange(CountryWorldMapView map) => _map = map;
        public void Rebuild(CanvasUpdate phase)
        {
            if (phase != CanvasUpdate.Layout) return;
            InvokedDuringLayout = CanvasUpdateRegistry.IsRebuildingLayout();
            _map.Refresh(-1);
        }
        public void LayoutComplete() { }
        public void GraphicUpdateComplete() { }
        public bool IsDestroyed() => _map == null;
    }

    private void OpenMembers() { Field<Button>(_panel, "_next").onClick.Invoke(); Layout(); }
    private void Back() => Field<Button>(_panel, "_back").onClick.Invoke();
    private void AddFirstMember() { _panel.GetType().GetMethod("Choose", Private).Invoke(_panel, new object[] { -1, 0 }); Layout(); }
    private static int ActiveChildren(Transform root) => root.Cast<Transform>().Count(child => child.gameObject.activeSelf);
    private void Layout()
    {
        Canvas.ForceUpdateCanvases(); _camera.Render();
    }
    private PointerEventData Pointer(Vector2 delta) => new(null) { scrollDelta = delta, pointerPressRaycast = new RaycastResult { module = _hud.GetComponent<GraphicRaycaster>() } };
    private static T Field<T>(object target, string name)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
            if (type.GetField(name, Private | BindingFlags.Public) is { } field) return (T)field.GetValue(target);
        throw new MissingFieldException(target.GetType().Name, name);
    }
    private static void Call(object target, string method) => target.GetType().GetMethod(method, Private).Invoke(target, null);
}
