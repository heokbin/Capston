using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 플레이어 HP를 왼쪽 상단 픽셀 하트 UI로 표시하는 클래스
/// </summary>
public class PlayerHeartUI : MonoBehaviour
{
    private const int DefaultHeartCount = 5;

    [SerializeField] private PlayerEnemyCollision _playerHealth;
    [SerializeField] private Sprite _fullHeartSprite;
    [SerializeField] private Sprite _halfHeartSprite;
    [SerializeField] private Sprite _emptyHeartSprite;
    [SerializeField] private int _heartCount = DefaultHeartCount;
    [SerializeField] private float _halfHeartDuration = 0.05f;
    [SerializeField] private Vector2 _anchoredPosition = new Vector2(70f, -72f);
    [SerializeField] private Vector2 _heartSize = new Vector2(114f, 96f);
    [SerializeField] private float _heartSpacing = 18f;
    [SerializeField] private float _pulseFrameDuration = 0.1f;

    private readonly float[] _pulseScales = { 1f, 1.05f, 1.1f, 1.05f, 1f, 0.95f, 0.9f, 0.95f };
    private Image[] _heartImages;
    private RectTransform[] _heartVisualRects;
    private Coroutine[] _heartAnimationRoutines;
    private int _displayedHp;
    private bool _isInitialized;

    private void Awake()
    {
        if (_playerHealth == null)
        {
            _playerHealth = GetComponent<PlayerEnemyCollision>();
        }

        TryAutoAssignSprites();
        BuildUI();
    }

    private void Update()
    {
        if (!_isInitialized || _playerHealth == null)
        {
            return;
        }

        var currentHp = Mathf.Clamp(_playerHealth.CurrentHp, 0, _heartCount);
        if (currentHp == _displayedHp)
        {
            return;
        }

        UpdateHearts(currentHp);
    }

    private void BuildUI()
    {
        _heartCount = Mathf.Max(1, _heartCount);
        _displayedHp = _playerHealth != null ? Mathf.Clamp(_playerHealth.CurrentHp, 0, _heartCount) : _heartCount;

        var canvasObject = new GameObject("PlayerHeartCanvas");
        canvasObject.transform.SetParent(transform);

        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        canvasObject.AddComponent<GraphicRaycaster>();

        var root = new GameObject("HeartRoot");
        root.transform.SetParent(canvasObject.transform, false);

        var rootRect = root.AddComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0f, 1f);
        rootRect.anchorMax = new Vector2(0f, 1f);
        rootRect.pivot = new Vector2(0f, 1f);
        rootRect.anchoredPosition = _anchoredPosition;
        rootRect.sizeDelta = new Vector2(
            _heartCount * _heartSize.x + (_heartCount - 1) * _heartSpacing,
            _heartSize.y
        );

        _heartImages = new Image[_heartCount];
        _heartVisualRects = new RectTransform[_heartCount];
        _heartAnimationRoutines = new Coroutine[_heartCount];

        for (int i = 0; i < _heartCount; i++)
        {
            _heartImages[i] = CreateHeartImage(root.transform, i, out _heartVisualRects[i]);
            _heartImages[i].sprite = i < _displayedHp ? _fullHeartSprite : _emptyHeartSprite;
        }

