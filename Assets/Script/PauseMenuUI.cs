using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 일시정지 시 조작법 안내와 "계속하기" 버튼을 표시하는 UI.
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    private const string OverlayObjectName = "PauseMenuUI";

    private static readonly Vector2 ReferenceResolution = new Vector2(1280f, 720f);
    private static readonly Vector2 ControlsPanelAnchorMin = new Vector2(0.2f, 0.24f);
    private static readonly Vector2 ControlsPanelAnchorMax = new Vector2(0.8f, 0.76f);

    [SerializeField] private Color _overlayColor = new Color(0f, 0f, 0f, 0.65f);
    [SerializeField] private Color _panelColor = new Color(0f, 0f, 0f, 0.72f);
    [SerializeField] private string _continueText = "계속하기";
    [SerializeField] private Vector2 _buttonSize = new Vector2(260f, 76f);

    private static PauseMenuUI _instance;
    private static Sprite _panelSprite;

    public static bool IsVisible =>
        _instance != null && _instance.gameObject.activeSelf;

    public static void Show()
    {
        if (_instance != null)
        {
            _instance.gameObject.SetActive(true);
            return;
        }

        var overlayObject = new GameObject(OverlayObjectName);
        _instance = overlayObject.AddComponent<PauseMenuUI>();
        _instance.BuildUI();
    }

    public static void Hide()
    {
        if (_instance == null)
        {
            return;
        }

        _instance.gameObject.SetActive(false);
    }

    private void BuildUI()
    {
        DontDestroyOnLoad(gameObject);
        EnsureEventSystem();

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue - 10;

        StretchFullScreen(gameObject.GetComponent<RectTransform>());

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.matchWidthOrHeight = 1f;

        gameObject.AddComponent<GraphicRaycaster>();

        CreateOverlay();
        BuildControlsContent();
        CreateContinueButton();
    }

    private void BuildControlsContent()
    {
        var contentRoot = CreateFullScreenRoot("ControlsContent");
        CreateTopTitle(contentRoot.transform, "일시정지");
        CreateStretchPanel(
            contentRoot.transform,
            "ControlsPanel",
            GameplayControlsText.Body,
            ControlsPanelAnchorMin,
            ControlsPanelAnchorMax);
    }

    private void CreateOverlay()
    {
        var overlay = new GameObject("Overlay", typeof(RectTransform));
        overlay.transform.SetParent(transform, false);
        overlay.transform.SetAsFirstSibling();

        var image = overlay.AddComponent<Image>();
        image.sprite = GetPanelSprite();
        image.color = _overlayColor;
        image.raycastTarget = true;

        StretchFullScreen(overlay.GetComponent<RectTransform>());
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

    private void CreateStretchPanel(
        Transform parent,
        string panelName,
        string bodyText,
        Vector2 anchorMin,
        Vector2 anchorMax,
        string sectionTitle = null)
    {
        var panelObject = new GameObject(panelName, typeof(RectTransform));
        panelObject.transform.SetParent(parent, false);

        var panelImage = panelObject.AddComponent<Image>();
        panelImage.sprite = GetPanelSprite();
        panelImage.color = _panelColor;
        panelImage.raycastTarget = true;

        var panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = anchorMin;
        panelRect.anchorMax = anchorMax;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        if (!string.IsNullOrEmpty(sectionTitle))
        {
            CreateSectionTitle(panelObject.transform, sectionTitle);
        }

        CreateSectionBody(panelObject.transform, bodyText, sectionTitle != null);
    }

    private static void CreateSectionTitle(Transform parent, string sectionTitle)
    {
        var titleObject = new GameObject("SectionTitle", typeof(RectTransform));
        titleObject.transform.SetParent(parent, false);

        var text = titleObject.AddComponent<Text>();
        text.text = sectionTitle;
        text.alignment = TextAnchor.UpperCenter;
        text.color = new Color(1f, 0.85f, 0.35f);
        text.fontSize = 30;
        text.font = GameUIFont.Bold;

        var rect = titleObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -16f);
        rect.sizeDelta = new Vector2(-32f, 40f);
    }

    private static void CreateSectionBody(Transform parent, string bodyText, bool hasSectionTitle)
    {
        var bodyObject = new GameObject("BodyText", typeof(RectTransform));
        bodyObject.transform.SetParent(parent, false);

        var text = bodyObject.AddComponent<Text>();
        text.text = bodyText;
        text.alignment = TextAnchor.UpperCenter;
        text.color = Color.white;
        text.fontSize = 24;
        text.font = GameUIFont.Regular;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        var rect = bodyObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(24f, 16f);
        rect.offsetMax = new Vector2(-24f, hasSectionTitle ? -64f : -16f);
    }

    private void CreateContinueButton()
    {
        var buttonObject = new GameObject("ContinueButton", typeof(RectTransform));
        buttonObject.transform.SetParent(transform, false);

        var image = buttonObject.AddComponent<Image>();
        image.sprite = GetPanelSprite();
        image.color = new Color(1f, 1f, 1f, 0.9f);

        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(PauseManager.CloseMenuPause);

        var rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 48f);
        rect.sizeDelta = _buttonSize;

        CreateButtonText(buttonObject.transform);
    }

    private void CreateButtonText(Transform parent)
    {
        var textObject = new GameObject("Text", typeof(RectTransform));
        textObject.transform.SetParent(parent, false);

        var text = textObject.AddComponent<Text>();
        text.text = _continueText;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.black;
        text.fontSize = 34;
        text.font = GameUIFont.Regular;

        StretchFullScreen(textObject.GetComponent<RectTransform>());
    }

    private GameObject CreateFullScreenRoot(string name)
    {
        var rootObject = new GameObject(name, typeof(RectTransform));
        rootObject.transform.SetParent(transform, false);
        StretchFullScreen(rootObject.GetComponent<RectTransform>());
        return rootObject;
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
}
