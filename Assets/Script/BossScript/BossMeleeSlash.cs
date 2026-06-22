using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 커맨드 5·6: 근접 검기. 반원 경고(Warning) → 베기(Slash) → (선택) 연속 베기.
/// _commandKey Alpha5=수평 베기(5), Alpha6=대공 베기(6, TowardPlayer 또는 Up 모드).
/// BossAttackAI _command5/_command6 / 근거리·공중 가중치와 연결된다.
/// </summary>
public class BossMeleeSlash : MonoBehaviour
{
    [SerializeField] private KeyCode _commandKey = KeyCode.Alpha5;
    [SerializeField] private KeyCode _alternateCommandKey = KeyCode.Keypad5;
    // _warningDuration: 값을 늘리면 → 빨간 반원 경고가 더 오래 표시(회피 시간↑).
    [SerializeField] private float _warningDuration = 0.75f;
    // _slashDuration: 값을 늘리면 → 베기 판정·애니메이션 지속↑. 스프라이트 시트 사용 시 프레임 수로 자동 계산될 수 있음.
    [SerializeField] private float _slashDuration = 0.16f;
    [SerializeField] private float _recoveryDuration = 0.25f;
    [SerializeField] private float _commandCooldown = 1f;
    // _attackRange: 값을 늘리면 → 히트박스 중심이 보스에서 더 멀리(사거리↑).
    [SerializeField] private float _attackRange = 0.75f;
    [SerializeField] private float _attackHitRadius = 0.55f;
    [SerializeField] private float _slashScale = 1.55f;
    [SerializeField] private float _slashScaleXMultiplier = 1.15f;
    [SerializeField] private float _slashScaleYMultiplier = 1f;
    [SerializeField] private float _slashRotationOffset;
    // _slashHitboxLength/WidthMultiplier: 값을 키우면 → 실제 타격 판정이 더 넓어짐.
    [SerializeField] private float _slashHitboxLengthMultiplier = 2f;
    [SerializeField] private float _slashHitboxWidthMultiplier = 1.7f;
    [SerializeField] private Texture2D _slashSpriteSheet;
    [SerializeField] private int _slashColumns = 4;
    [SerializeField] private int _slashRows = 3;
    [SerializeField] private float _slashFrameRate = 48f;
    // _directionMode: TowardPlayer → 플레이어 방향, Up → 위쪽(대공용 커맨드6에 사용).
    [SerializeField] private AttackDirectionMode _directionMode = AttackDirectionMode.TowardPlayer;
    // _slashCount / _slashInterval: 연속 베기 횟수·간격. _slashCount>1이면 Interval 상태를 거침.
    [SerializeField] private int _slashCount = 1;
    [SerializeField] private float _slashInterval = 0.08f;
    [FormerlySerializedAs("_flipSecondSlash")]
    [SerializeField] private bool _flipSecondSlashVertically;
    // _warningRadius: 값을 키우면 → 경고 반원 크기↑.
    [FormerlySerializedAs("_attackRadius")]
    [SerializeField] private float _warningRadius = 3f;
    [SerializeField] private float _warningPositionOffset;
    [SerializeField] private int _damage = 1;
    [SerializeField] private LayerMask _hitLayer = ~0;
    [SerializeField] private Color _warningColor = new Color(1f, 0f, 0f, 0.35f);
    [SerializeField] private Color _slashColor = new Color(0.1f, 0.55f, 1f, 0.85f);
    [Header("오디오")]
    [SerializeField] private AudioClip[] _slashClips;
    [SerializeField] private float _slashVolume = 1f;
    [SerializeField] private float _slashClipStartTime;

    private enum AttackDirectionMode
    {
        TowardPlayer,
        Up
    }

    private enum AttackState
    {
        Idle,
        Warning,
        Slash,
        Interval,
        Recovery
    }

