using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 5라운드 클리어 후 보스 변화 요약을 스크롤 패널 한 화면으로 보여주는 UI.
/// </summary>
public class RunCompleteSummaryUI : MonoBehaviour
{
    private const string OverlayObjectName = "RunCompleteSummaryUI";

    private static readonly Vector2 ReferenceResolution = new Vector2(1280f, 720f);
    private static readonly Vector2 PanelAnchorMin = new Vector2(0.06f, 0.15f);
    private static readonly Vector2 PanelAnchorMax = new Vector2(0.94f, 0.86f);
    private const float ScrollContentPadding = 12f;

    [SerializeField] private Color _overlayColor = new Color(0f, 0f, 0f, 0.65f);
    [SerializeField] private Color _panelColor = new Color(0f, 0f, 0f, 0.72f);
    [SerializeField] private string _closeButtonText = "처음부터 다시 시작";
    [SerializeField] private Vector2 _buttonSize = new Vector2(280f, 76f);

    private static RunCompleteSummaryUI _instance;
    private static Sprite _panelSprite;

    private ScrollRect _scrollRect;
    private RectTransform _viewportRect;
    private RectTransform _contentRect;
    private Text _bodyText;

    public static bool IsVisible =>
        _instance != null && _instance.gameObject.activeSelf;

    public static void Show(string fullSummary)
    {
        if (_instance != null)
        {
            Destroy(_instance.gameObject);
            _instance = null;
        }

        var overlayObject = new GameObject(OverlayObjectName);
        _instance = overlayObject.AddComponent<RunCompleteSummaryUI>();
        _instance.BuildUI(fullSummary);
        PauseManager.BeginRoundStartPause();
        _instance.RefreshScrollContentSize();
    }

    public static void ForceClose()
    {
        if (_instance == null)
        {
            return;
        }

        Destroy(_instance.gameObject);
        _instance = null;
        PauseManager.EndRoundStartPause();
    }

    private void Start()
    {
        RefreshScrollContentSize();
    }

    private void BuildUI(string fullSummary)
    {
        DontDestroyOnLoad(gameObject);
        EnsureEventSystem();

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;

        StretchFullScreen(gameObject.GetComponent<RectTransform>());

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.matchWidthOrHeight = 1f;

        gameObject.AddComponent<GraphicRaycaster>();
        CreateOverlay();

        var contentRoot = CreateFullScreenRoot("SummaryContent");
        CreateTopTitle(contentRoot.transform, "5라운드 클리어 요약");
        CreateScrollPanel(contentRoot.transform, fullSummary);
        CreateBottomButton("FullRestartButton", _closeButtonText, RestartFromBeginning);
    }

    private void CreateScrollPanel(Transform parent, string fullSummary)
    {
        var panelObject = new GameObject("SummaryPanel", typeof(RectTransform));
        panelObject.transform.SetParent(parent, false);

        var panelImage = panelObject.AddComponent<Image>();
        panelImage.sprite = GetPanelSprite();
        panelImage.color = _panelColor;
        panelImage.raycastTarget = true;

        var panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = PanelAnchorMin;
        panelRect.anchorMax = PanelAnchorMax;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        var scrollObject = new GameObject("ScrollRect", typeof(RectTransform));
        scrollObject.transform.SetParent(panelObject.transform, false);

        _scrollRect = scrollObject.AddComponent<ScrollRect>();
        _scrollRect.horizontal = false;
        _scrollRect.vertical = true;
        _scrollRect.movementType = ScrollRect.MovementType.Clamped;
        _scrollRect.scrollSensitivity = 30f;
        _scrollRect.inertia = false;

        var scrollRectTransform = scrollObject.GetComponent<RectTransform>();
        scrollRectTransform.anchorMin = Vector2.zero;
        scrollRectTransform.anchorMax = Vector2.one;
        scrollRectTransform.offsetMin = new Vector2(16f, 16f);
        scrollRectTransform.offsetMax = new Vector2(-16f, -16f);

        var viewportObject = new GameObject("Viewport", typeof(RectTransform));
        viewportObject.transform.SetParent(scrollObject.transform, false);
        _viewportRect = viewportObject.GetComponent<RectTransform>();
        StretchFullScreen(_viewportRect);

        var viewportImage = viewportObject.AddComponent<Image>();
        viewportImage.color = Color.clear;
        viewportImage.raycastTarget = true;
        viewportObject.AddComponent<RectMask2D>();

        var contentObject = new GameObject("Content", typeof(RectTransform));
        contentObject.transform.SetParent(viewportObject.transform, false);
        _contentRect = contentObject.GetComponent<RectTransform>();
        _contentRect.anchorMin = new Vector2(0f, 1f);
        _contentRect.anchorMax = new Vector2(1f, 1f);
        _contentRect.pivot = new Vector2(0.5f, 1f);
        _contentRect.anchoredPosition = Vector2.zero;
        _contentRect.sizeDelta = new Vector2(0f, 0f);

        var bodyObject = new GameObject("BodyText", typeof(RectTransform));
        bodyObject.transform.SetParent(contentObject.transform, false);

        _bodyText = bodyObject.AddComponent<Text>();
        _bodyText.text = fullSummary;
        _bodyText.alignment = TextAnchor.UpperLeft;
        _bodyText.color = Color.white;
        _bodyText.fontSize = 22;
        _bodyText.font = GameUIFont.Regular;
        _bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _bodyText.verticalOverflow = VerticalWrapMode.Overflow;
        _bodyText.raycastTarget = true;

        var bodyRect = bodyObject.GetComponent<RectTransform>();
        bodyRect.anchorMin = new Vector2(0f, 1f);
        bodyRect.anchorMax = new Vector2(1f, 1f);
        bodyRect.pivot = new Vector2(0.5f, 1f);
        bodyRect.anchoredPosition = Vector2.zero;
        bodyRect.offsetMin = new Vector2(ScrollContentPadding, 0f);
        bodyRect.offsetMax = new Vector2(-ScrollContentPadding, 0f);

        _scrollRect.viewport = _viewportRect;
        _scrollRect.content = _contentRect;

        AttachScrollWheelHandler(scrollObject);
        AttachScrollWheelHandler(viewportObject);
        AttachScrollWheelHandler(panelObject);
    }