        StartCoroutine(HeartPulseRoutine());
        _isInitialized = true;
    }

    private Image CreateHeartImage(Transform parent, int index, out RectTransform visualRect)
    {
        var heartObject = new GameObject($"Heart{index + 1}");
        heartObject.transform.SetParent(parent, false);

        var rect = heartObject.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(index * (_heartSize.x + _heartSpacing), 0f);
        rect.sizeDelta = _heartSize;

        var visualObject = new GameObject("Visual");
        visualObject.transform.SetParent(heartObject.transform, false);

        visualRect = visualObject.AddComponent<RectTransform>();
        visualRect.anchorMin = new Vector2(0.5f, 0.5f);
        visualRect.anchorMax = new Vector2(0.5f, 0.5f);
        visualRect.pivot = new Vector2(0.5f, 0.5f);
        visualRect.anchoredPosition = Vector2.zero;
        visualRect.sizeDelta = _heartSize;

        var image = visualObject.AddComponent<Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;

        return image;
    }

    private IEnumerator HeartPulseRoutine()
    {
        var index = 0;
        while (true)
        {
            var scale = _pulseScales[index];
            for (int i = 0; i < _heartVisualRects.Length; i++)
            {
                if (_heartVisualRects[i] != null && _heartImages[i] != null && _heartImages[i].sprite != _emptyHeartSprite)
                {
                    _heartVisualRects[i].localScale = Vector3.one * scale;
                    continue;
                }

                SetHeartScale(i, 1f);
            }

            index = (index + 1) % _pulseScales.Length;
            yield return new WaitForSecondsRealtime(Mathf.Max(0.01f, _pulseFrameDuration));
        }
    }

    private void UpdateHearts(int currentHp)
    {
        if (currentHp < _displayedHp)
        {
            for (int i = _displayedHp - 1; i >= currentHp; i--)
            {
                PlayHeartLossAnimation(i);
            }
        }
        else
        {
            for (int i = _displayedHp; i < currentHp; i++)
            {
                SetHeartSprite(i, _fullHeartSprite);
            }
        }

        _displayedHp = currentHp;
    }

    private void PlayHeartLossAnimation(int heartIndex)
    {
        if (heartIndex < 0 || heartIndex >= _heartImages.Length)
        {
            return;
        }

        if (_heartAnimationRoutines[heartIndex] != null)
        {
            StopCoroutine(_heartAnimationRoutines[heartIndex]);
        }

        _heartAnimationRoutines[heartIndex] = StartCoroutine(HeartLossRoutine(heartIndex));
    }

    private IEnumerator HeartLossRoutine(int heartIndex)
    {
        SetHeartSprite(heartIndex, _halfHeartSprite);
        yield return new WaitForSecondsRealtime(Mathf.Max(0.01f, _halfHeartDuration));
        SetHeartSprite(heartIndex, _emptyHeartSprite);
        SetHeartScale(heartIndex, 1f);
        _heartAnimationRoutines[heartIndex] = null;
    }

    private void SetHeartSprite(int heartIndex, Sprite sprite)
    {
        if (heartIndex < 0 || heartIndex >= _heartImages.Length || _heartImages[heartIndex] == null)
        {
            return;
        }

        _heartImages[heartIndex].sprite = sprite;
    }

    private void SetHeartScale(int heartIndex, float scale)
    {
        if (heartIndex < 0 || heartIndex >= _heartVisualRects.Length || _heartVisualRects[heartIndex] == null)
        {
            return;
        }

        _heartVisualRects[heartIndex].localScale = Vector3.one * scale;
    }

    private void TryAutoAssignSprites()
    {
#if UNITY_EDITOR
        if (_fullHeartSprite != null && _halfHeartSprite != null && _emptyHeartSprite != null)
        {
            return;
        }

        var sprites = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/asset/Pixel Heart Sprite Sheet 32x32.png");
        for (int i = 0; i < sprites.Length; i++)
        {
            var sprite = sprites[i] as Sprite;
            if (sprite == null)
            {
                continue;
            }

            if (sprite.name.EndsWith("_0"))
            {
                _fullHeartSprite = sprite;
            }
            else if (sprite.name.EndsWith("_1"))
            {
                _halfHeartSprite = sprite;
            }
            else if (sprite.name.EndsWith("_2"))
            {
                _emptyHeartSprite = sprite;
            }
        }
#endif
    }

#if UNITY_EDITOR
    private void Reset()
    {
        _playerHealth = GetComponent<PlayerEnemyCollision>();
        ApplyDefaultLayoutIfNeeded();
        TryAutoAssignSprites();
    }

    private void OnValidate()
    {
        _heartCount = Mathf.Max(1, _heartCount);
        _halfHeartDuration = Mathf.Max(0.01f, _halfHeartDuration);
        ApplyDefaultLayoutIfNeeded();
        TryAutoAssignSprites();
    }

    private void ApplyDefaultLayoutIfNeeded()
    {
        if (_anchoredPosition.x < 70f)
        {
            _anchoredPosition.x = 70f;
        }

        if (_anchoredPosition.y > -72f)
        {
            _anchoredPosition.y = -72f;
        }

        if (_heartSize.x < 114f || _heartSize.y < 96f)
        {
            _heartSize = new Vector2(114f, 96f);
        }

        if (_heartSpacing < 18f)
        {
            _heartSpacing = 18f;
        }

        _pulseFrameDuration = Mathf.Max(0.1f, _pulseFrameDuration);
    }
#endif
}