    private BossController _bossController;
    private Transform _target;
    private PlayerEnemyCollision _playerHealth;
    private Collider2D[] _playerColliders;
    private Collider2D[] _bossColliders;
    private SpriteRenderer _warningRenderer;
    private SpriteRenderer _slashRenderer;
    private Sprite _halfCircleSprite;
    private Sprite[] _slashFrames;
    private Texture2D _slashRuntimeTexture;
    private Material _slashMaterial;
    private AttackState _state;
    private float _stateStartTime;
    private float _stateEndTime;
    private float _nextCommandTime;
    private Vector2 _attackDirection = Vector2.right;
    private bool _hasDamagedThisSlash;
    private int _currentSlashIndex;

    public bool IsCommandActive => _state != AttackState.Idle;

    public bool UsesCommandKey(KeyCode key)
    {
        return _commandKey == key || _alternateCommandKey == key;
    }

    private bool IsAntiAirSlash => _directionMode == AttackDirectionMode.Up;

    private float EffectiveWarningDuration =>
        BossLearningMemory.GetMeleeSlashWarningDuration(_warningDuration, IsAntiAirSlash);

    public bool TryStartAttack()
    {
        return StartAttack();
    }

    private void Awake()
    {
        _bossController = GetComponent<BossController>();
        _bossColliders = GetComponents<Collider2D>();
        RefreshTargetIfNeeded();
        CreateVisuals();
        CreateSlashFrames();
        SetVisuals(false, false);
        PreloadSlashClips();
    }

    private void Update()
    {
        if (Input.GetKeyDown(_commandKey) || IsAlternateCommandKeyDown())
        {
            StartAttack();
        }

        switch (_state)
        {
            case AttackState.Warning:
                UpdateWarning();
                break;
            case AttackState.Slash:
                UpdateSlash();
                break;
            case AttackState.Interval:
                UpdateInterval();
                break;
            case AttackState.Recovery:
                UpdateRecovery();
                break;
        }
    }

    private bool StartAttack()
    {
        RefreshTargetIfNeeded();

        if (_target == null || _state != AttackState.Idle || Time.time < _nextCommandTime)
        {
            return false;
        }

        _attackDirection = GetAttackDirection();
        _bossController?.FaceDirection(_attackDirection.x);
        _currentSlashIndex = 0;
        _hasDamagedThisSlash = false;
        BossLearningMemory.BeginMeleeSlashAttack(IsAntiAirSlash);
        StartState(AttackState.Warning, EffectiveWarningDuration);
        PositionVisuals();
        SetVisuals(true, false);
        return true;
    }

    private bool IsAlternateCommandKeyDown()
    {
        return _alternateCommandKey != KeyCode.None && Input.GetKeyDown(_alternateCommandKey);
    }

    private void UpdateWarning()
    {
        PositionVisuals();

        if (Time.time >= _stateEndTime)
        {
            StartSlash();
        }
    }

    private void StartSlash()
    {
        StartState(AttackState.Slash, _slashDuration);
        PositionVisuals();
        SetSlashFrame(0);
        ApplySlashFlip();
        SetVisuals(false, true);
        PlaySlashSound();
        TryDamagePlayer();
    }

    private void PlaySlashSound()
    {
        if (_slashClips == null || _slashClips.Length == 0)
        {
            return;
        }

        var clip = _slashClips[_currentSlashIndex % _slashClips.Length];
        SfxAudioPlayer.Play(clip, transform.position, _slashVolume, _slashClipStartTime);
    }

    private void PreloadSlashClips()
    {
        if (_slashClips == null)
        {
            return;
        }

        for (int i = 0; i < _slashClips.Length; i++)
        {
            SfxAudioPlayer.Preload(_slashClips[i]);
        }
    }

