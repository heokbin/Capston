using UnityEngine;

/// <summary>
/// 플레이어 옆에 원거리 공격 쿨다운 남은 시간을 표시하는 클래스
/// </summary>
public class ShootCooldownDisplay : MonoBehaviour
{
    [SerializeField] private PlayerShoot _playerShoot;
    [SerializeField] private Vector2 _offset = new Vector2(0.85f, 0.35f);
    [SerializeField] private float _displaySize = 0.38f;

    private Transform _displayRoot;
    private Transform _fillTransform;
    private SpriteRenderer _backgroundRenderer;
    private SpriteRenderer _fillRenderer;
    private Sprite _circleSprite;

    private void Start()
    {
        if (_playerShoot == null)
        {
            _playerShoot = GetComponent<PlayerShoot>();
        }

        if (_playerShoot == null)
        {
            _playerShoot = GetComponentInParent<PlayerShoot>();
        }

        CreateDisplayRoot();
        CreateCircleSprite();
        CreateVisuals();
    }

    private void Update()
    {
        if (_playerShoot == null || _fillRenderer == null)
        {
            return;
        }

        var ratio = _playerShoot.CooldownRatio;
        var isOnCooldown = ratio > 0.01f;

        KeepWorldScale();

        _fillRenderer.enabled = isOnCooldown;
        _fillTransform.localScale = Vector3.one * _displaySize * Mathf.Max(0.08f, ratio);

        _backgroundRenderer.color = isOnCooldown
            ? new Color(0.25f, 0.25f, 0.25f, 0.75f)
            : new Color(0.35f, 1f, 0.45f, 0.9f);
    }

    /// <summary>
    /// 플레이어 자식으로 UI 전용 오브젝트 생성 (플레이어 위치를 직접 바꾸지 않음)
    /// </summary>
    private void CreateDisplayRoot()
    {
        var rootObject = new GameObject("ShootCooldownDisplay");
        _displayRoot = rootObject.transform;
        _displayRoot.SetParent(transform);
        _displayRoot.localPosition = new Vector3(_offset.x, _offset.y, 0f);
        _displayRoot.localRotation = Quaternion.identity;
        _displayRoot.localScale = Vector3.one;
    }

    private void KeepWorldScale()
    {
        if (_displayRoot == null)
        {
            return;
        }

        var parentScale = transform.lossyScale;
        _displayRoot.localScale = new Vector3(
            GetInverseScale(parentScale.x),
            GetInverseScale(parentScale.y),
            GetInverseScale(parentScale.z)
        );
    }

    private static float GetInverseScale(float scale)
    {
        return Mathf.Approximately(scale, 0f) ? 1f : 1f / scale;
    }

    private void CreateCircleSprite()
    {
        const int textureSize = 64;
        const float pixelsPerUnit = 64f;

        var texture = new Texture2D(textureSize, textureSize);
        var pixels = new Color[textureSize * textureSize];
        var center = new Vector2((textureSize - 1) * 0.5f, (textureSize - 1) * 0.5f);
        var radius = textureSize * 0.5f - 1f;
        var edgeSoftness = 1.5f;

        for (int y = 0; y < textureSize; y++)
        {
            for (int x = 0; x < textureSize; x++)
            {
                var distance = Vector2.Distance(new Vector2(x, y), center);
                var alpha = Mathf.Clamp01(radius - distance + edgeSoftness);
                pixels[y * textureSize + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;

        _circleSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, textureSize, textureSize),
            new Vector2(0.5f, 0.5f),
            pixelsPerUnit
        );
    }

    private void CreateVisuals()
    {
        var backgroundObject = new GameObject("CooldownBackground");
        backgroundObject.transform.SetParent(_displayRoot);
        backgroundObject.transform.localPosition = Vector3.zero;
        backgroundObject.transform.localScale = Vector3.one * _displaySize;

        _backgroundRenderer = backgroundObject.AddComponent<SpriteRenderer>();
        _backgroundRenderer.sprite = _circleSprite;
        _backgroundRenderer.color = new Color(0.25f, 0.25f, 0.25f, 0.75f);
        _backgroundRenderer.sortingOrder = 12;

        var fillObject = new GameObject("CooldownFill");
        fillObject.transform.SetParent(_displayRoot);
        fillObject.transform.localPosition = Vector3.zero;
        _fillTransform = fillObject.transform;
        _fillTransform.localScale = Vector3.one * _displaySize;

        _fillRenderer = fillObject.AddComponent<SpriteRenderer>();
        _fillRenderer.sprite = _circleSprite;
        _fillRenderer.color = new Color(1f, 0.85f, 0.2f, 0.95f);
        _fillRenderer.sortingOrder = 13;
    }
}
