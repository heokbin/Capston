using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 라운드 시작 전 안내 UI.
/// 최초 1회: 조작법(다음) → 보스 정보(시작하기). 이후: 보스 정보(시작하기)만.
/// </summary>
public class RoundStartUI : MonoBehaviour
{
    private const string OverlayObjectName = "RoundStartUI";

    // 기준 해상도가 클수록(1920x1080) UI 스케일이 작아짐. 1280x720 + 높이 매칭으로 가독성·가로 늘림 안정성 균형.
    private static readonly Vector2 ReferenceResolution = new Vector2(1280f, 720f);
    private static readonly Vector2 BossPanelAnchorMin = new Vector2(0.06f, 0.15f);
    private static readonly Vector2 BossPanelAnchorMax = new Vector2(0.94f, 0.86f);
    private static readonly Vector2 ControlsPanelAnchorMin = new Vector2(0.2f, 0.24f);
    private static readonly Vector2 ControlsPanelAnchorMax = new Vector2(0.8f, 0.76f);

    [SerializeField] private Color _overlayColor = new Color(0f, 0f, 0f, 0.65f);
    [SerializeField] private Color _panelColor = new Color(0f, 0f, 0f, 0.72f);
    [SerializeField] private string _nextButtonText = "다음";
    [SerializeField] private string _startButtonText = "시작하기";
    [SerializeField] private Vector2 _buttonSize = new Vector2(260f, 76f);

    private static RoundStartUI _instance;
    private static Action _onStart;
    private static Sprite _panelSprite;

    private GameObject _controlsContent;
    private GameObject _bossContent;
    private GameObject _nextButton;
    private GameObject _startButton;

    public static bool IsVisible =>
        _instance != null && _instance.gameObject.activeSelf;

    public static void Show(string bossBriefing, bool showControlsFirst, Action onStart)
    {
        _onStart = onStart;

        if (_instance != null)
        {
            Destroy(_instance.gameObject);
            _instance = null;
        }

        var overlayObject = new GameObject(OverlayObjectName);
        _instance = overlayObject.AddComponent<RoundStartUI>();
        _instance.BuildUI(bossBriefing, showControlsFirst);
        PauseManager.BeginRoundStartPause();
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

    private void BuildUI(string bossBriefing, bool showControlsFirst)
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
        BuildControlsContent();
        BuildBossContent(bossBriefing);
        BuildButtons();

        if (showControlsFirst)
        {
            ShowControlsStep();
        }
        else
        {
            ShowBossStep();
        }
    }

    private void BuildControlsContent()
    {
        _controlsContent = CreateFullScreenRoot("ControlsContent");
        CreateTopTitle(_controlsContent.transform, "조작법");
        CreateStretchPanel(
            _controlsContent.transform,
            "ControlsPanel",
            GameplayControlsText.BuildFirstStartBriefing(),
            ControlsPanelAnchorMin,
            ControlsPanelAnchorMax);
    }

    private void BuildBossContent(string bossBriefing)
    {
        _bossContent = CreateFullScreenRoot("BossContent");
        CreateTopTitle(_bossContent.transform, BuildBossStepTitle());
        CreateStretchPanel(
            _bossContent.transform,
            "BossPanel",
            bossBriefing,
            BossPanelAnchorMin,
            BossPanelAnchorMax,
            "보스 정보");
    }

    private void BuildButtons()
    {
        _nextButton = CreateBottomButton("NextButton", _nextButtonText, ProceedToBossStep);
        _startButton = CreateBottomButton("StartButton", _startButtonText, BeginRound);
    }

    private void ShowControlsStep()
    {
        _controlsContent.SetActive(true);
        _bossContent.SetActive(false);
        _nextButton.SetActive(true);
        _startButton.SetActive(false);
    }

    private void ShowBossStep()
    {
        _controlsContent.SetActive(false);
        _bossContent.SetActive(true);
        _nextButton.SetActive(false);
        _startButton.SetActive(true);
    }

    private void ProceedToBossStep()
    {
        BossLearningMemory.MarkControlsBriefingShown();
        ShowBossStep();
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

    private static string BuildBossStepTitle()
    {
        return $"라운드 {BossLearningMemory.CurrentRound}/{BossLearningMemory.MaxRounds} 준비";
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
        text.fontSize = 34;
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

    private void BeginRound()
    {
        PauseManager.EndRoundStartPause();

        var callback = _onStart;
        _onStart = null;

        Destroy(gameObject);
        _instance = null;

        callback?.Invoke();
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