    private void UpdateSlash()
    {
        PositionVisuals();
        UpdateSlashFrame();
        TryDamagePlayer();

        if (Time.time < _stateEndTime)
        {
            return;
        }

        SetVisuals(false, false);
        if (_currentSlashIndex + 1 < Mathf.Max(1, _slashCount))
        {
            _currentSlashIndex++;
            _hasDamagedThisSlash = false;
            StartState(AttackState.Interval, _slashInterval);
            return;
        }

        StartState(AttackState.Recovery, _recoveryDuration);
    }

    private void UpdateInterval()
    {
        if (Time.time < _stateEndTime)
        {
            return;
        }

        StartSlash();
    }

    private void UpdateRecovery()
    {
        if (Time.time < _stateEndTime)
        {
            return;
        }

        BossLearningMemory.EndMeleeSlashAttack(IsAntiAirSlash);
        _state = AttackState.Idle;
        _nextCommandTime = Time.time + _commandCooldown;
    }

    // Slash 상태에서 OverlapBox로 1회 피해. _attackRange·히트박스 multiplier로 판정 크기 조절.
    private void TryDamagePlayer()
    {
        if (_hasDamagedThisSlash || _playerHealth == null || !IsPlayerInsideAttackHitbox())
        {
            return;
        }

        _hasDamagedThisSlash = _playerHealth.TakeDamageFromEnemy(_damage, transform.position);
        if (_hasDamagedThisSlash)
        {
            BossLearningMemory.RecordMeleeSlashHit(IsAntiAirSlash);
        }
    }

    private bool IsPlayerInsideAttackHitbox()
    {
        var hitCenter = GetHitCenter();
        var hitboxSize = GetSlashHitboxSize();
        var hitboxAngle = Mathf.Atan2(_attackDirection.y, _attackDirection.x) * Mathf.Rad2Deg;
        var hits = Physics2D.OverlapBoxAll(hitCenter, hitboxSize, hitboxAngle, _hitLayer);

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null || hits[i].transform.IsChildOf(transform))
            {
                continue;
            }

