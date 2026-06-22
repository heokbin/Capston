using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 플레이어 사망 시 재도전 또는 처음부터 다시 시작을 선택하는 UI.
/// </summary>
public class GameOverRestartUI : MonoBehaviour
{
    private const string OverlayObjectName = "GameOverRestartUI";

    [SerializeField] private Color _overlayColor = new Color(0f, 0f, 0f, 0.65f);
    [SerializeField] private string _retryText = "재도전";
    [SerializeField] private string _fullRestartText = "처음부터 다시 시작";
    [SerializeField] private Vector2 _buttonSize = new Vector2(280f, 70f);
    [SerializeField] private float _buttonSpacing = 24f;

    private static GameOverRestartUI _instance;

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
        _instance = overlayObject.AddComponent<GameOverRestartUI>();
        _instance.BuildUI();
    }

    private void BuildUI()
    {
        DontDestroyOnLoad(gameObject);
        EnsureEventSystem();

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 1f;

        gameObject.AddComponent<GraphicRaycaster>();

        CreateOverlay();
        CreateActionButtons();
    }

    private void CreateOverlay()
    {
        var overlay = new GameObject("Overlay");
        overlay.transform.SetParent(transform, false);

        var image = overlay.AddComponent<Image>();
        image.color = _overlayColor;

        var rect = image.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void CreateActionButtons()
    {
        var halfSpacing = _buttonSpacing * 0.5f;
        var verticalOffset = _buttonSize.y * 0.5f + halfSpacing;

        CreateButton(
            "RetryButton",
            _retryText,
            RetryCurrentRound,
            new Vector2(0f, verticalOffset));
        CreateButton(
            "FullRestartButton",
            _fullRestartText,
            RestartFromBeginning,
            new Vector2(0f, -verticalOffset));
    }

    private void CreateButton(string buttonName, string label, UnityEngine.Events.UnityAction onClick, Vector2 anchoredPosition)
    {
        var buttonObject = new GameObject(buttonName);
        buttonObject.transform.SetParent(transform, false);

        var image = buttonObject.AddComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0.9f);

        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);

        var rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = _buttonSize;

        CreateButtonText(buttonObject.transform, label);
    }

    private static void CreateButtonText(Transform parent, string label)
    {
        var textObject = new GameObject("Text");
        textObject.transform.SetParent(parent, false);

        var text = textObject.AddComponent<Text>();
        text.text = label;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.black;
        text.fontSize = 28;
        text.font = GameUIFont.Regular;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;

        var rect = text.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(12f, 8f);
        rect.offsetMax = new Vector2(-12f, -8f);
    }

    private void RetryCurrentRound()
    {
        ReloadCurrentScene();
    }

    private void RestartFromBeginning()
    {
        BossLearningMemory.ResetRun();
        BossRoundManager.ResetRunProgress();
        ReloadCurrentScene();
    }

    private void ReloadCurrentScene()
    {
        var scene = SceneManager.GetActiveScene();
        Destroy(gameObject);
        _instance = null;
        SceneManager.LoadScene(scene.buildIndex);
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
