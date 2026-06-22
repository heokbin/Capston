using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 보스 몹: 체력/상단 체력바와 기본 물리 설정을 관리하는 클래스
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class Enemy : MonoBehaviour
{
    [SerializeField] private float _sizeScale = 3f;
    [SerializeField] private Color _color = new Color(0.85f, 0.2f, 0.2f, 1f);
    [SerializeField] private Sprite _bossSprite;
    [SerializeField] private Sprite _hitFrameSprite;
    [SerializeField] private int _maxHealth = 100;
    [SerializeField] private float _mass = 1000f;
    [SerializeField] private float _gravityScale = 1f;
    [SerializeField] private float _linearDamping = 8f;
    [SerializeField] private Sprite[] _deathFrames;
    [SerializeField] private float _deathFrameRate = 10f;
    [SerializeField] private Color _deathColor = new Color(0.35f, 0.35f, 0.35f, 1f);
    [SerializeField] private float _deathDarkenDelay;
    [SerializeField] private float _deathDarkenDuration = 1f;
    [SerializeField] private AudioClip _deathClip;
    [SerializeField] private float _deathVolume = 1f;
    [SerializeField] private float _deathClipStartTime;

    private static Sprite _squareSprite;

    private Rigidbody2D _rigid;
    private SpriteRenderer _spriteRenderer;
    private int _baseMaxHealth;
    private int _effectiveMaxHealth;
    private int _currentHealth;
    private Image _healthFillImage;
    private Text _maxHealthText;
    private Color _hitFlashOriginalColor;
    private float _hitFeedbackEndUnscaledTime = -999f;
    private bool _isHitFeedbackActive;
    private bool _isDead;
    private float _deathStartTime;
    private int _deathFrameIndex = -1;
    private Color _deathStartColor;

    public bool IsDead => _isDead;
    public int BaseMaxHealth => _baseMaxHealth;
    public int MaxHealth => _effectiveMaxHealth;
    public int CurrentHealth => _currentHealth;
    public float HealthRatio => _effectiveMaxHealth <= 0 ? 0f : _currentHealth / (float)_effectiveMaxHealth;

    private void Awake()
    {
        _rigid = GetComponent<Rigidbody2D>();
        _spriteRenderer = GetComponent<SpriteRenderer>();
        if (_rigid == null)
        {
            _rigid = gameObject.AddComponent<Rigidbody2D>();
        }

        _rigid.bodyType = RigidbodyType2D.Dynamic;
        _rigid.mass = _mass;
        _rigid.gravityScale = _gravityScale;
        _rigid.linearDamping = _linearDamping;
        _rigid.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        _rigid.constraints = RigidbodyConstraints2D.FreezeRotation;

        _baseMaxHealth = _maxHealth;
        _effectiveMaxHealth = BossLearningMemory.GetEffectiveBossMaxHealth(_baseMaxHealth);
        _currentHealth = _effectiveMaxHealth;
        ApplySizeAndVisual();
        CreateHealthBar();
        UpdateHealthBar();
        SfxAudioPlayer.Preload(_deathClip);
    }

    private void Update()
    {
        if (!_isDead)
        {
            return;
        }

        UpdateDeathSprite();
        UpdateDeathColor();
    }

    private void LateUpdate()
    {
        if (_spriteRenderer == null || _isDead || !_isHitFeedbackActive)
        {
            return;
        }

        if (Time.unscaledTime >= _hitFeedbackEndUnscaledTime)
        {
            RestoreHitFlashColor();
            return;
        }

        if (_hitFrameSprite != null)
        {
            _spriteRenderer.sprite = _hitFrameSprite;
        }
    }

    /// <summary>
    /// 데미지를 적용하고 보스가 죽었는지 반환
    /// </summary>
    public bool TakeDamage(int damage)
    {
        if (damage <= 0 || _currentHealth <= 0 || _isDead)
        {
            return false;
        }

        _currentHealth = Mathf.Max(0, _currentHealth - damage);
        PlayerBehaviorTracker.Active?.RecordEnemyDamaged(damage);
        BossLearningMemory.NotifyBossDamaged(damage);
        UpdateHealthBar();

        if (_currentHealth > 0)
        {
            return false;
        }

        Die();
        return true;
    }

    public void FlashOnHit(float duration)
    {
        if (_spriteRenderer == null || duration <= 0f || _isDead)
        {
            return;
        }

        if (!_isHitFeedbackActive)
        {
            _hitFlashOriginalColor = _spriteRenderer.color;
        }

        _spriteRenderer.color = Color.white;
        _hitFeedbackEndUnscaledTime = Time.unscaledTime + duration;
        _isHitFeedbackActive = true;
    }

    private void RestoreHitFlashColor()
    {
        if (_spriteRenderer != null && !_isDead)
        {
            _spriteRenderer.color = _hitFlashOriginalColor;
        }

        _isHitFeedbackActive = false;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            ApplySizeAndVisual();
        }
    }