            if (hits[i].GetComponentInParent<PlayerEnemyCollision>() == _playerHealth)
            {
                return true;
            }
        }

        return IsPlayerColliderInsideAttackHitbox();
    }

    private bool IsPlayerColliderInsideAttackHitbox()
    {
        if (_playerColliders == null)
        {
            return false;
        }

        for (int i = 0; i < _playerColliders.Length; i++)
        {
            if (_playerColliders[i] != null && IsBoundsInsideAttackHitbox(_playerColliders[i].bounds))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsBoundsInsideAttackHitbox(Bounds bounds)
    {
        return IsPointInsideAttackHitbox(bounds.center)
            || IsPointInsideAttackHitbox(bounds.min)
            || IsPointInsideAttackHitbox(bounds.max)
            || IsPointInsideAttackHitbox(new Vector2(bounds.min.x, bounds.max.y))
            || IsPointInsideAttackHitbox(new Vector2(bounds.max.x, bounds.min.y));
    }

    private bool IsPointInsideAttackHitbox(Vector2 point)
    {
        var hitCenter = GetHitCenter();
        var hitboxSize = GetSlashHitboxSize();
        var forward = _attackDirection.sqrMagnitude > 0.001f ? _attackDirection.normalized : Vector2.right;
        var right = new Vector2(-forward.y, forward.x);
        var offset = point - hitCenter;
        var halfLength = hitboxSize.x * 0.5f;
        var halfWidth = hitboxSize.y * 0.5f;

        return Mathf.Abs(Vector2.Dot(offset, forward)) <= halfLength
            && Mathf.Abs(Vector2.Dot(offset, right)) <= halfWidth;
    }

    private void StartState(AttackState nextState, float duration)
    {
        _state = nextState;
        _stateStartTime = Time.time;
        _stateEndTime = Time.time + Mathf.Max(0.001f, duration);
    }

    private void RefreshTargetIfNeeded()
    {
        if (_target != null && _playerHealth != null && _playerColliders != null)
        {
            return;
        }

        var player = GameObject.Find("Player");
        if (player == null)
        {
            return;
        }

        _target = player.transform;
        _playerHealth = player.GetComponent<PlayerEnemyCollision>();
        _playerColliders = player.GetComponentsInChildren<Collider2D>();
    }

    private Vector2 GetAttackDirection()
    {
        if (_directionMode == AttackDirectionMode.Up)
        {
            return Vector2.up;
        }

        return GetDirectionToTarget();
    }

    private Vector2 GetDirectionToTarget()
    {
        if (_target == null)
        {
            return _attackDirection.sqrMagnitude > 0.001f ? _attackDirection.normalized : Vector2.right;
        }

        var direction = (Vector2)(_target.position - transform.position);
        return direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.right;
    }

    private void CreateVisuals()
    {
        _halfCircleSprite = CreateHalfCircleSprite();

        var warningObject = new GameObject("BossMeleeWarning");
        warningObject.transform.SetParent(transform);
        _warningRenderer = warningObject.AddComponent<SpriteRenderer>();
        _warningRenderer.sprite = _halfCircleSprite;
        _warningRenderer.color = _warningColor;
        _warningRenderer.sortingOrder = 12;

        var slashObject = new GameObject("BossMeleeSlashVisual");
        slashObject.transform.SetParent(transform);
        _slashRenderer = slashObject.AddComponent<SpriteRenderer>();
        _slashRenderer.sprite = _halfCircleSprite;
        _slashRenderer.color = _slashColor;
        ApplyAdditiveSlashMaterial();
        _slashRenderer.sortingOrder = 13;
    }

    private void PositionVisuals()
    {
        PositionVisual(_warningRenderer, 1f);
        PositionSlashVisual();
    }

    private void PositionVisual(SpriteRenderer renderer, float scaleMultiplier)
    {
        if (renderer == null)
        {
            return;
        }

        var angle = Mathf.Atan2(_attackDirection.y, _attackDirection.x) * Mathf.Rad2Deg;
        var warningOffset = GetBossForwardExtent() + _warningPositionOffset;
        renderer.transform.localPosition = GetLocalPositionForWorldOffset(_attackDirection * warningOffset);
        renderer.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        renderer.transform.localScale = GetLocalScaleForWorldSize(_warningRadius * 2f * scaleMultiplier);
    }

    private void PositionSlashVisual()
    {
        if (_slashRenderer == null)
        {
            return;
        }

        var angle = Mathf.Atan2(_attackDirection.y, _attackDirection.x) * Mathf.Rad2Deg;
        _slashRenderer.transform.localPosition = GetLocalPositionForWorldOffset(_attackDirection * _attackRange);
        _slashRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, angle + _slashRotationOffset);
        _slashRenderer.transform.localScale = _slashFrames != null && _slashFrames.Length > 0
            ? GetLocalScaleForWorldSize(new Vector2(
                _slashScale * _slashScaleXMultiplier,
                _slashScale * _slashScaleYMultiplier
            ))
            : GetLocalScaleForWorldSize(new Vector2(1.6f, 0.55f));
    }

    private void CreateSlashFrames()
    {
        if (_slashSpriteSheet == null || _slashColumns <= 0 || _slashRows <= 0)
        {
            return;
        }

        var frameCount = _slashColumns * _slashRows;
        _slashFrames = new Sprite[frameCount];
        _slashRuntimeTexture = CreateTransparentSlashTexture(_slashSpriteSheet);
        var sourceTexture = _slashRuntimeTexture != null ? _slashRuntimeTexture : _slashSpriteSheet;
        var cellWidth = sourceTexture.width / _slashColumns;
        var cellHeight = sourceTexture.height / _slashRows;

        for (int row = 0; row < _slashRows; row++)
        {
            for (int column = 0; column < _slashColumns; column++)
            {
                var index = row * _slashColumns + column;
                var rect = new Rect(
                    column * cellWidth,
                    (_slashRows - 1 - row) * cellHeight,
                    cellWidth,
                    cellHeight
                );

                _slashFrames[index] = Sprite.Create(
                    sourceTexture,
                    rect,
                    new Vector2(0.5f, 0.5f),
                    100f
                );
            }
        }

        if (_slashFrameRate > 0f)
        {
            _slashDuration = _slashFrames.Length / _slashFrameRate;
        }
    }

    private void UpdateSlashFrame()
    {
        if (_slashFrames == null || _slashFrames.Length == 0 || _slashFrameRate <= 0f)
        {
            return;
        }

        var elapsed = Time.time - _stateStartTime;
        var frameIndex = Mathf.Clamp(Mathf.FloorToInt(elapsed * _slashFrameRate), 0, _slashFrames.Length - 1);
        SetSlashFrame(frameIndex);
    }

    private void SetSlashFrame(int frameIndex)
    {
        if (_slashRenderer == null || _slashFrames == null || _slashFrames.Length == 0)
        {
            return;
        }

        _slashRenderer.sprite = _slashFrames[Mathf.Clamp(frameIndex, 0, _slashFrames.Length - 1)];
    }

    private void ApplySlashFlip()
    {
        if (_slashRenderer != null)
        {
            _slashRenderer.flipX = false;
            _slashRenderer.flipY = _flipSecondSlashVertically && _currentSlashIndex == 1;
        }
    }

    private Vector2 GetHitCenter()
    {
        return (Vector2)transform.position + _attackDirection * _attackRange;
    }

    private Vector2 GetSlashHitboxSize()
    {
        return new Vector2(
            _attackRange * 2f * _slashHitboxLengthMultiplier,
            _attackHitRadius * 2f * _slashHitboxWidthMultiplier * _slashScaleYMultiplier
        );
    }

    private Vector3 GetLocalScaleForWorldSize(float worldSize)
    {
        return GetLocalScaleForWorldSize(new Vector2(worldSize, worldSize));
    }

    private Vector3 GetLocalScaleForWorldSize(Vector2 worldSize)
    {
        var parentScale = transform.lossyScale;
        var scaleX = Mathf.Abs(parentScale.x) > 0.001f ? worldSize.x / Mathf.Abs(parentScale.x) : worldSize.x;
        var scaleY = Mathf.Abs(parentScale.y) > 0.001f ? worldSize.y / Mathf.Abs(parentScale.y) : worldSize.y;
        return new Vector3(scaleX, scaleY, 1f);
    }

    private Vector3 GetLocalPositionForWorldOffset(Vector2 worldOffset)
    {
        var parentScale = transform.lossyScale;
        var x = Mathf.Abs(parentScale.x) > 0.001f ? worldOffset.x / parentScale.x : worldOffset.x;
        var y = Mathf.Abs(parentScale.y) > 0.001f ? worldOffset.y / parentScale.y : worldOffset.y;
        return new Vector3(x, y, 0f);
    }

    private float GetBossForwardExtent()
    {
        if (_bossColliders == null || _bossColliders.Length == 0)
        {
            return 0f;
        }

        var origin = (Vector2)transform.position;
        var forward = _attackDirection.sqrMagnitude > 0.001f ? _attackDirection.normalized : Vector2.right;
        var maxExtent = 0f;

        for (int i = 0; i < _bossColliders.Length; i++)
        {
            if (_bossColliders[i] == null)
            {
                continue;
            }

            maxExtent = Mathf.Max(maxExtent, GetBoundsForwardExtent(_bossColliders[i].bounds, origin, forward));
        }

        return maxExtent;
    }

    private static float GetBoundsForwardExtent(Bounds bounds, Vector2 origin, Vector2 forward)
    {
        var maxExtent = 0f;
        maxExtent = Mathf.Max(maxExtent, Vector2.Dot((Vector2)bounds.min - origin, forward));
        maxExtent = Mathf.Max(maxExtent, Vector2.Dot((Vector2)bounds.max - origin, forward));
        maxExtent = Mathf.Max(maxExtent, Vector2.Dot(new Vector2(bounds.min.x, bounds.max.y) - origin, forward));
        maxExtent = Mathf.Max(maxExtent, Vector2.Dot(new Vector2(bounds.max.x, bounds.min.y) - origin, forward));
        return Mathf.Max(0f, maxExtent);
    }

    private Texture2D CreateTransparentSlashTexture(Texture2D source)
    {
        var previousActive = RenderTexture.active;
        var renderTexture = RenderTexture.GetTemporary(
            source.width,
            source.height,
            0,
            RenderTextureFormat.ARGB32
        );

        Graphics.Blit(source, renderTexture);
        RenderTexture.active = renderTexture;

        var transparentTexture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        transparentTexture.ReadPixels(new Rect(0f, 0f, source.width, source.height), 0, 0);
        transparentTexture.Apply(false);

        RenderTexture.active = previousActive;
        RenderTexture.ReleaseTemporary(renderTexture);

        var pixels = transparentTexture.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
        {
            var brightness = Mathf.Max(pixels[i].r, Mathf.Max(pixels[i].g, pixels[i].b));
            pixels[i].a = brightness <= 12 ? (byte)0 : (byte)brightness;
        }

        transparentTexture.SetPixels32(pixels);
        transparentTexture.Apply(false);
        return transparentTexture;
    }

    private void ApplyAdditiveSlashMaterial()
    {
        if (_slashRenderer == null)
        {
            return;
        }

        var shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            return;
        }

        _slashMaterial = new Material(shader);
        _slashMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
        _slashMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        _slashMaterial.SetInt("_ZWrite", 0);
        _slashMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        _slashRenderer.sharedMaterial = _slashMaterial;
    }

    private void SetVisuals(bool showWarning, bool showSlash)
    {
        if (_warningRenderer != null)
        {
            _warningRenderer.enabled = showWarning;
        }

        if (_slashRenderer != null)
        {
            _slashRenderer.enabled = showSlash;
        }
    }

    private void OnDisable()
    {
        SetVisuals(false, false);
    }

    private void OnDestroy()
    {
        DestroySprites(_slashFrames);

        if (_slashRuntimeTexture != null)
        {
            Destroy(_slashRuntimeTexture);
        }

        if (_slashMaterial != null)
        {
            Destroy(_slashMaterial);
        }

        if (_halfCircleSprite != null)
        {
            Destroy(_halfCircleSprite.texture);
            Destroy(_halfCircleSprite);
        }
    }

    private static Sprite CreateHalfCircleSprite()
    {
        const int textureSize = 128;
        var texture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false);
        var pixels = new Color32[textureSize * textureSize];
        var center = new Vector2((textureSize - 1) * 0.5f, (textureSize - 1) * 0.5f);
        var radius = (textureSize - 1) * 0.5f;
        var radiusSqr = radius * radius;

        for (int y = 0; y < textureSize; y++)
        {
            for (int x = 0; x < textureSize; x++)
            {
                var offset = new Vector2(x, y) - center;
                var insideRightHalfCircle = offset.x >= 0f && offset.sqrMagnitude <= radiusSqr;
                pixels[y * textureSize + x] = insideRightHalfCircle
                    ? new Color32(255, 255, 255, 255)
                    : new Color32(255, 255, 255, 0);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false);
        texture.filterMode = FilterMode.Point;

        return Sprite.Create(
            texture,
            new Rect(0f, 0f, textureSize, textureSize),
            new Vector2(0.5f, 0.5f),
            textureSize
        );
    }

    private static void DestroySprites(Sprite[] sprites)
    {
        if (sprites == null)
        {
            return;
        }

        for (int i = 0; i < sprites.Length; i++)
        {
            if (sprites[i] != null)
            {
                Destroy(sprites[i]);
            }
        }
    }
}
