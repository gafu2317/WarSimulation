using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class CombatCharacterFocusMarker : MonoBehaviour
{
    private const string OverlayCanvasName = "CombatFocusMarkerOverlayCanvas";
    private static readonly Color MarkerColor = CombatHudTheme.FocusBorder;
    private static readonly Color InnerMarkerColor = new(1f, 0.94f, 0.66f, 0.88f);
    private static readonly Color GlowColor = new(1f, 0.84f, 0.28f, 0.14f);
    private const float ScreenSizePixels = 68f;
    private const float HeightOffset = 0.05f;
    private const int OverlaySortingOrder = 100;

    private static Canvas s_overlayCanvas;
    private static RectTransform s_overlayCanvasRect;

    private Character _character;
    private RectTransform _markerRect;
    private RectTransform _innerRingRect;

    public static void EnsureFor(Character character)
    {
        if (character == null)
        {
            return;
        }

        CombatCharacterFocusMarker marker = character.GetComponent<CombatCharacterFocusMarker>();
        if (marker == null)
        {
            marker = character.gameObject.AddComponent<CombatCharacterFocusMarker>();
        }

        marker.Refresh();
    }

    private void Awake()
    {
        _character = GetComponent<Character>();
        CombatPartyFocus.Changed += Refresh;
        EnsureBuilt();
        Refresh();
    }

    private void OnDestroy()
    {
        CombatPartyFocus.Changed -= Refresh;
        if (_markerRect != null)
        {
            Destroy(_markerRect.gameObject);
            _markerRect = null;
        }
    }

    private void LateUpdate()
    {
        if (_markerRect == null)
        {
            return;
        }

        bool selected = _character != null && _character == CombatPartyFocus.Selected;
        if (!selected)
        {
            if (_markerRect.gameObject.activeSelf)
            {
                _markerRect.gameObject.SetActive(false);
            }

            return;
        }

        Camera camera = Camera.main;
        if (camera == null || s_overlayCanvasRect == null)
        {
            return;
        }

        Vector3 worldPosition = transform.position + Vector3.up * HeightOffset;
        Vector3 screenPoint = camera.WorldToScreenPoint(worldPosition);
        if (screenPoint.z <= 0f)
        {
            if (_markerRect.gameObject.activeSelf)
            {
                _markerRect.gameObject.SetActive(false);
            }

            return;
        }

        if (!_markerRect.gameObject.activeSelf)
        {
            _markerRect.gameObject.SetActive(true);
        }

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                s_overlayCanvasRect,
                screenPoint,
                null,
                out Vector2 localPoint))
        {
            _markerRect.anchoredPosition = localPoint;
        }

        float screenScale = Mathf.Clamp(Screen.height / 1170f, 0.65f, 1.5f);
        float pulse = 1f + 0.075f * Mathf.Sin(Time.unscaledTime * 4.2f);
        _markerRect.localScale = Vector3.one * (screenScale * pulse);
        if (_innerRingRect != null)
        {
            _innerRingRect.localEulerAngles = new Vector3(0f, 0f, -Time.unscaledTime * 36f);
        }
    }

    private void Refresh()
    {
        EnsureBuilt();
        bool visible = _character != null && _character == CombatPartyFocus.Selected;
        if (_markerRect != null)
        {
            _markerRect.gameObject.SetActive(visible);
        }
    }

    private void EnsureBuilt()
    {
        if (_markerRect != null)
        {
            return;
        }

        EnsureOverlayCanvas();
        if (s_overlayCanvasRect == null)
        {
            return;
        }

        var root = new GameObject("FocusMarker", typeof(RectTransform));
        root.transform.SetParent(s_overlayCanvasRect, worldPositionStays: false);
        _markerRect = root.GetComponent<RectTransform>();
        _markerRect.anchorMin = new Vector2(0.5f, 0.5f);
        _markerRect.anchorMax = new Vector2(0.5f, 0.5f);
        _markerRect.pivot = new Vector2(0.5f, 0.5f);
        _markerRect.sizeDelta = new Vector2(ScreenSizePixels, ScreenSizePixels);
        _markerRect.anchoredPosition = Vector2.zero;

        CreateCircleLayer(root.transform, "CenterGlow", 14f, stroke: 0f, dashed: false, GlowColor);
        CreateCircleLayer(root.transform, "OuterRing", 0f, stroke: 4f, dashed: false, MarkerColor);
        _innerRingRect = CreateCircleLayer(root.transform, "InnerRing", 9f, stroke: 2.5f, dashed: true, InnerMarkerColor);
    }

    private static RectTransform CreateCircleLayer(
        Transform parent,
        string name,
        float inset,
        float stroke,
        bool dashed,
        Color color)
    {
        var layer = new GameObject(name, typeof(RectTransform), typeof(CountryCircleGraphic));
        layer.transform.SetParent(parent, worldPositionStays: false);
        var rect = (RectTransform)layer.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
        var circle = layer.GetComponent<CountryCircleGraphic>();
        circle.raycastTarget = false;
        circle.color = color;
        circle.Configure(stroke: stroke, dashed: dashed);
        return rect;
    }

    private static void EnsureOverlayCanvas()
    {
        if (s_overlayCanvas != null && s_overlayCanvasRect != null)
        {
            return;
        }

        GameObject existing = GameObject.Find(OverlayCanvasName);
        if (existing != null)
        {
            s_overlayCanvas = existing.GetComponent<Canvas>();
            s_overlayCanvasRect = existing.GetComponent<RectTransform>();
            if (s_overlayCanvas != null && s_overlayCanvasRect != null)
            {
                s_overlayCanvas.sortingOrder = OverlaySortingOrder;
                return;
            }
        }

        var canvasObject = new GameObject(OverlayCanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        s_overlayCanvas = canvasObject.GetComponent<Canvas>();
        s_overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        s_overlayCanvas.sortingOrder = OverlaySortingOrder;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;
        scaler.referencePixelsPerUnit = 100f;

        s_overlayCanvasRect = canvasObject.GetComponent<RectTransform>();
        s_overlayCanvasRect.anchorMin = Vector2.zero;
        s_overlayCanvasRect.anchorMax = Vector2.one;
        s_overlayCanvasRect.offsetMin = Vector2.zero;
        s_overlayCanvasRect.offsetMax = Vector2.zero;
    }
}
