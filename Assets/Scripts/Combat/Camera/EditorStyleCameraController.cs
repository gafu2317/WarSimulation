using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

public class EditorStyleCameraController : MonoBehaviour
{
    [Header("移動設定 (Movement)")]
    public float moveSpeed = 10f;             // 通常の移動速度
    public float fastMoveMultiplier = 3f;     // Shiftキーを押した時の速度倍率
    public float panSpeed = 0.5f;             // パン（中クリック）の移動速度
    public float scrollSpeed = 20f;           // スクロール時の移動速度

    [Header("回転設定 (Rotation)")]
    public float lookSpeed = 0.2f;            // マウス感度

    private float pitch = 0f;
    private float yaw = 0f;
    private GameObject _touchControlsRoot;
    private GameObject _touchEventSystemObject;
    private readonly List<RectTransform> _touchControlRegions = new();
    private readonly HashSet<int> _touchesStartedOnUi = new();
    private Vector2 _touchLookDelta;
    private Vector2 _touchPanDelta;
    private float _touchZoomDelta;
    private bool _touchLookActive;
    private bool _touchPanActive;
    private bool _hasPreviousTwoTouch;
    private Vector2 _previousTwoTouchCenter;
    private float _previousTwoTouchDistance;

    private void Start()
    {
        Camera camera = GetComponent<Camera>();
        UniversalAdditionalCameraData cameraData = GetComponent<UniversalAdditionalCameraData>();
        if (camera != null && cameraData != null)
        {
            camera.allowMSAA = false;
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.TemporalAntiAliasing;
        }

        SyncStateFromTransform();
    }

    private void OnEnable()
    {
        EnhancedTouchSupport.Enable();
    }

    private void OnDisable()
    {
        EnhancedTouchSupport.Disable();
        ResetTouchInput();
        if (_touchControlsRoot != null)
        {
            _touchControlsRoot.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (_touchControlsRoot != null)
        {
            Destroy(_touchControlsRoot);
        }

        if (_touchEventSystemObject != null)
        {
            Destroy(_touchEventSystemObject);
        }
    }

    public void SyncStateFromTransform()
    {
        Vector3 angles = transform.eulerAngles;
        pitch = angles.x > 180f ? angles.x - 360f : angles.x;
        yaw = angles.y > 180f ? angles.y - 360f : angles.y;
    }

    private void Update()
    {
        UpdateTouchControls();
        if (CombatAudioSettingsView.IsOpen) return;
        ReadTouchInput();
        HandleRotationAndMovement();
        HandlePanning();
        HandleZoom();
    }

    /// <summary>
    /// 右クリックによる視点移動とWASD移動
    /// </summary>
    private void HandleRotationAndMovement()
    {
        Mouse mouse = Mouse.current;
        bool mouseLookActive = mouse != null && mouse.rightButton.isPressed;
        Keyboard keyboard = Keyboard.current;
        Vector3 moveDirection = Vector3.zero;
        bool keyboardMoveActive = false;
        if (keyboard != null)
        {
            if (keyboard.wKey.isPressed) moveDirection += Vector3.forward;
            if (keyboard.sKey.isPressed) moveDirection += Vector3.back;
            if (keyboard.aKey.isPressed) moveDirection += Vector3.left;
            if (keyboard.dKey.isPressed) moveDirection += Vector3.right;
            if (keyboard.eKey.isPressed) moveDirection += Vector3.up;
            if (keyboard.qKey.isPressed) moveDirection += Vector3.down;
            keyboardMoveActive = moveDirection != Vector3.zero;
        }

        bool touchStickActive = false;
        if (Touchscreen.current != null && Gamepad.current != null)
        {
            Vector2 stickInput = Gamepad.current.leftStick.ReadValue();
            touchStickActive = stickInput.sqrMagnitude > 0.0001f;
            moveDirection += new Vector3(stickInput.x, 0f, stickInput.y);
        }

        bool touchInputAvailable = Touchscreen.current != null;
        bool movementActive = mouseLookActive || _touchLookActive ||
            (touchInputAvailable && (keyboardMoveActive || touchStickActive));
        if (!movementActive) return;

        if (_touchLookActive || mouseLookActive)
        {
            Vector2 lookDelta = _touchLookActive ? _touchLookDelta : mouse.delta.ReadValue();
            yaw += lookDelta.x * lookSpeed;
            pitch -= lookDelta.y * lookSpeed;
            pitch = Mathf.Clamp(pitch, -90f, 90f);
            transform.eulerAngles = new Vector3(pitch, yaw, 0f);
        }

        float currentSpeed = moveSpeed;
        if (keyboard != null && keyboard.leftShiftKey.isPressed)
        {
            currentSpeed *= fastMoveMultiplier;
        }

        if (moveDirection != Vector3.zero)
        {
            transform.Translate(moveDirection.normalized * currentSpeed * Time.deltaTime, Space.Self);
        }
    }

    /// <summary>
    /// 中クリックによるパン（平行移動）
    /// </summary>
    private void HandlePanning()
    {
        if (_touchPanActive)
        {
            ApplyPan(_touchPanDelta);
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.middleButton.isPressed) return;
        ApplyPan(mouse.delta.ReadValue());
    }

    /// <summary>
    /// マウスホイールによるズーム（前後移動）
    /// </summary>
    private void HandleZoom()
    {
        if (_touchZoomDelta != 0f)
        {
            ApplyZoom(Mathf.Sign(_touchZoomDelta));
            return;
        }

        if (IsPointerOverUi()) return;

        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        float scrollValue = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scrollValue) <= 0.01f) return;

