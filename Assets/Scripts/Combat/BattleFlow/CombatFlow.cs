using System;
using System.Collections.Generic;
using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using WarSimulation.Combat.Map;

public sealed class CombatFlow : MonoBehaviour
{
    private static readonly float[] BattleSpeedOptions = { 1f, 2f, 4f };
    private static readonly Vector3 LowSideCameraPosition = new Vector3(30f, 20f, -10f);
    private static readonly Vector3 HighSideCameraPosition = new Vector3(30f, 20f, 70f);

    [SerializeField] private CombatCharacterSystem _characterSystem;
    [SerializeField] private CombatBattleFlow _battleFlow;
    [SerializeField] private CombatCharacterSelection _characterSelection;
    [SerializeField] private CombatMapSelectionView _mapSelectionView;
    [SerializeField] private CombatMapSystem _mapSystem;
    [SerializeField] private GameObject _characterSelectionPanel;
    [SerializeField] private List<GameObject> _battleUiObjects = new();
    [SerializeField] private GameObject _resultPanel;
    [SerializeField] private TMP_Text _resultTitle;
    [SerializeField] private Button _backToSelectionButton;

    private readonly List<Character> _allyCandidates = new();
    private readonly List<Character> _enemies = new();
    private readonly List<ScriptableObject> _countryBattleAssets = new();
    private CountryBattle _countryBattle;
    private CountryDevEnemyTestBattle _devTestBattle;
    private double _countryBattleEndAt;
    private bool _countryBattleTimedOut;
    private CombatBattleResultRecorder _battleResultRecorder;
    private CombatBattleResultView _battleResultView;
    private CombatBattleHudView _battleHudView;
    private CombatPartyMemberView _weaponIconSource;
    private float _selectedBattleSpeed = 1f;
    private bool _isPaused;
    private bool _mapModalOpen;
    private CombatPlayerMagicSystem _playerMagicSystem;
    private sealed class PlayerMagicCast
    {
        public Coroutine Routine;
        public long VisualId;
    }
    private readonly List<PlayerMagicCast> _playerMagicCasts = new();
    private bool _rockNavigationUpdating;
    private EditorStyleCameraController _placementCamera;
    private bool _placementCameraWasEnabled;
    public CombatRockPlacement? ConfirmedRockPlacement => _battleHudView != null
        ? _battleHudView.ConfirmedRockPlacement : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneActivation()
    {
        SceneManager.sceneLoaded -= ActivateCombatCanvases;
        SceneManager.sceneLoaded += ActivateCombatCanvases;
    }

    private static void ActivateCombatCanvases(Scene scene, LoadSceneMode mode)
    {
        CombatFlow[] flows = Resources.FindObjectsOfTypeAll<CombatFlow>();
        for (int i = 0; i < flows.Length; i++)
        {
            CombatFlow flow = flows[i];
            if (flow == null || flow.gameObject.scene != scene) continue;

            Canvas canvas = flow.GetComponentInParent<Canvas>(includeInactive: true);
            if (canvas == null) continue;

            canvas.gameObject.SetActive(true);
            canvas.enabled = true;
            flow.gameObject.SetActive(true);
        }
    }

    private void Start()
    {
        _countryBattle = PlayDataManager.Instance?.Battle;
        _devTestBattle = _countryBattle == null ? CountryDevEnemyTestBattle.Active : null;
        bool isManagedBattle = _countryBattle != null || _devTestBattle != null;
        ResolveDependencies();
        _backToSelectionButton?.onClick.AddListener(ReturnFromResult);
        _battleResultView?.RespectCountryBattleSafeArea();
        if (_countryBattle != null)
        {
            SetCountryResultButton("国へ戻る");
        }
        else if (_devTestBattle != null)
        {
            SetCountryResultButton("敵編成へ戻る");
        }

        if (_characterSystem == null || _battleFlow == null || _mapSystem == null ||
            (!isManagedBattle && (_characterSelection == null || _mapSelectionView == null)))
        {
            if (isManagedBattle) ShowStartFailure("戦闘シーンの準備が整っていない");
            else Debug.LogError($"[{nameof(CombatFlow)}] Required references are not configured.", this);
            enabled = false;
            return;
        }

        CopyCharacters(_characterSystem.AllyCharacters, _allyCandidates);
        CopyCharacters(_characterSystem.EnemyCharacters, _enemies);
        CombatPlaytestDebugSettings.ApplyToScene(showDebugViews: !isManagedBattle);
        EnsureBattleControls();
        _characterSystem.CandidatesReady += OnCandidatesReady;
        _battleFlow.BattleEnded += ShowResult;
        if (_countryBattle != null)
        {
            _battleHudView?.ConfigureCountryBattle(_resultTitle);
            StartCoroutine(StartCountryBattle());
            return;
        }
        if (_devTestBattle != null)
        {
            _battleHudView?.ConfigureCountryBattle(_resultTitle);
            StartCoroutine(StartDevTestBattle());
            return;
        }

        _characterSelection.StonePositionReversedChanged += OnStonePositionReversedChanged;
        _mapSelectionView.SelectionChanged += OnMapSelectionChanged;
        _characterSelection.Initialize(_allyCandidates, _enemies, StartBattle);
        _mapSelectionView.Initialize(_mapSystem.AuthoredMap, _characterSelection.IsStonePositionReversed);
        BeginMapPreparation();
        ShowSelection();
    }