    private void AttachScrollWheelHandler(GameObject target)
    {
        var handler = target.AddComponent<ScrollWheelHandler>();
        handler.Initialize(_scrollRect);
    }

    private void RefreshScrollContentSize()
    {
        if (_scrollRect == null || _contentRect == null || _bodyText == null || _viewportRect == null)
        {
            return;
        }

        Canvas.ForceUpdateCanvases();

        var viewportWidth = _viewportRect.rect.width;
        if (viewportWidth <= 0f)
        {
            viewportWidth = 800f;
        }

        var textWidth = Mathf.Max(1f, viewportWidth - ScrollContentPadding * 2f);
        _bodyText.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, textWidth);
        Canvas.ForceUpdateCanvases();

        var textHeight = _bodyText.preferredHeight;
        _bodyText.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, textHeight);
        _contentRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, textHeight + ScrollContentPadding * 2f);

        LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRect);
        Canvas.ForceUpdateCanvases();

        _scrollRect.verticalNormalizedPosition = 1f;
    }

    private static void CreateTopTitle(Transform parent, string title)
    {
        var titleObject = new GameObject("StepTitle", typeof(RectTransform));
        titleObject.transform.SetParent(parent, false);

        var text = titleObject.AddComponent<Text>();
        text.text = title;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(1f, 0.85f, 0.35f);
        text.fontSize = 40;
        text.font = GameUIFont.Bold;

        var rect = titleObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -28f);
        rect.sizeDelta = new Vector2(0f, 56f);
    }

    private void RestartFromBeginning()
    {
        BossLearningMemory.ResetRun();
        BossRoundManager.ResetRunProgress();

        PauseManager.EndRoundStartPause();
        Destroy(gameObject);
        _instance = null;

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private GameObject CreateFullScreenRoot(string name)
    {
        var rootObject = new GameObject(name, typeof(RectTransform));
        rootObject.transform.SetParent(transform, false);
        StretchFullScreen(rootObject.GetComponent<RectTransform>());
        return rootObject;
    }

    private void CreateOverlay()
    {
        var overlay = new GameObject("Overlay", typeof(RectTransform));
        overlay.transform.SetParent(transform, false);
        overlay.transform.SetAsFirstSibling();

        var image = overlay.AddComponent<Image>();
        image.sprite = GetPanelSprite();
        image.color = _overlayColor;
        image.raycastTarget = false;

        StretchFullScreen(overlay.GetComponent<RectTransform>());
    }

    private GameObject CreateBottomButton(string buttonName, string label, Action onClick)
    {
        var buttonObject = new GameObject(buttonName, typeof(RectTransform));
        buttonObject.transform.SetParent(transform, false);

        var image = buttonObject.AddComponent<Image>();
        image.sprite = GetPanelSprite();
        image.color = new Color(1f, 1f, 1f, 0.9f);

        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => onClick());

        var rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 48f);
        rect.sizeDelta = _buttonSize;

        CreateButtonText(buttonObject.transform, label);
        return buttonObject;
    }

    private static void CreateButtonText(Transform parent, string label)
    {
        var textObject = new GameObject("Text", typeof(RectTransform));
        textObject.transform.SetParent(parent, false);

        var text = textObject.AddComponent<Text>();
        text.text = label;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.black;
        text.fontSize = 28;
        text.font = GameUIFont.Regular;

        StretchFullScreen(textObject.GetComponent<RectTransform>());
    }

    private static void StretchFullScreen(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Sprite GetPanelSprite()
    {
        if (_panelSprite != null)
        {
            return _panelSprite;
        }

        var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        var pixels = new Color[16];
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = Color.white;
        }

        texture.SetPixels(pixels);
        texture.Apply();
        texture.filterMode = FilterMode.Point;

        _panelSprite = Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
        return _panelSprite;
    }

    private static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null)
        {
            return;
        }

        var eventSystemObject = new GameObject("EventSystem");
        eventSystemObject.AddComponent<EventSystem>();
        eventSystemObject.AddComponent<StandaloneInputModule>();
    }

    private sealed class ScrollWheelHandler : MonoBehaviour, IScrollHandler
    {
        private ScrollRect _scrollRect;

        public void Initialize(ScrollRect scrollRect)
        {
            _scrollRect = scrollRect;
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (_scrollRect == null || _scrollRect.content == null || _scrollRect.viewport == null)
            {
                return;
            }

            var contentHeight = _scrollRect.content.rect.height;
            var viewportHeight = _scrollRect.viewport.rect.height;
            if (contentHeight <= viewportHeight + 1f)
            {
                return;
            }

            var scrollableHeight = contentHeight - viewportHeight;
            var position = _scrollRect.content.anchoredPosition;
            position.y -= eventData.scrollDelta.y * _scrollRect.scrollSensitivity;
            position.y = Mathf.Clamp(position.y, 0f, scrollableHeight);
            _scrollRect.content.anchoredPosition = position;
        }
    }
}
