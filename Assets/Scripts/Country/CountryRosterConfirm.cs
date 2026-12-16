using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class CountryRosterConfirm : MonoBehaviour
{
    [SerializeField] private GameObject _window;
    [SerializeField] private CanvasGroup _blocked;
    [SerializeField] private TextMeshProUGUI _title, _body, _confirmLabel;
    [SerializeField] private UnityEngine.UI.Button _confirm, _cancel, _returnToCountry;
    [SerializeField] private UnityEngine.UI.ScrollRect _bodyScroll;
    private Action _accept;
    public event Action Closed;
    private GameObject _returnFocus;
    private bool _isReturnToCountry;
    private float _baseCardHeight;
    private RectTransform _cardRect;
    public bool IsOpen => _window.activeSelf;
    private void Awake()
    {
        _confirm.onClick.AddListener(Accept);
        if (_returnToCountry != null) _returnToCountry.onClick.AddListener(Accept);
        _cancel.onClick.AddListener(Close);
        _cardRect = _window.transform.Find("Card") as RectTransform;
        if (_cardRect != null) _baseCardHeight = _cardRect.sizeDelta.y;
        var dim = _window.transform.Find("Dim")?.gameObject;
        if (dim != null)
        {
            if (dim.TryGetComponent<UnityEngine.UI.Graphic>(out var dimGraphic)) dimGraphic.raycastTarget = true;
            var dimButton = dim.GetComponent<UnityEngine.UI.Button>() ?? dim.AddComponent<UnityEngine.UI.Button>();
            dimButton.transition = UnityEngine.UI.Selectable.Transition.None;
            dimButton.onClick.AddListener(() => { if (!_isReturnToCountry) Close(); });
        }
        CountryPopIn.Attach(_window, _cardRect, _window.transform.Find("Dim")?.GetComponent<UnityEngine.UI.Graphic>());
        CountryShine.Attach((RectTransform)_confirm.transform);
        if (_returnToCountry != null) CountryShine.Attach((RectTransform)_returnToCountry.transform);
    }

    private void Accept()
    {
        var action = _accept;
        Close();
        action?.Invoke();
    }

    public void Show(string title, string body, string confirmLabel, Action accept) =>
        Show(title, body, confirmLabel, accept, false);

    public void ShowReturnToCountry(string title, string body, Action accept) =>
        Show(title, body, CountryGovernmentTheme.CountryReturnText, accept, true);

    private void Show(string title, string body, string confirmLabel, Action accept, bool returnToCountry)
    {
        _isReturnToCountry = returnToCountry;
        _returnFocus = EventSystem.current?.currentSelectedGameObject;
        _title.text = title; _body.text = FormatBody(body); _confirmLabel.text = confirmLabel; _accept = accept;
        bool showReturn = returnToCountry && _returnToCountry != null;
        _confirm.gameObject.SetActive(accept != null && !showReturn);
        if (_returnToCountry != null) _returnToCountry.gameObject.SetActive(showReturn);
        _cancel.GetComponentInChildren<TextMeshProUGUI>().text = accept == null ? "閉じる" : "戻る";
        _blocked.interactable = _blocked.blocksRaycasts = false;
        _cancel.gameObject.SetActive(!returnToCountry);
        _window.SetActive(true);
        (showReturn ? _returnToCountry : returnToCountry ? _confirm : _cancel).Select();
        var canvas = _window.GetComponent<Canvas>(); canvas.overrideSorting = true; canvas.sortingOrder = 80;
        if (_bodyScroll != null)
        {
            _cardRect ??= _window.transform.Find("Card") as RectTransform;
            if (_cardRect != null && _baseCardHeight <= 0f) _baseCardHeight = _cardRect.sizeDelta.y;
            if (_cardRect != null && Mathf.Approximately(_cardRect.anchorMin.y, _cardRect.anchorMax.y))
            {
                Canvas.ForceUpdateCanvases();
                float bodyWidth = _body.rectTransform.rect.width > 1f ? _body.rectTransform.rect.width : 800f;
                float preferredBody = _body.GetPreferredValues(_body.text, bodyWidth, 0f).y;
                float viewportHeight = _bodyScroll.viewport != null
                    ? _bodyScroll.viewport.rect.height
                    : ((RectTransform)_bodyScroll.transform).rect.height;
                float chrome = viewportHeight > 1f ? Mathf.Max(280f, _cardRect.rect.height - viewportHeight) : 340f;
                float baseCap = _baseCardHeight > 0f ? _baseCardHeight : 760f;
                float targetHeight = Mathf.Clamp(Mathf.Ceil(preferredBody + chrome + 32f), Mathf.Min(460f, baseCap), Mathf.Max(840f, baseCap));
                _cardRect.sizeDelta = new Vector2(_cardRect.sizeDelta.x, targetHeight);
            }
            Canvas.ForceUpdateCanvases();
            _bodyScroll.verticalNormalizedPosition = 1;
        }
    }

    private static string FormatBody(string body)
    {
        if (string.IsNullOrEmpty(body)) return body;
        string lossHex = ColorUtility.ToHtmlStringRGB(CountryUiKit.Loss);
        string[] lines = body.Split('\n');
        bool changed = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.Length == 0 || line.Contains("<color=")) continue;
            if (line.Contains("CP0") || line.Contains("破損") || line.Contains("失う") || line.Contains("解除")
                || line.Contains("できない") || line.Contains("不足") || line.Contains("敗北"))
            {
                lines[i] = $"<color=#{lossHex}>{line}</color>";
                changed = true;
            }
        }
        return changed ? string.Join("\n", lines) : body;
    }
    public void ShowDetails(string title, string body) => Show(title, body, "", null);
    public void Close()
    {
        if (!IsOpen) return;
        _accept = null; _window.SetActive(false);
        _blocked.interactable = _blocked.blocksRaycasts = true;
        if (EventSystem.current != null && _returnFocus != null && _returnFocus.activeInHierarchy)
            EventSystem.current.SetSelectedGameObject(_returnFocus);
        Closed?.Invoke();
    }
    private void OnDisable() => Close();
}