    private void Update()
    {
        if ((_countryBattle == null && _devTestBattle == null) || _battleFlow.State != CombatBattleState.Running) return;
        int remaining = Math.Max(0, (int)Math.Ceiling(_countryBattleEndAt - Time.timeAsDouble));
        _battleHudView?.SetCountryTimeRemaining(remaining);
        if (remaining > 0) return;
        _countryBattleTimedOut = true;
        _battleFlow.EndBattle(_countryBattle != null && _countryBattle.IsDefense ? CombatBattleState.Victory : CombatBattleState.Defeat);
    }

    private void OnDisable()
    {
        ResetRockPlacement();
    }

    private void OnDestroy()
    {
        if (_battleFlow != null)
        {
            _battleFlow.BattleEnded -= ShowResult;
        }
        if (_characterSystem != null)
            _characterSystem.CandidatesReady -= OnCandidatesReady;

        if (_characterSelection != null)
        {
            _characterSelection.StonePositionReversedChanged -= OnStonePositionReversedChanged;
        }

        if (_mapSelectionView != null)
        {
            _mapSelectionView.SelectionChanged -= OnMapSelectionChanged;
        }

        _battleResultRecorder?.Clear();
        _battleResultView?.Clear();
        _backToSelectionButton?.onClick.RemoveListener(ReturnFromResult);
        foreach (var asset in _countryBattleAssets) Destroy(asset);
        ClearBattleControlListeners();
        RestoreNormalSpeed();
    }

    private void StartBattle(
        IReadOnlyList<CombatParticipantSetup> selectedAllies,
        IReadOnlyList<CombatParticipantSetup> selectedEnemies)
    {
        ResetRockPlacement();
        var map = _mapSelectionView.SelectedMap;
        bool reversed = _characterSelection.IsStonePositionReversed;
        CombatMapAvailability availability = CombatMapAvailability.Evaluate(map, reversed);
        if (!availability.CanStartBattle)
        {
            _mapSelectionView.ShowFailure(availability.Message);
            RefreshStartAvailability();
            return;
        }

        if (!_mapSystem.IsMapReady(map))
        {
            BeginMapPreparation();
            return;
        }

        _mapSelectionView.ClearFailure();
        _mapSelectionView.SetInteractionEnabled(false);
        _characterSelection.SetExternalStartAllowed(false);
        if (PrepareBattleMap(map, reversed)) BeginBattle(selectedAllies, selectedEnemies);
    }

    private bool PrepareBattleMap(AuthoredMapDefinition map, bool reversed)
    {
        if (!_mapSystem.TryActivatePreparedMap(map, out CombatMapApplyFailure mapFailure))
        {
            ShowStartFailure(MapFailureMessage(mapFailure));
            return false;
        }

        if (!_mapSystem.ResetRuntimeMapState())
        {
            ShowStartFailure("戦闘マップの状態を初期化できませんでした");
            return false;
        }

        if (!_mapSystem.TrySetStonePositionsReversed(reversed))
        {
            ShowStartFailure("魔石位置の反転を適用できませんでした");
            return false;
        }
        ApplyCombatCamera();
        return true;
    }

    private void BeginBattle(IReadOnlyList<CombatParticipantSetup> selectedAllies,
        IReadOnlyList<CombatParticipantSetup> selectedEnemies)
    {
        _characterSystem.SetParticipants(selectedAllies, selectedEnemies);
        _battleResultRecorder?.Begin(
            _characterSystem.AllyCharacters,
            _characterSystem.EnemyCharacters);
        _battleFlow.StartBattleOnCurrentMap();

        if (_battleFlow.State != CombatBattleState.Running)
        {
            ShowStartFailure("戦闘を開始できませんでした");
            return;
        }

        SetVisible(_characterSelectionPanel, false);
        SetBattleUiVisible(true);
        _battleHudView?.SetDebugUiVisible(_countryBattle == null && _devTestBattle == null && CombatPlaytestDebugSettings.UseDebugBattleUi);
        int timeLimit = _countryBattle != null ? _countryBattle.TimeLimitSeconds : _devTestBattle != null ? _devTestBattle.TimeLimitSeconds : 0;
        if (timeLimit > 0)
        {
            _countryBattleEndAt = Time.timeAsDouble + timeLimit;
            _battleHudView?.SetCountryTimeRemaining(timeLimit);
        }
        SetVisible(_resultPanel, false);
        if (_backToSelectionButton != null) _backToSelectionButton.gameObject.SetActive(true);
        SetBattleControlsVisible(true);
        SetPauseMenuVisible(false);
        ApplySelectedBattleSpeed();
    }