#endif

    private void ApplySizeAndVisual()
    {
        transform.localScale = new Vector3(_sizeScale, _sizeScale, 1f);

        var renderer = GetComponent<SpriteRenderer>();
        if (renderer == null)
        {
            return;
        }

        renderer.sprite = _bossSprite != null ? _bossSprite : GetSquareSprite();
        renderer.color = _color;
        renderer.sortingOrder = 1;
        MatchColliderToSprite(renderer.sprite);
    }

    private void Die()
    {
        if (_isDead)
        {
            return;
        }

        _isDead = true;
        _deathStartTime = Time.time;
        _deathFrameIndex = -1;
        _deathStartColor = GetDeathStartColor();
        PlayDeathSound();
        HideHealthBar();
        StopMotion();
        IgnorePlayerCollisions();
        DisableBossBehaviours();
        DestroyActiveBossSpikes();
        UpdateDeathSprite();
        UpdateDeathColor();
    }

    private void PlayDeathSound()
    {
        SfxAudioPlayer.Play(_deathClip, transform.position, _deathVolume, _deathClipStartTime);
    }

    private Color GetDeathStartColor()
    {
        if (_isHitFeedbackActive)
        {
            _isHitFeedbackActive = false;
            return _hitFlashOriginalColor;
        }

        return _spriteRenderer != null ? _spriteRenderer.color : _color;
    }

    private void UpdateDeathColor()
    {
        if (_spriteRenderer == null)
        {
            return;
        }

        var fadeStartTime = _deathStartTime + Mathf.Max(0f, _deathDarkenDelay);
        if (Time.time < fadeStartTime)
        {
            _spriteRenderer.color = _deathStartColor;
            return;
        }

        var duration = Mathf.Max(0f, _deathDarkenDuration);
        var progress = duration <= 0f
            ? 1f
            : Mathf.Clamp01((Time.time - fadeStartTime) / duration);
        _spriteRenderer.color = Color.Lerp(_deathStartColor, _deathColor, progress);
    }

    private void StopMotion()
    {
        if (_rigid == null)
        {
            return;
        }

        _rigid.linearVelocity = Vector2.zero;
        _rigid.angularVelocity = 0f;
        _rigid.simulated = true;
        _rigid.bodyType = RigidbodyType2D.Dynamic;
        _rigid.gravityScale = _gravityScale;
        _rigid.constraints = RigidbodyConstraints2D.FreezeRotation;
    }

    private void IgnorePlayerCollisions()
    {
        var player = GameObject.Find("Player");
        if (player == null)
        {
            return;
        }

        var colliders = GetComponentsInChildren<Collider2D>();
        var playerColliders = player.GetComponentsInChildren<Collider2D>();
        for (int i = 0; i < colliders.Length; i++)
        {
            for (int j = 0; j < playerColliders.Length; j++)
            {
                if (colliders[i] != null && playerColliders[j] != null)
                {
                    Physics2D.IgnoreCollision(colliders[i], playerColliders[j], true);
                }
            }
        }
    }

    private void DisableBossBehaviours()
    {
        var behaviours = GetComponents<Behaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] != null && behaviours[i] != this && !(behaviours[i] is Collider2D))
            {
                behaviours[i].enabled = false;
            }
        }
    }

    private void DestroyActiveBossSpikes()
    {
        var spikeDamages = FindObjectsByType<BossGroundSpikeDamage>(FindObjectsSortMode.None);
        for (int i = 0; i < spikeDamages.Length; i++)
        {
            if (spikeDamages[i] != null)
            {
                Destroy(spikeDamages[i].gameObject);
            }
        }
    }

    private void HideHealthBar()
    {
        if (_healthFillImage == null)
        {
            return;
        }

        var canvas = _healthFillImage.GetComponentInParent<Canvas>();
        if (canvas != null)
        {
            canvas.gameObject.SetActive(false);
        }
    }

    private void UpdateDeathSprite()
    {
        if (_spriteRenderer == null || _deathFrames == null || _deathFrames.Length == 0)
        {
            return;
        }

        if (_deathFrames.Length == 1 || _deathFrameRate <= 0f)
        {
            SetDeathFrame(_deathFrames.Length - 1);
            return;
        }

        var frameIndex = Mathf.FloorToInt((Time.time - _deathStartTime) * _deathFrameRate);
        frameIndex = Mathf.Min(frameIndex, _deathFrames.Length - 1);
        SetDeathFrame(frameIndex);
    }

    private void SetDeathFrame(int frameIndex)
    {
        if (frameIndex == _deathFrameIndex || frameIndex < 0 || frameIndex >= _deathFrames.Length)
        {
            return;
        }

        _deathFrameIndex = frameIndex;
        var anchorBeforeFrameChange = GetRendererBottomCenter();
        _spriteRenderer.sprite = _deathFrames[frameIndex];
        KeepDeathAnchorInPlace(anchorBeforeFrameChange);
        MatchColliderToSprite(_spriteRenderer.sprite);
    }

    private Vector3 GetRendererBottomCenter()
    {
        if (_spriteRenderer == null)
        {
            return transform.position;
        }

        var bounds = _spriteRenderer.bounds;
        return new Vector3(bounds.center.x, bounds.min.y, transform.position.z);
    }

    private void KeepDeathAnchorInPlace(Vector3 targetAnchor)
    {
        var currentAnchor = GetRendererBottomCenter();
        var offset = targetAnchor - currentAnchor;
        offset.z = 0f;
        transform.position += offset;
    }

    private void MatchColliderToSprite(Sprite sprite)
    {
        var boxCollider = GetComponent<BoxCollider2D>();
        if (boxCollider == null || sprite == null)
        {
            return;
        }

        boxCollider.offset = sprite.bounds.center;
        boxCollider.size = sprite.bounds.size;
    }

    private void CreateHealthBar()
    {
        var canvasObject = new GameObject("BossHealthCanvas");
        canvasObject.transform.SetParent(transform);

        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        canvasObject.AddComponent<GraphicRaycaster>();

        var background = CreateBarImage("BossHealthBarBackground", canvasObject.transform, new Color(0.12f, 0.04f, 0.04f, 0.9f));
        var bgRect = background.rectTransform;
        bgRect.anchorMin = new Vector2(0.5f, 1f);
        bgRect.anchorMax = new Vector2(0.5f, 1f);
        bgRect.pivot = new Vector2(0.5f, 1f);
        bgRect.anchoredPosition = new Vector2(0f, -28f);
        bgRect.sizeDelta = new Vector2(520f, 28f);

        _healthFillImage = CreateBarImage("BossHealthBarFill", background.transform, new Color(0.85f, 0.08f, 0.08f, 1f));
        _healthFillImage.type = Image.Type.Filled;
        _healthFillImage.fillMethod = Image.FillMethod.Horizontal;
        _healthFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;

        var fillRect = _healthFillImage.rectTransform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(3f, 3f);
        fillRect.offsetMax = new Vector2(-3f, -3f);

        _maxHealthText = CreateBarText("BossHealthMaxText", canvasObject.transform);
        var textRect = _maxHealthText.rectTransform;
        textRect.anchorMin = new Vector2(0.5f, 1f);
        textRect.anchorMax = new Vector2(0.5f, 1f);
        textRect.pivot = new Vector2(0f, 1f);
        textRect.anchoredPosition = new Vector2(268f, -28f);
        textRect.sizeDelta = new Vector2(96f, 28f);
    }

    private static Text CreateBarText(string objectName, Transform parent)
    {
        var textObject = new GameObject(objectName);
        textObject.transform.SetParent(parent, false);

        var text = textObject.AddComponent<Text>();
        text.font = GameUIFont.Bold;
        text.fontSize = 22;
        text.fontStyle = FontStyle.Normal;
        text.color = Color.white;
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        return text;
    }

    private static Image CreateBarImage(string objectName, Transform parent, Color color)
    {
        var imageObject = new GameObject(objectName);
        imageObject.transform.SetParent(parent, false);

        var image = imageObject.AddComponent<Image>();
        image.sprite = GetSquareSprite();
        image.color = color;
        return image;
    }

    private void UpdateHealthBar()
    {
        if (_healthFillImage == null)
        {
            return;
        }

        _healthFillImage.fillAmount = _effectiveMaxHealth <= 0 ? 0f : _currentHealth / (float)_effectiveMaxHealth;

        if (_maxHealthText != null)
        {
            _maxHealthText.text = _effectiveMaxHealth.ToString();
        }
    }

    private static Sprite GetSquareSprite()
    {
        if (_squareSprite != null)
        {
            return _squareSprite;
        }

        var texture = new Texture2D(8, 8);
        var pixels = new Color[64];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = Color.white;
        }

        texture.SetPixels(pixels);
        texture.Apply();
        texture.filterMode = FilterMode.Point;

        _squareSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, 8f, 8f),
            new Vector2(0.5f, 0.5f),
            8f
        );

        return _squareSprite;
    }
}
