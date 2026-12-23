using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public sealed class CountrySettingsPanel : MonoBehaviour
{
    [SerializeField] private GameObject _window;
    [SerializeField] private TMP_InputField[] _fields;
    [SerializeField] private UnityEngine.UI.Graphic[] _frames;
    [SerializeField] private TextMeshProUGUI _error, _applyLabel;
    [SerializeField] private UnityEngine.UI.Graphic _applyFrame;
    [SerializeField] private UnityEngine.UI.Button _open, _apply, _cancelButton, _close, _dismiss;
    [SerializeField] private UnityEngine.UI.Button _combat;
    [SerializeField] private CountryGovernmentPanel _government;
    [SerializeField] private CountryPersonnelPanel _personnel;
    [SerializeField] private CountryExpeditionPanel _expeditions;
    [SerializeField] private CountryDefensePanel _defense;
    [SerializeField] private UnityEngine.UI.Toggle _raids;
    [SerializeField] private TextMeshProUGUI _raidsLabel;
    private UnityEngine.UI.Button _monthEnd, _enemyFormation;
    private CountryDevEnemyFormationView _enemyFormationView;
    private CountrySlantGraphic _raidTrack, _raidThumb;
    private float _raidThumbT, _raidThumbTarget;
    private bool _raidAnimated;
    private PlayDataManager _resources;
    private DateManager _date;
    private InputAction _escape;
    private GameObject _returnFocus;
    private bool _cameraInput, _comparisonInput;
    public bool IsOpen => _window.activeSelf;
    internal bool IsEnemyFormationOpen => _enemyFormationView != null && _enemyFormationView.IsOpen;
    internal CountryDevEnemyFormationView EnemyFormationView => _enemyFormationView;

    private void Awake()
    {
        _open.onClick.AddListener(Open);
        _apply.gameObject.SetActive(false);
        _combat.onClick.AddListener(PlaytestSceneNavigation.OpenCombat);
        _monthEnd = Instantiate(_combat, _combat.transform.parent);
        _monthEnd.name = "MonthEnd";
        _monthEnd.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
        _monthEnd.onClick.AddListener(AdvanceMonth);
        _monthEnd.GetComponentInChildren<TextMeshProUGUI>().text = "月末に飛ばす";
        _enemyFormation = Instantiate(_combat, _combat.transform.parent);
        _enemyFormation.name = "EnemyFormation";
        _enemyFormation.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
        _enemyFormation.onClick.AddListener(OpenEnemyFormation);
        _enemyFormation.GetComponentInChildren<TextMeshProUGUI>().text = "敵編成を設定";
        PlaceFooter(_cancelButton, 0, 200);
        _cancelButton.GetComponentInChildren<TextMeshProUGUI>().text = "閉じる";
        PlaceFooter(_combat, 216, 272);
        PlaceFooter(_monthEnd, 504, 272);
        PlaceFooter(_enemyFormation, 792, 288);
        SetupRaidSwitch();
        _raids.onValueChanged.AddListener(_ => { RefreshRaids(snap: false); UiSoundPlayer.Play(UiSoundKind.Tab); if (_resources != null) _resources.SetRaidsEnabled(_raids.isOn); });
        foreach (var button in new[] { _cancelButton, _close, _dismiss }) button.onClick.AddListener(Close);
        for (int i = 0; i < _fields.Length; i++)
        {
            int index = i; var field = _fields[i];
            field.onValueChanged.AddListener(_ => { UpdateResource(index); Validate(); });
            field.onSelect.AddListener(_ => Validate());
            field.onDeselect.AddListener(_ => { RestoreInvalid(index); Validate(); });
        }
        _escape = new InputAction("Close settings", InputActionType.Button, "<Keyboard>/escape");
        _escape.performed += _ => Close();
        CountryPopIn.Attach(_window, _window.transform.Find("Panel") as RectTransform, _window.transform.Find("Dim")?.GetComponent<UnityEngine.UI.Graphic>(), addTrim: false);
    }

    private void Start()
    {
        _resources = PlayDataManager.Instance; _date = DateManager.Instance;
        if (_resources == null || _date == null)
        {
            Debug.LogError("CountrySettingsPanel requires PlayDataManager and DateManager.", this);
            enabled = false;
            return;
        }
        if (CountryDevEnemyTestBattle.ConsumeReopenEditor(out string regionId))
            OpenEnemyFormation(regionId);
    }

    public void Open()
    {
        if (!isActiveAndEnabled || _resources == null || IsOpen) return;
        _enemyFormationView?.Close(restoreInput: false);
        _expeditions?.Close();
        _defense?.Close();
        _personnel.Close(); _government.Close(); _government.FacilityPopup?.Close(); _date.Pause();
        _returnFocus = EventSystem.current?.currentSelectedGameObject;
        _cameraInput = _government.CameraControls != null && _government.CameraControls.InputEnabled;
        _comparisonInput = _government.Comparison != null && _government.Comparison.InputEnabled;
        if (_government.CameraControls != null) _government.CameraControls.InputEnabled = false;
        if (_government.Comparison != null) _government.Comparison.InputEnabled = false;
        int[] values = { _resources.Population, _resources.Treasury, _resources.Wood, _resources.Ore };
        for (int i = 0; i < _fields.Length; i++) _fields[i].SetTextWithoutNotify(values[i].ToString(CultureInfo.InvariantCulture));
        _raids.SetIsOnWithoutNotify(_resources.RaidsEnabled);
        RefreshRaids(snap: true);
        _window.SetActive(true);
        var canvas = _window.GetComponent<Canvas>(); canvas.overrideSorting = true; canvas.sortingOrder = 60;
        _escape.Enable(); Validate(); _cancelButton.Select();
        UiSoundPlayer.Play(UiSoundKind.Click);
    }

    internal void OpenEnemyFormation() => OpenEnemyFormation(null);

    internal void OpenEnemyFormation(string regionId)
    {
        if (!isActiveAndEnabled || _expeditions == null || _expeditions.WorldData == null || _expeditions.RosterData == null) return;
        if (!IsOpen && !IsEnemyFormationOpen)
        {
            _expeditions.Close();
            _defense?.Close();
            _personnel?.Close();
            _government?.Close();
            _government?.FacilityPopup?.Close();
            _date?.Pause();
            _returnFocus = EventSystem.current?.currentSelectedGameObject;
            _cameraInput = _government != null && _government.CameraControls != null && _government.CameraControls.InputEnabled;
            _comparisonInput = _government != null && _government.Comparison != null && _government.Comparison.InputEnabled;
            if (_government?.CameraControls != null) _government.CameraControls.InputEnabled = false;
            if (_government?.Comparison != null) _government.Comparison.InputEnabled = false;
        }
        _window.SetActive(false);
        _escape?.Disable();
        EnsureEnemyFormationView();
        _enemyFormationView.Open(regionId);
    }

    private void EnsureEnemyFormationView()
    {
        if (_enemyFormationView != null) return;
        var host = new GameObject("DevEnemyFormation", typeof(RectTransform));
        host.transform.SetParent(transform, false);
        CountryUiKit.Fill((RectTransform)host.transform);
        _enemyFormationView = host.AddComponent<CountryDevEnemyFormationView>();
        var formation = _expeditions.FormationView;
        var font = _applyLabel != null ? _applyLabel.font : null;
        _enemyFormationView.Build(
            new CountryUiKit(font, formation != null ? formation.Rounded : null),
            _expeditions.WorldData,
            _expeditions.RosterData,
            formation != null ? (System.Func<WeaponKind, Sprite>)formation.WeaponIcon : _ => null,
            reopenSettings =>
            {
                if (reopenSettings) ReopenSettingsFromEnemyFormation();
                else RestoreInput();
            });
    }

    private void ReopenSettingsFromEnemyFormation()
    {
        if (_resources == null) return;
        int[] values = { _resources.Population, _resources.Treasury, _resources.Wood, _resources.Ore };
        for (int i = 0; i < _fields.Length; i++) _fields[i].SetTextWithoutNotify(values[i].ToString(CultureInfo.InvariantCulture));
        _raids.SetIsOnWithoutNotify(_resources.RaidsEnabled);
        RefreshRaids(snap: true);
        _window.SetActive(true);
        var canvas = _window.GetComponent<Canvas>(); canvas.overrideSorting = true; canvas.sortingOrder = 60;
        _escape.Enable(); Validate(); _cancelButton.Select();
        UiSoundPlayer.Play(UiSoundKind.Click);
    }

    private static void PlaceFooter(UnityEngine.UI.Button button, float left, float width)
    {
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(left, 0); rect.sizeDelta = new Vector2(width, 112);
        var label = button.GetComponentInChildren<TextMeshProUGUI>();
        label.fontSize = 28;
        label.enableAutoSizing = true;
        label.fontSizeMin = 20;
        label.fontSizeMax = 28;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
    }

    private void SetupRaidSwitch()
    {
        var check = _raids.targetGraphic != null ? _raids.targetGraphic.transform as RectTransform : null;
        if (check == null) return;
        _raids.transition = UnityEngine.UI.Selectable.Transition.None;
        if (_raids.targetGraphic is UnityEngine.UI.Image checkImg) checkImg.color = Color.clear;
        var frame = check.Find("Frame");
        if (frame != null) frame.gameObject.SetActive(false);

        _raidTrack = CountryUiKit.Slant(check, "SwitchTrack", CountryGovernmentTheme.Recess, 12);
        CountryUiKit.Place(_raidTrack.rectTransform, new Vector2(1, .5f), Vector2.zero, new Vector2(136, 60));
        _raidTrack.transform.SetAsFirstSibling();

        if (_raidsLabel != null)
        {
            _raidsLabel.transform.SetParent(_raidTrack.transform, false);
            _raidsLabel.fontSize = 26;
            _raidsLabel.fontStyle = FontStyles.Bold;
            _raidsLabel.alignment = TextAlignmentOptions.Center;
            _raidsLabel.rectTransform.sizeDelta = new Vector2(72, 60);
        }

        _raidThumb = CountryUiKit.Slant(_raidTrack.transform, "Thumb", CountryGovernmentTheme.Face, 10);
        _raidThumb.rectTransform.sizeDelta = new Vector2(58, 48);
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying || !_raidAnimated || _raidTrack == null || !IsOpen) return;
        if (Mathf.Approximately(_raidThumbT, _raidThumbTarget)) return;
        _raidThumbT = Mathf.MoveTowards(_raidThumbT, _raidThumbTarget, Time.unscaledDeltaTime * 12f);
        ApplyRaidSwitch(_raidThumbT);
    }

    private void ApplyRaidSwitch(float t)
    {
        if (_raidTrack == null || _raidThumb == null) return;
        _raidTrack.color = Color.Lerp(CountryGovernmentTheme.Recess, CountryGovernmentTheme.Accent, t);
        _raidThumb.color = Color.Lerp(CountryGovernmentTheme.Face, CountryGovernmentTheme.Paper, t);
        var thumbRect = _raidThumb.rectTransform;
        thumbRect.anchorMin = thumbRect.anchorMax = thumbRect.pivot = new Vector2(t, .5f);
        thumbRect.anchoredPosition = new Vector2(Mathf.Lerp(6f, -6f, t), 0f);
    }

    private void AdvanceMonth()
    {
        Close();
        _date.AdvanceToMonthEnd();
    }

    private bool Validate()
    {
        bool valid = true;
        for (int i = 0; i < _fields.Length; i++)
        {
            bool accepted = int.TryParse(_fields[i].text, NumberStyles.None, CultureInfo.InvariantCulture, out _);
            _frames[i].color = !accepted ? CountryGovernmentTheme.Error : _fields[i].isFocused ? CountryGovernmentTheme.Text : CountryGovernmentTheme.Border;
            valid &= accepted;
        }
        _error.gameObject.SetActive(!valid);
        return valid;
    }

    private void RefreshRaids(bool snap = false)
    {
        bool on = _raids.isOn;
        _raidsLabel.text = on ? "ON" : "OFF";
        _raidsLabel.color = on ? CountryGovernmentTheme.Ink : CountryGovernmentTheme.Muted;
        if (_raidTrack != null)
        {
            CountryUiKit.Place(_raidsLabel.rectTransform, new Vector2(on ? 0 : 1, .5f), Vector2.zero, _raidsLabel.rectTransform.sizeDelta);
            _raidThumbTarget = on ? 1f : 0f;
            if (snap || !Application.isPlaying || !_raidAnimated)
            {
                _raidThumbT = _raidThumbTarget;
                ApplyRaidSwitch(_raidThumbT);
            }
            _raidAnimated = true;
            return;
        }
        _raids.targetGraphic.color = on ? CountryGovernmentTheme.PositiveFace : CountryGovernmentTheme.Recess;
    }

    private void UpdateResource(int index)
    {
        if (_resources == null || !int.TryParse(_fields[index].text, NumberStyles.None, CultureInfo.InvariantCulture, out int value)) return;
        int[] values = { _resources.Population, _resources.Treasury, _resources.Wood, _resources.Ore };
        values[index] = value;
        _resources.SetResources(values[0], values[1], values[2], values[3]);
    }

    private void RestoreInvalid(int index)
    {
        if (_resources == null || int.TryParse(_fields[index].text, NumberStyles.None, CultureInfo.InvariantCulture, out _)) return;
        int[] values = { _resources.Population, _resources.Treasury, _resources.Wood, _resources.Ore };
        _fields[index].SetTextWithoutNotify(values[index].ToString(CultureInfo.InvariantCulture));
    }

    public void Close()
    {
        bool hadEnemyView = IsEnemyFormationOpen;
        if (hadEnemyView) _enemyFormationView.Close(restoreInput: false);
        if (!IsOpen)
        {
            if (hadEnemyView) RestoreInput();
            return;
        }
        _window.SetActive(false); _escape?.Disable();
        UiSoundPlayer.Play(UiSoundKind.Cancel);
        RestoreInput();
    }

    private void RestoreInput()
    {
        if (_government != null && _government.CameraControls != null) _government.CameraControls.InputEnabled = _cameraInput;
        if (_government != null && _government.Comparison != null) _government.Comparison.InputEnabled = _comparisonInput;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_returnFocus != null && _returnFocus.activeInHierarchy ? _returnFocus : null);
    }

    private void OnDisable() => Close();
    private void OnDestroy()
    {
        _open?.onClick.RemoveListener(Open);
        _combat?.onClick.RemoveListener(PlaytestSceneNavigation.OpenCombat);
        _enemyFormation?.onClick.RemoveListener(OpenEnemyFormation);
        _escape?.Dispose();
    }
}