    private IEnumerator StartCountryBattle()
    {
        SetVisible(_characterSelectionPanel, false);
        SetBattleUiVisible(false);
        SetVisible(_resultPanel, true);
        if (_backToSelectionButton != null) _backToSelectionButton.gameObject.SetActive(false);
        SetCountryBattleMessage($"{_countryBattle.Region}　戦場を準備中");
        var map = _mapSystem.AuthoredMap;
        var availability = CombatMapAvailability.Evaluate(map, stonePositionsReversed: false, requirePreview: false);
        if (!availability.CanStartBattle)
        {
            ShowStartFailure(availability.Message);
            yield break;
        }

        yield return _mapSystem.PrepareMapAsync(map);
        if (!_mapSystem.IsMapReady(map))
        {
            ShowStartFailure(MapFailureMessage(_mapSystem.PreparationFailure));
            yield break;
        }
        if (!PrepareBattleMap(map, reversed: false)) yield break;

        int allyCount = _countryBattle.Soldiers.Count;
        int enemyCount = CountryBattle.MaxEnemies;
        if (allyCount == 0 || _enemies.Count < enemyCount)
        {
            ShowStartFailure("交戦に必要な部隊を配置できなかった");
            yield break;
        }

        var allies = new List<CombatParticipantSetup>(allyCount);
        foreach (var soldier in _countryBattle.Soldiers)
        {
            var character = allies.Count < _allyCandidates.Count ? _allyCandidates[allies.Count] : _characterSystem.CreateExtraAlly();
            if (character == null)
            {
                ShowStartFailure("出撃する兵士を配置できなかった");
                yield break;
            }
            character.RuntimeDisplayName = soldier.Name;
            character.RuntimeWeaponName = soldier.WeaponName;
            var weapon = CreateCountryWeapon(soldier.Weapon);
            var personality = CombatAiPersonalityProfile.CreateBuiltInProfile(soldier.Personality);
            _countryBattleAssets.Add(personality);
            character.SetLearnedSkillIds(soldier.Skills);
            var bonus = weapon.CreateWeapon();
            var stats = soldier.Stats;
            var adjustments = new Dictionary<CombatStat, int> {
                [CombatStat.HP] = stats.HP - character.Health.MaxHPBeforePersonality,
                [CombatStat.STR] = stats.STR - character.STR - bonus.GetStatBonus(CombatStat.STR),
                [CombatStat.INT] = stats.INT - character.INT - bonus.GetStatBonus(CombatStat.INT),
                [CombatStat.FAI] = stats.FAI - character.FAI - bonus.GetStatBonus(CombatStat.FAI),
                [CombatStat.AGI] = stats.AGI - character.AGI - bonus.GetStatBonus(CombatStat.AGI),
            };
            var follow = soldier.Personality == CombatAiPersonalityKind.Tagalong && allies.Count > 0 ? allies[^1].Character : null;
            allies.Add(new CombatParticipantSetup(character, weapon, personality, tagalongTarget: follow, statAdjustments: adjustments));
        }

        var enemies = new List<CombatParticipantSetup>(enemyCount);
        for (int i = 0; i < enemyCount; i++)
        {
            var enemy = _enemies[i];
            enemy.RuntimeDisplayName = $"敵兵 {i + 1}";
            enemy.SetLearnedSkillIds(_countryBattle.EnemySkills);
            var weapon = CreateCountryWeapon(CountryBattle.EnemyWeapon(i));
            var bonus = weapon.CreateWeapon();
            var adjustments = new Dictionary<CombatStat, int> {
                [CombatStat.HP] = Adjustment(enemy.Health.MaxHPBeforePersonality),
                [CombatStat.STR] = Adjustment(enemy.STR + bonus.GetStatBonus(CombatStat.STR)),
                [CombatStat.INT] = Adjustment(enemy.INT + bonus.GetStatBonus(CombatStat.INT)),
                [CombatStat.FAI] = Adjustment(enemy.FAI + bonus.GetStatBonus(CombatStat.FAI)),
                [CombatStat.AGI] = Adjustment(enemy.AGI + bonus.GetStatBonus(CombatStat.AGI)),
            };
            enemies.Add(new CombatParticipantSetup(enemy, weapon, null, statAdjustments: adjustments));
        }
        BeginBattle(allies, enemies);

        int Adjustment(int value) => _countryBattle.ScaleEnemyStat(value) - value;
    }

    private IEnumerator StartDevTestBattle()
    {
        SetVisible(_characterSelectionPanel, false);
        SetBattleUiVisible(false);
        SetVisible(_resultPanel, true);
        if (_backToSelectionButton != null) _backToSelectionButton.gameObject.SetActive(false);
        SetCountryBattleMessage($"テスト戦闘　{_devTestBattle.RegionName}　戦場を準備中");
        var map = _mapSystem.AuthoredMap;
        var availability = CombatMapAvailability.Evaluate(map, stonePositionsReversed: false, requirePreview: false);
        if (!availability.CanStartBattle)
        {
            ShowStartFailure(availability.Message);
            yield break;
        }

        yield return _mapSystem.PrepareMapAsync(map);
        if (!_mapSystem.IsMapReady(map))
        {
            ShowStartFailure(MapFailureMessage(_mapSystem.PreparationFailure));
            yield break;
        }
        if (!PrepareBattleMap(map, reversed: false)) yield break;

        int allyCount = _devTestBattle.Allies.Count;
        int enemyCount = _devTestBattle.Enemies.Count;
        if (allyCount == 0 || _enemies.Count < enemyCount)
        {
            ShowStartFailure("交戦に必要な部隊を配置できなかった");
            yield break;
        }

        var allies = new List<CombatParticipantSetup>(allyCount);
        for (int i = 0; i < allyCount; i++)
        {
            var character = i < _allyCandidates.Count ? _allyCandidates[i] : _characterSystem.CreateExtraAlly();
            if (character == null)
            {
                ShowStartFailure("テスト味方を配置できなかった");
                yield break;
            }
            allies.Add(BuildDevParticipantSetup(character, _devTestBattle.Allies[i], allies));
        }

        var enemies = new List<CombatParticipantSetup>(enemyCount);
        for (int i = 0; i < enemyCount; i++)
            enemies.Add(BuildDevParticipantSetup(_enemies[i], _devTestBattle.Enemies[i], enemies));

        BeginBattle(allies, enemies);
    }

