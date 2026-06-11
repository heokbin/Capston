using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 플레이어 사망 시 화면을 어둡게 덮고 현재 씬을 다시 시작하는 UI를 생성하는 클래스
/// </summary>
public class GameOverRestartUI : MonoBehaviour
{
    private const string OverlayObjectName = "GameOverRestartUI";

    [SerializeField] private Color _overlayColor = new Color(0f, 0f, 0f, 0.65f);
    [SerializeField] private string _restartText = "재시작";
    [SerializeField] private Vector2 _buttonSize = new Vector2(220f, 70f);

    private static GameOverRestartUI _instance;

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

        gameObject.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        gameObject.AddComponent<GraphicRaycaster>();

        CreateOverlay();
        CreateRestartButton();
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

    private void CreateRestartButton()
    {
        var buttonObject = new GameObject("RestartButton");
        buttonObject.transform.SetParent(transform, false);

        var image = buttonObject.AddComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0.9f);

        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(RestartCurrentScene);

        var rect = button.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = _buttonSize;

        CreateButtonText(buttonObject.transform);
    }

    private void CreateButtonText(Transform parent)
    {
        var textObject = new GameObject("Text");
        textObject.transform.SetParent(parent, false);

        var text = textObject.AddComponent<Text>();
        text.text = _restartText;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.black;
        text.fontSize = 32;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var rect = text.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void RestartCurrentScene()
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