        ApplyZoom(Mathf.Sign(scrollValue));
    }

    private void ApplyPan(Vector2 delta)
    {
        Vector3 panDirection = new Vector3(-delta.x, -delta.y, 0f);
        transform.Translate(panDirection * panSpeed * Time.deltaTime, Space.Self);
    }

    private void ApplyZoom(float direction)
    {
        transform.Translate(Vector3.forward * direction * scrollSpeed * Time.deltaTime, Space.Self);
    }

    private void ReadTouchInput()
    {
        _touchLookActive = false;
        _touchPanActive = false;
        _touchLookDelta = Vector2.zero;
        _touchPanDelta = Vector2.zero;
        _touchZoomDelta = 0f;

        if (Touchscreen.current == null)
        {
            ResetTouchGestureState();
            return;
        }

        int worldTouchCount = 0;
        Touch firstTouch = default;
        Touch secondTouch = default;

        foreach (Touch touch in Touch.activeTouches)
        {
            if (!IsWorldTouch(touch)) continue;

            if (worldTouchCount == 0) firstTouch = touch;
            else if (worldTouchCount == 1) secondTouch = touch;
            worldTouchCount++;
        }

        if (worldTouchCount == 1)
        {
            _touchLookActive = true;
            _touchLookDelta = firstTouch.delta;
            ResetTouchGestureState();
            return;
        }

        if (worldTouchCount < 2)
        {
            ResetTouchGestureState();
            return;
        }

        Vector2 center = (firstTouch.screenPosition + secondTouch.screenPosition) * 0.5f;
        float distance = Vector2.Distance(firstTouch.screenPosition, secondTouch.screenPosition);
        if (_hasPreviousTwoTouch)
        {
            _touchPanActive = true;
            _touchPanDelta = center - _previousTwoTouchCenter;
            _touchZoomDelta = distance - _previousTwoTouchDistance;
        }

        _previousTwoTouchCenter = center;
        _previousTwoTouchDistance = distance;
        _hasPreviousTwoTouch = true;
    }

    private bool IsWorldTouch(Touch touch)
    {
        if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
        {
            if (IsTouchOverUi(touch))
            {
                _touchesStartedOnUi.Add(touch.touchId);
                return false;
            }

            _touchesStartedOnUi.Remove(touch.touchId);
        }

        if (_touchesStartedOnUi.Contains(touch.touchId)) return false;
        return touch.phase != UnityEngine.InputSystem.TouchPhase.Ended
            && touch.phase != UnityEngine.InputSystem.TouchPhase.Canceled;
    }

    private bool IsTouchOverUi(Touch touch)
    {
        for (int i = 0; i < _touchControlRegions.Count; i++)
        {
            if (RectTransformUtility.RectangleContainsScreenPoint(
                    _touchControlRegions[i], touch.screenPosition, null))
                return true;
        }

        EventSystem eventSystem = EventSystem.current;
        return eventSystem != null && eventSystem.IsPointerOverGameObject(touch.touchId);
    }

    private void ResetTouchInput()
    {
        ResetTouchGestureState();
        _touchesStartedOnUi.Clear();
    }

    private void ResetTouchGestureState()
    {
        _hasPreviousTwoTouch = false;
        _previousTwoTouchCenter = Vector2.zero;
        _previousTwoTouchDistance = 0f;
    }

    internal void UpdateTouchControls()
    {
        bool touchAvailable = Touchscreen.current != null && !CombatAudioSettingsView.IsOpen
            && !CombatBattleHudView.IsBlockingModalOpen
            && !CombatBattleFlow.IsEnded
            && (PlayDataManager.Instance?.Battle == null || CombatBattleFlow.IsRunning);
        if (!touchAvailable)
        {
            if (_touchControlsRoot != null) _touchControlsRoot.SetActive(false);
            return;
        }

        if (_touchControlsRoot == null)
        {
            CreateTouchControls();
        }

        _touchControlsRoot.SetActive(true);
    }

    private void CreateTouchControls()
    {
        EnsureTouchEventSystem();

        _touchControlsRoot = new GameObject(
            "CameraTouchControls",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        _touchControlsRoot.SetActive(false);

        Canvas canvas = _touchControlsRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;

        CanvasScaler scaler = _touchControlsRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0f;

        CreateTouchStick(new Vector2(116f, 116f));
        CreateTouchKey("Q", "▼ 下降", "q", new Vector2(224f, 32f), new Vector2(104f, 84f));
        CreateTouchKey("Shift", "高速", "leftShift", new Vector2(338f, 32f), new Vector2(96f, 84f));
        CreateTouchKey("E", "▲ 上昇", "e", new Vector2(444f, 32f), new Vector2(104f, 84f));
        foreach (var rect in _touchControlRegions) CountrySafeArea.Track(rect);
    }

    private void CreateTouchStick(Vector2 position)
    {
        var baseObject = new GameObject("MoveStickBase", typeof(RectTransform), typeof(CountryCircleGraphic));
        baseObject.transform.SetParent(_touchControlsRoot.transform, false);
        RectTransform baseRect = baseObject.GetComponent<RectTransform>();
        baseRect.anchorMin = Vector2.zero;
        baseRect.anchorMax = Vector2.zero;
        baseRect.pivot = new Vector2(0.5f, 0.5f);
        baseRect.anchoredPosition = position;
        baseRect.sizeDelta = new Vector2(168f, 168f);
        _touchControlRegions.Add(baseRect);

        var ringGraphic = baseObject.GetComponent<CountryCircleGraphic>();
        ringGraphic.color = new Color(0.12f, 0.16f, 0.22f, 0.56f);
        ringGraphic.raycastTarget = false;

        var innerDisc = new GameObject("InnerRing", typeof(RectTransform), typeof(CountryCircleGraphic));
        var innerRect = innerDisc.GetComponent<RectTransform>();
        innerRect.SetParent(baseRect, false);
        innerRect.anchorMin = new Vector2(0.5f, 0.5f);
        innerRect.anchorMax = new Vector2(0.5f, 0.5f);
        innerRect.sizeDelta = new Vector2(152f, 152f);
        var innerGraphic = innerDisc.GetComponent<CountryCircleGraphic>();
        innerGraphic.Configure(2.5f, false);
        innerGraphic.color = new Color(0.82f, 0.87f, 0.94f, 0.42f);
        innerGraphic.raycastTarget = false;

        AddStickDirection(baseRect, "UpChevron", new Vector2(0f, 58f), 0f);
        AddStickDirection(baseRect, "DownChevron", new Vector2(0f, -58f), 180f);
        AddStickDirection(baseRect, "LeftChevron", new Vector2(-58f, 0f), 90f);
        AddStickDirection(baseRect, "RightChevron", new Vector2(58f, 0f), -90f);

        GameObject stickObject = new GameObject(
            "MoveStick",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(CountryCircleGraphic),
            typeof(OnScreenStick));
        stickObject.SetActive(false);
        stickObject.transform.SetParent(baseRect, false);

        RectTransform rect = stickObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(80f, 80f);

        CountryCircleGraphic knob = stickObject.GetComponent<CountryCircleGraphic>();
        knob.color = new Color(0.86f, 0.90f, 0.96f, 0.72f);

        var knobRimObj = new GameObject("KnobRim", typeof(RectTransform), typeof(CountryCircleGraphic));
        var knobRimRect = knobRimObj.GetComponent<RectTransform>();
        knobRimRect.SetParent(rect, false);
        knobRimRect.anchorMin = knobRimRect.anchorMax = new Vector2(0.5f, 0.5f);
        knobRimRect.sizeDelta = new Vector2(76f, 76f);
        var knobRim = knobRimObj.GetComponent<CountryCircleGraphic>();
        knobRim.Configure(2f, false);
        knobRim.color = new Color(1f, 0.98f, 0.92f, 0.72f);
        knobRim.raycastTarget = false;

        var knobDimpleObj = new GameObject("KnobDimple", typeof(RectTransform), typeof(CountryCircleGraphic));
        var knobDimpleRect = knobDimpleObj.GetComponent<RectTransform>();
        knobDimpleRect.SetParent(rect, false);
        knobDimpleRect.anchorMin = knobDimpleRect.anchorMax = new Vector2(0.5f, 0.5f);
        knobDimpleRect.sizeDelta = new Vector2(26f, 26f);
        var knobDimple = knobDimpleObj.GetComponent<CountryCircleGraphic>();
        knobDimple.Configure();
        knobDimple.color = new Color(0.18f, 0.24f, 0.32f, 0.38f);
        knobDimple.raycastTarget = false;

        OnScreenStick screenStick = stickObject.GetComponent<OnScreenStick>();
        screenStick.controlPath = "<Gamepad>/leftStick";
        screenStick.movementRange = 54f;
        screenStick.behaviour = OnScreenStick.Behaviour.RelativePositionWithStaticOrigin;
        screenStick.useIsolatedInputActions = true;
        stickObject.SetActive(true);
    }

    private static void AddStickDirection(RectTransform parent, string name, Vector2 pos, float rotationZ)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(UiOrnamentGraphic));
        var rt = obj.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(14f, 14f);
        rt.localEulerAngles = new Vector3(0f, 0f, rotationZ);
        var chev = obj.GetComponent<UiOrnamentGraphic>();
        chev.Configure(UiOrnamentGraphic.OrnamentShape.Chevron);
        chev.color = new Color(0.84f, 0.90f, 0.96f, 0.42f);
        chev.raycastTarget = false;
    }

    private void CreateTouchKey(
        string objectName,
        string displayLabel,
        string keyPath,
        Vector2 position,
        Vector2 size = default)
    {
        if (size == default) size = new Vector2(88f, 84f);

        GameObject keyObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button),
            typeof(OnScreenButton));
        keyObject.SetActive(false);
        keyObject.transform.SetParent(_touchControlsRoot.transform, false);

        RectTransform rect = keyObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        _touchControlRegions.Add(rect);

        Image background = keyObject.GetComponent<Image>();
        CombatHudTheme.ApplyRoundedFill(background, CombatHudTheme.Surface);
        CombatHudTheme.EnsureBorderFrame(rect, CombatHudTheme.BorderQuiet);

        Button button = keyObject.GetComponent<Button>();
        button.targetGraphic = background;
        CombatHudTheme.StyleButton(button);
        button.GetComponent<UiButtonMotion>()?.SetSoundEnabled(false);
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        TMP_FontAsset font = CombatAudioPlayer.Existing?.Settings?.Font
            ?? FindAnyObjectByType<TMP_Text>(FindObjectsInactive.Include)?.font;

        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(keyObject.transform, false);
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(4f, 4f);
        labelRect.offsetMax = new Vector2(-4f, -4f);

        TextMeshProUGUI text = labelObject.GetComponent<TextMeshProUGUI>();
        text.font = font;
        if (font != null) text.fontSharedMaterial = font.material;
        text.text = displayLabel;
        text.enableAutoSizing = true;
        text.fontSizeMin = 16f;
        text.fontSizeMax = 21f;
        text.fontSize = 21f;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.color = CombatHudTheme.TextPrimary;
        text.raycastTarget = false;

        OnScreenButton screenButton = keyObject.GetComponent<OnScreenButton>();
        screenButton.controlPath = $"<Keyboard>/{keyPath}";
        keyObject.SetActive(true);
    }

    private void EnsureTouchEventSystem()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            _touchEventSystemObject = new GameObject(
                "CameraTouchEventSystem",
                typeof(EventSystem),
                typeof(InputSystemUIInputModule));
            return;
        }

        if (eventSystem.GetComponent<InputSystemUIInputModule>() != null) return;

        BaseInputModule[] inputModules = eventSystem.GetComponents<BaseInputModule>();
        for (int i = 0; i < inputModules.Length; i++)
        {
            inputModules[i].enabled = false;
        }

        eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
    }

    private static bool IsPointerOverUi()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null) return false;
        if (eventSystem.IsPointerOverGameObject()) return true;
        return Mouse.current != null && eventSystem.IsPointerOverGameObject(Mouse.current.deviceId);
    }
}