    private CombatParticipantSetup BuildDevParticipantSetup(
        Character character,
        CountryDevEnemyTestBattle.Participant participant,
        List<CombatParticipantSetup> sideList)
    {
        character.RuntimeDisplayName = participant.Name;
        character.RuntimeWeaponName = participant.WeaponName;
        var weapon = CreateCountryWeapon(participant.Weapon);
        var personality = CombatAiPersonalityProfile.CreateBuiltInProfile(participant.Personality);
        _countryBattleAssets.Add(personality);
        character.SetLearnedSkillIds(participant.Skills);
        var bonus = weapon.CreateWeapon();
        var stats = participant.Stats;
        var adjustments = new Dictionary<CombatStat, int> {
            [CombatStat.HP] = stats.HP - character.Health.MaxHPBeforePersonality,
            [CombatStat.STR] = stats.STR - character.STR - bonus.GetStatBonus(CombatStat.STR),
            [CombatStat.INT] = stats.INT - character.INT - bonus.GetStatBonus(CombatStat.INT),
            [CombatStat.FAI] = stats.FAI - character.FAI - bonus.GetStatBonus(CombatStat.FAI),
            [CombatStat.AGI] = stats.AGI - character.AGI - bonus.GetStatBonus(CombatStat.AGI),
        };
        var follow = participant.Personality == CombatAiPersonalityKind.Tagalong && sideList.Count > 0
            ? sideList[^1].Character
            : null;
        return new CombatParticipantSetup(character, weapon, personality, tagalongTarget: follow, statAdjustments: adjustments);
    }

    private WeaponConfig CreateCountryWeapon(WeaponKind kind)
    {
        var weapon = ScriptableObject.CreateInstance<WeaponConfig>();
        weapon.hideFlags = HideFlags.DontSave;
        weapon.ApplyKindDefaults(kind);
        _countryBattleAssets.Add(weapon);
        return weapon;
    }

    private void SetCountryResultButton(string text)
    {
        var label = _backToSelectionButton?.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = text;
    }

    private void RefreshCameraTouchControls()
    {
        EditorStyleCameraController controller = Camera.main != null
            ? Camera.main.GetComponent<EditorStyleCameraController>()
            : null;
        controller ??= FindAnyObjectByType<EditorStyleCameraController>(FindObjectsInactive.Include);
        controller?.UpdateTouchControls();
    }

    private Sprite ResolveWeaponSprite(WeaponKind kind)
    {
        if (_weaponIconSource == null)
        {
            _weaponIconSource = _battleHudView != null
                ? _battleHudView.GetComponentInChildren<CombatPartyMemberView>(true)
                : null;
            _weaponIconSource ??= FindAnyObjectByType<CombatPartyMemberView>(FindObjectsInactive.Include);
        }

        return _weaponIconSource != null ? _weaponIconSource.GetWeaponSprite(kind) : null;
    }

    private void ReturnFromResult()
    {
        if (_devTestBattle != null)
        {
            if (PlaytestSceneNavigation.IsLoading) return;
            if (PlaytestSceneNavigation.TryReturnFromCountryBattle())
            {
                _backToSelectionButton.interactable = false;
                SetCountryResultButton("移動中…");
                CountryDevEnemyTestBattle.MarkReturnToEditor();
            }
            else if (_resultTitle != null)
                _resultTitle.text = "国へ戻れなかった。もう一度試せる";
            return;
        }
        if (_countryBattle == null) { ShowSelection(); return; }
        if (PlaytestSceneNavigation.IsLoading) return;
        if (PlaytestSceneNavigation.TryReturnFromCountryBattle())
        {
            _backToSelectionButton.interactable = false;
            SetCountryResultButton("移動中…");
            PlayDataManager.Instance?.ReturnFromCountryBattle(_countryBattle);
        }
        else if (_resultTitle != null)
            _resultTitle.text = "国へ戻れなかった。もう一度試せる";
    }

    private void ShowResult(CombatBattleState outcome)
    {
        bool applied = _countryBattle == null ||
            PlayDataManager.Instance?.ResolveCountryBattle(_countryBattle, outcome == CombatBattleState.Victory) == true;
        ResetRockPlacement();
        CombatBattleResult result = _battleResultRecorder?.Complete(outcome);
        _battleResultView?.Show(result, outcome == CombatBattleState.Victory, _countryBattle, ResolveWeaponSprite);

        if (_resultTitle != null)
        {
            _battleResultView?.SetCountryTitleLayout(forMessage: false);
            _resultTitle.textWrappingMode = TextWrappingModes.NoWrap;
            _resultTitle.overflowMode = TextOverflowModes.Overflow;
            var details = new List<string>();
            if (_countryBattle != null) details.Add(_countryBattle.Reward > 0
                ? CombatCountryResultPanel.Outcome(_countryBattle, true) : _countryBattle.Region);
            else if (_devTestBattle != null) details.Add($"テスト戦闘　{_devTestBattle.RegionName}（訓練Lv.{_devTestBattle.TrainingLevel}）");
            if (result != null) details.Add("戦闘時間 " + FormatBattleDuration(result.DurationSeconds));
            if (_countryBattleTimedOut) details.Add("時間切れ");
            _resultTitle.text = applied ? string.Join("　", details) : "戦闘結果を反映できなかった";
        }

        RestoreNormalSpeed();
        SetPauseMenuVisible(false);
        SetVisible(_characterSelectionPanel, false);
        SetBattleUiVisible(false);
        SetBattleControlsVisible(false);
        SetVisible(_resultPanel, true);
        RefreshCameraTouchControls();
        if (_countryBattle != null || _devTestBattle != null) PlaytestSceneNavigation.PreloadCountry();
    }

    private static string FormatBattleDuration(float durationSeconds)
    {
        int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(durationSeconds));
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return string.Format(
            CultureInfo.InvariantCulture,
            "{0}分{1:00}秒",
            minutes,
            seconds);
    }

    private void ShowSelection()
    {
        ShowSelectionInternal(clearMapFailure: true);
    }

    private void ShowSelectionInternal(bool clearMapFailure)
    {
        ResetRockPlacement();
        RestoreNormalSpeed();
        SetPauseMenuVisible(false);
        _battleResultRecorder?.Clear();
        _battleResultView?.Clear();
        if (_mapSystem != null && _mapSystem.CurrentMap != null)
            _battleFlow.AbortBattle();
        _characterSystem.SetParticipants(_allyCandidates, _enemies);
        if (_mapSelectionView != null)
        {
            _mapSelectionView.SetInteractionEnabled(true);
            if (clearMapFailure) _mapSelectionView.ClearFailure();
        }
        bool reversed = _characterSelection != null && _characterSelection.IsStonePositionReversed;
        if (TryApplySelectionStonePositionReversed(reversed))
        {
            ApplyCombatCamera();
        }
        RefreshStartAvailability();
        SetVisible(_characterSelectionPanel, true);
        SetBattleUiVisible(false);
        SetBattleControlsVisible(false);
        SetVisible(_resultPanel, false);
        RefreshCameraTouchControls();
    }

    private void OnStonePositionReversedChanged(bool reversed)
    {
        _mapSelectionView.SetStonePositionsReversed(reversed);
        if (TryApplySelectionStonePositionReversed(reversed))
        {
            ApplyCombatCamera();
        }
        RefreshStartAvailability();
    }

    private void OnMapSelectionChanged()
    {
        ResetRockPlacement();
        _characterSelection.SetStonePositionReversedState(false);
        _mapSelectionView.SetStonePositionsReversed(false);
        BeginMapPreparation();
    }

    private void OnCandidatesReady()
    {
        CopyCharacters(_characterSystem.AllyCharacters, _allyCandidates);
        CopyCharacters(_characterSystem.EnemyCharacters, _enemies);
        if (_countryBattle == null && _devTestBattle == null) _characterSelection.Initialize(_allyCandidates, _enemies, StartBattle);
        RefreshStartAvailability();
    }

    private void RefreshStartAvailability()
    {
        if (_countryBattle != null || _devTestBattle != null || _characterSelection == null || _mapSelectionView == null) return;
        bool ready = _mapSystem != null && _mapSystem.IsMapReady(_mapSelectionView.SelectedMap);
        _characterSelection.SetExternalStartAllowed(_mapSelectionView.CanStartBattle && ready);
    }

    private void BeginMapPreparation()
    {
        if (_mapSystem == null || _mapSelectionView == null) return;
        AuthoredMapDefinition selected = _mapSelectionView.SelectedMap;
        _mapSelectionView.ClearFailure();
        if (selected == null)
        {
            _mapSelectionView.ClearPreparation();
            RefreshStartAvailability();
            return;
        }

        _mapSelectionView.ShowPreparation("マップ準備中です");
        RefreshStartAvailability();
        StartCoroutine(PrepareSelectedMap(selected));
    }

    private IEnumerator PrepareSelectedMap(AuthoredMapDefinition selected)
    {
        yield return _mapSystem.PrepareMapAsync(selected);
        if (_mapSelectionView == null || _mapSelectionView.SelectedMap != selected) yield break;

        _mapSelectionView.ClearPreparation();
        if (!_mapSystem.IsMapReady(selected))
            _mapSelectionView.ShowFailure(MapFailureMessage(_mapSystem.PreparationFailure));
        else if (_mapSystem.TrySetStonePositionsReversed(false))
            ApplyCombatCamera();
        RefreshStartAvailability();
    }

    private void ShowStartFailure(string message)
    {
        if (_countryBattle == null && _devTestBattle == null)
        {
            ShowSelectionInternal(clearMapFailure: false);
            _mapSelectionView.ShowFailure(message);
            return;
        }
        Debug.LogWarning($"{(_devTestBattle != null ? "Dev test" : "Country")} battle could not start: {message}", this);
        SetVisible(_characterSelectionPanel, false);
        SetBattleUiVisible(false);
        SetBattleControlsVisible(false);
        SetVisible(_resultPanel, true);
        RefreshCameraTouchControls();
        if (_backToSelectionButton != null) _backToSelectionButton.gameObject.SetActive(true);
        if (_devTestBattle != null)
        {
            SetCountryBattleMessage("戦場に入れなかった\n敵編成へ戻り、再試行できる");
            return;
        }
        SetCountryBattleMessage("戦場に入れなかった" +
            (_countryBattle.IsDefense ? "\n防衛編成から再出撃できる" : "\n国へ戻り、時間を進めると再試行できる"));
    }

    private void SetCountryBattleMessage(string message)
    {
        if (_resultTitle == null) return;
        _battleResultView?.SetCountryTitleLayout(forMessage: true);
        _resultTitle.textWrappingMode = TextWrappingModes.Normal;
        _resultTitle.text = message;
    }

    private static string MapFailureMessage(CombatMapApplyFailure failure) => failure switch
    {
        CombatMapApplyFailure.MissingDefinition => "戦闘マップが選択されていません",
        CombatMapApplyFailure.MissingSharedConfig => "共通マップ設定がありません",
        CombatMapApplyFailure.MissingBakedMapData => "ベイク済みMapDataを読み込めません",
        CombatMapApplyFailure.MissingBakedNavMesh => "ベイク済みNavMeshを読み込めません",
        CombatMapApplyFailure.MissingBakedRenderData => "シーンのベイク済み3Dがマップと一致しません。再ベイクしてください",
        CombatMapApplyFailure.MissingMapSceneHost => "MapSceneHostが設定されていません",
        CombatMapApplyFailure.RuntimeMapCreationFailed => "ベイク済みMapDataの復元に失敗しました",
        CombatMapApplyFailure.RenderOrNavMeshLoadFailed => "マップ描画またはNavMesh読込に失敗しました",
        CombatMapApplyFailure.MapNotReady => "マップ準備中です",
        CombatMapApplyFailure.MissingBakedRuntimeScene => "ランタイム用マップSceneの再ベイクが必要です",
        CombatMapApplyFailure.BakedRuntimeSceneLoadFailed => "ランタイム用マップSceneを読み込めません",
        _ => "戦闘マップを適用できませんでした",
    };

    private void ApplyCombatCamera()
    {
        Camera camera = Camera.main;
        if (camera == null || _mapSystem == null ||
            !_mapSystem.TryGetMainStonePosition(CombatTeam.Ally, out Vector3 allyStone) ||
            !_mapSystem.TryGetMainStonePosition(CombatTeam.Enemy, out Vector3 enemyStone))
            return;

        Transform origin = _mapSystem.MapOrigin;
        if (origin != null)
        {
            allyStone = origin.InverseTransformPoint(allyStone);
            enemyStone = origin.InverseTransformPoint(enemyStone);
        }

        bool allyOnLowSide = IsAllyOnLowSide(allyStone, enemyStone);
        camera.transform.position = allyOnLowSide ? LowSideCameraPosition : HighSideCameraPosition;
        camera.transform.rotation = Quaternion.Euler(40f, allyOnLowSide ? 0f : 180f, 0f);
        camera.GetComponent<EditorStyleCameraController>()?.SyncStateFromTransform();
    }

    private static bool IsAllyOnLowSide(Vector3 allyStone, Vector3 enemyStone) =>
        allyStone.z < enemyStone.z;

    private bool TryApplySelectionStonePositionReversed(bool reversed)
    {
        ResolveDependencies();
        if (_mapSystem == null || _mapSystem.CurrentMap == null || _mapSelectionView == null) return false;
        if (_mapSelectionView.SelectedMap != _mapSystem.AuthoredMap) return false;
        return _mapSystem.TrySetStonePositionsReversed(reversed);
    }

    private void EnsureBattleControls()
    {
        if (_battleHudView == null)
        {
            _battleHudView = FindKuenBattleHud();
        }

        if (_battleHudView == null)
        {
            Debug.LogWarning($"[{nameof(CombatFlow)}] Kuen battle HUD was not found.", this);
            return;
        }

        _battleHudView.EnsureBuilt();
        if (_mapSystem != null)
        {
            _mapSystem.CurrentMapChanged -= ResetRockPlacement;
            _mapSystem.CurrentMapChanged += ResetRockPlacement;
        }
        _battleHudView.RockPlacementConfirmed -= PlaceRock;
        _battleHudView.RockRemovalRequested -= RemoveRock;
        _battleHudView.RockPlacementRequested -= OpenRockPlacement;
        _battleHudView.RockPlacementConfirmed += PlaceRock;
        _battleHudView.RockRemovalRequested += RemoveRock;
        _battleHudView.RockPlacementRequested += OpenRockPlacement;
        _battleHudView.RockPlacementClosed -= CloseMapModal;
        _battleHudView.RockPlacementClosed += CloseMapModal;
        _battleHudView.PlayerMagicRequested -= OpenPlayerMagic;
        _battleHudView.PlayerMagicRequested += OpenPlayerMagic;
        _battleHudView.PlayerMagicClosed -= CloseMapModal;
        _battleHudView.PlayerMagicClosed += CloseMapModal;
        _battleHudView.PlayerMagicCastRequested -= CastPlayerMagic;
        _battleHudView.PlayerMagicCastRequested += CastPlayerMagic;
        _battleHudView.MenuRequested -= OpenPauseMenu;
        _battleHudView.MenuRequested += OpenPauseMenu;
        _battleHudView.ResumeRequested -= ResumeBattle;
        _battleHudView.ResumeRequested += ResumeBattle;
        _battleHudView.ReturnToSelectionRequested -= ReturnToSelection;
        _battleHudView.ReturnToSelectionRequested += ReturnToSelection;
        _battleHudView.SpeedRequested -= CycleBattleSpeed;
        _battleHudView.SpeedRequested += CycleBattleSpeed;
        RefreshBattleControlLabels();
        SetBattleControlsVisible(false);
    }

    private static CombatBattleHudView FindKuenBattleHud()
    {
        CombatBattleHudView[] huds = FindObjectsByType<CombatBattleHudView>(
            FindObjectsInactive.Include);
        for (int i = 0; i < huds.Length; i++)
        {
            CombatBattleHudView hud = huds[i];
            if (hud != null && hud.transform.Find("ControlPanel") != null)
            {
                return hud;
            }
        }

        return null;
    }

    private bool BeginMapModal()
    {
        if (_mapModalOpen || _rockNavigationUpdating || _battleFlow == null || _battleFlow.State != CombatBattleState.Running ||
            _mapSystem == null || _mapSystem.CurrentMap == null) return false;
        _mapModalOpen = true;
        ApplyEffectiveTimeScale();
        _placementCamera = Camera.main != null ? Camera.main.GetComponent<EditorStyleCameraController>() : null;
        _placementCameraWasEnabled = _placementCamera != null && _placementCamera.enabled;
        if (_placementCamera != null) _placementCamera.enabled = false;
        return true;
    }

    private void OpenRockPlacement(CombatRockShape shape)
    {
        if (BeginMapModal() && !_battleHudView.OpenRockPlacement(shape, _mapSystem, _characterSystem)) CloseMapModal();
    }

    private void OpenPlayerMagic(CombatPlayerMagicKind kind)
    {
        if (BeginMapModal() && !_battleHudView.OpenPlayerMagic(kind, _mapSystem, _characterSystem, editableParameters: _countryBattle == null && _devTestBattle == null))
        {
            CloseMapModal();
        }
    }

    private void CastPlayerMagic(CombatPlayerMagicRequest request)
    {
        if (_battleFlow == null || _battleFlow.State != CombatBattleState.Running || !request.IsValid) return;
        _battleHudView.ShowPlayerMagicCutIn(request.SkillId);
        float seconds = CombatPlayerMagicSettings.CastSeconds(request.SkillId);
        if (seconds <= 0) { ApplyPlayerMagic(request); return; }
        var cast = new PlayerMagicCast { VisualId = SkillVfxRuntimeBridge.BeginPlayerMagicCast(request) };
        _playerMagicCasts.Add(cast);
        cast.Routine = StartCoroutine(CompletePlayerMagicCast(cast, request, seconds));
    }

    private IEnumerator CompletePlayerMagicCast(PlayerMagicCast cast, CombatPlayerMagicRequest request, float seconds)
    {
        yield return new WaitForSeconds(seconds);
        _playerMagicCasts.Remove(cast);
        SkillVfxRuntimeBridge.CancelPlayerMagicCast(cast.VisualId);
        if (_battleFlow != null && _battleFlow.State == CombatBattleState.Running) ApplyPlayerMagic(request);
    }

    private void ApplyPlayerMagic(CombatPlayerMagicRequest request)
    {
        _playerMagicSystem ??= new CombatPlayerMagicSystem(_characterSystem);
        CombatAudioPlayer.Instance?.PlayPlayerMagicSound(request.SkillId);
        List<Character> targets = _playerMagicSystem.Execute(request);
        SkillVfxRuntimeBridge.PlayPlayerMagic(request, targets);
    }

    private void PlaceRock(CombatRockPlacement placement, System.Action<bool, string> completed)
    {
        _rockNavigationUpdating = true;
        ApplyEffectiveTimeScale();
        if (!_mapSystem.TryPlaceRuntimeRock(placement, _characterSystem, (success, error) =>
            {
                _rockNavigationUpdating = false;
                completed(success, error);
                ApplyEffectiveTimeScale();
            }, out string failure))
        {
            _rockNavigationUpdating = false;
            completed(false, failure);
            ApplyEffectiveTimeScale();
        }
    }

    private void RemoveRock() => _mapSystem?.RemoveRuntimeRock();

    private void CloseMapModal()
    {
        if (!_mapModalOpen) return;
        _mapModalOpen = false;
        if (_placementCamera != null) _placementCamera.enabled = _placementCameraWasEnabled;
        _placementCamera = null;
        ApplyEffectiveTimeScale();
    }

    private void ResetRockPlacement()
    {
        foreach (PlayerMagicCast cast in _playerMagicCasts)
        {
            if (cast.Routine != null) StopCoroutine(cast.Routine);
            SkillVfxRuntimeBridge.CancelPlayerMagicCast(cast.VisualId);
        }
        _playerMagicCasts.Clear();
        _mapSystem?.RemoveRuntimeRock();
        _playerMagicSystem?.Clear();
        _rockNavigationUpdating = false;
        _battleHudView?.ResetRockPlacement();
        CloseMapModal();
    }

    private void SetBattleSpeed(float speed)
    {
        _selectedBattleSpeed = speed;
        _isPaused = false;
        ApplyEffectiveTimeScale();
        RefreshBattleControlLabels();
    }

    private void CycleBattleSpeed()
    {
        if (_battleFlow == null || _battleFlow.State != CombatBattleState.Running || _isPaused || _mapModalOpen) return;

        int currentIndex = System.Array.IndexOf(BattleSpeedOptions, _selectedBattleSpeed);
        int nextIndex = currentIndex >= 0 ? (currentIndex + 1) % BattleSpeedOptions.Length : 0;
        SetBattleSpeed(BattleSpeedOptions[nextIndex]);
    }

    private void OpenPauseMenu()
    {
        if (_battleFlow == null || _battleFlow.State != CombatBattleState.Running || _isPaused || _mapModalOpen) return;

        _isPaused = true;
        ApplyEffectiveTimeScale();
        SetPauseMenuVisible(true);
    }

    private void ResumeBattle()
    {
        if (!_isPaused || _mapModalOpen) return;

        _isPaused = false;
        SetPauseMenuVisible(false);
        ApplyEffectiveTimeScale();
    }

    private void ReturnToSelection()
    {
        if (_countryBattle != null && _battleHudView != null && _battleFlow != null && _battleFlow.State == CombatBattleState.Running)
        {
            bool wasPaused = _isPaused;
            if (!wasPaused)
            {
                _isPaused = true;
                ApplyEffectiveTimeScale();
            }

            _battleHudView.ConfirmRetreat(
                onConfirm: () =>
                {
                    SetPauseMenuVisible(false);
                    _battleFlow.EndBattle(CombatBattleState.Defeat);
                },
                onCancel: () =>
                {
                    if (!wasPaused)
                    {
                        _isPaused = false;
                        ApplyEffectiveTimeScale();
                    }
                });
            return;
        }

        SetPauseMenuVisible(false);
        if (_devTestBattle != null) _battleFlow.EndBattle(CombatBattleState.Defeat);
        else if (_countryBattle != null) _battleFlow.EndBattle(CombatBattleState.Defeat);
        else ShowSelection();
    }

    private void ApplySelectedBattleSpeed()
    {
        _isPaused = false;
        ApplyEffectiveTimeScale();
        RefreshBattleControlLabels();
    }

    private void ApplyEffectiveTimeScale()
    {
        if (_battleFlow != null && _battleFlow.State == CombatBattleState.Running)
        {
            Time.timeScale = _isPaused || _mapModalOpen || _rockNavigationUpdating ? 0f : _selectedBattleSpeed;
            return;
        }

        Time.timeScale = 1f;
    }

    private void RestoreNormalSpeed()
    {
        _isPaused = false;
        Time.timeScale = 1f;
        RefreshBattleControlLabels();
    }

    private void RefreshBattleControlLabels()
    {
        _battleHudView?.SetSpeedLabel(_selectedBattleSpeed);
    }

    private void SetBattleControlsVisible(bool visible)
    {
        _battleHudView?.SetControlsVisible(visible);
    }

    private void SetPauseMenuVisible(bool visible)
    {
        _battleHudView?.SetMenuVisible(visible);
    }

    private void ClearBattleControlListeners()
    {
        if (_mapSystem != null) _mapSystem.CurrentMapChanged -= ResetRockPlacement;
        if (_battleHudView == null)
        {
            return;
        }

        _battleHudView.RockPlacementConfirmed -= PlaceRock;
        _battleHudView.RockRemovalRequested -= RemoveRock;
        _battleHudView.RockPlacementRequested -= OpenRockPlacement;
        _battleHudView.RockPlacementClosed -= CloseMapModal;
        _battleHudView.PlayerMagicRequested -= OpenPlayerMagic;
        _battleHudView.PlayerMagicClosed -= CloseMapModal;
        _battleHudView.PlayerMagicCastRequested -= CastPlayerMagic;
        _battleHudView.MenuRequested -= OpenPauseMenu;
        _battleHudView.ResumeRequested -= ResumeBattle;
        _battleHudView.ReturnToSelectionRequested -= ReturnToSelection;
        _battleHudView.SpeedRequested -= CycleBattleSpeed;
    }

    private void ResolveDependencies()
    {
        CombatSceneContext context = CombatSceneContext.Instance;
        _characterSystem ??= context != null ? context.CharacterSystem : null;
        _battleFlow ??= context != null ? context.BattleFlow : null;
        _mapSystem ??= context != null ? context.MapSystem : null;
        _battleResultRecorder ??= GetComponent<CombatBattleResultRecorder>();
        _battleResultRecorder ??= gameObject.AddComponent<CombatBattleResultRecorder>();
        if (_resultPanel != null)
        {
            _battleResultView ??= _resultPanel.GetComponent<CombatBattleResultView>();
            _battleResultView ??= _resultPanel.AddComponent<CombatBattleResultView>();
            _battleResultView.EnsureBuilt();
        }
        if (_countryBattle == null && _mapSelectionView == null && _characterSelectionPanel != null)
            _mapSelectionView = _characterSelectionPanel.GetComponentInChildren<CombatMapSelectionView>(true);
        _characterSystem ??= FindAnyObjectByType<CombatCharacterSystem>();
        _battleFlow ??= FindAnyObjectByType<CombatBattleFlow>();
        _mapSystem ??= FindAnyObjectByType<CombatMapSystem>();
    }

    private static void CopyCharacters(List<Character> source, List<Character> destination)
    {
        destination.Clear();
        if (source == null) return;

        for (int i = 0; i < source.Count; i++)
        {
            Character character = source[i];
            if (character != null && !destination.Contains(character))
            {
                destination.Add(character);
            }
        }
    }

    private static void SetVisible(GameObject target, bool visible)
    {
        if (target != null)
        {
            target.SetActive(visible);
        }
    }

    private void SetBattleUiVisible(bool visible)
    {
        for (int i = 0; i < _battleUiObjects.Count; i++)
        {
            SetVisible(_battleUiObjects[i], visible);
        }
    }
}
