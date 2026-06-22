using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Aiming Point 방향으로 근접 공격을 수행하는 클래스
/// </summary>
public class PlayerMeleeAttack : MonoBehaviour
{
    private const int MeleeDamage = 5;
    private const float DownAttackThreshold = -0.35f;

    [SerializeField] private AimingPoint _aimingPoint;
    [SerializeField] private float _attackRange = 0.75f;
    [SerializeField] private float _attackRadius = 0.55f;
    [SerializeField] private float _attackCooldown = 0.35f;
    [SerializeField] private float _moveSlowDurationAfterAttack = 0.2f;
    [SerializeField] private float _moveSlowMultiplierAfterAttack = 0.6f;
    [SerializeField] private float _shootLockDurationAfterAttack = 0.3f;

    [Header("오디오")]
    [SerializeField] private AudioClip _swordClip;
    [SerializeField] private float _swordVolume = 1f;
    [SerializeField] private float _swordClipStartTime;
    [SerializeField] private AudioClip _bossHitClip;
    [SerializeField] private float _bossHitVolume = 1f;
    [SerializeField] private float _bossHitClipStartTime;

    [SerializeField] private float _slashDisplayDuration = 0.12f;
    [SerializeField] private Texture2D _slashSpriteSheet;
    [SerializeField] private int _slashColumns = 4;
    [SerializeField] private int _slashRows = 3;
    [SerializeField] private float _slashFrameRate = 48f;
    [SerializeField] private float _slashScale = 0.65f;
    [SerializeField] private Color _slashColor = new Color(1f, 0.85f, 0.2f, 0.8f);
    [SerializeField] private float _slashRotationOffset;
    [SerializeField] private float _slashHitboxLengthMultiplier = 2f;
    [SerializeField] private float _slashHitboxWidthMultiplier = 1.7f;
    [SerializeField] private float _hitRecoilForceX = 3f;
    [SerializeField] private float _hitRecoilForceY = 4f;
    [SerializeField] private float _hitRecoilDurationX = 0.1f;
    [SerializeField] private float _hitRecoilDurationY = 0.2f;
    [SerializeField] private float _bossHitStopDuration = 0.08f;
    [SerializeField] private float _bossHitShakeDuration = 0.7f;
    [SerializeField] private float _bossHitShakeMagnitude = 0.05f;
    [SerializeField] private float _bossHitFlashDuration = 0.04f;

    [Header("Boss Hit Impact")]
    [SerializeField] private GameObject _bossHitImpactPrefab;
    [SerializeField] private float _bossHitImpactScale = 1f;
    [SerializeField] private int _bossHitImpactSortingOrder = 20;
    [SerializeField] private Color _bossHitImpactColor = new Color(1f, 0.85f, 0.2f, 1f);
    [SerializeField] private float _bossHitImpactLifetime = 1f;
    [SerializeField] private LayerMask _hitLayer = ~0;

    private InputController _input;
    private Rigidbody2D _rigidbody;
    private Collider2D[] _selfColliders;
    private SpriteRenderer _slashRenderer;
    private Transform _slashTransform;
    private Sprite[] _slashFrames;
    private Texture2D _slashRuntimeTexture;
    private Material _slashMaterial;
    private CameraFollow _cameraFollow;
    private float _lastAttackTime = -999f;
    private float _moveSlowEndTime = -999f;
    private float _shootLockEndTime = -999f;
    private float _slashTimer;
    private float _slashDuration;
    private float _hitRecoilEndTimeX = -999f;
    private float _hitRecoilEndTimeY = -999f;
    private Vector2 _hitRecoilKnockback;
    private int _airMeleeBounceCount;
    private readonly HashSet<Enemy> _hitEnemies = new HashSet<Enemy>();

    public bool CanAttack => _aimingPoint != null && Time.time - _lastAttackTime >= _attackCooldown;
    public Vector2 AimDirection => _aimingPoint != null ? _aimingPoint.AimDirection : Vector2.right;
    public float MoveSpeedMultiplier => Time.time < _moveSlowEndTime ? _moveSlowMultiplierAfterAttack : 1f;
    public bool IsShootLockedAfterAttack => Time.time < _shootLockEndTime;
    public bool IsHitRecoilActive => IsHitRecoilActiveX || IsHitRecoilActiveY;
    public int AirMeleeBounceCount => _airMeleeBounceCount;
    public Vector2 HitRecoilKnockback => new Vector2(
        IsHitRecoilActiveX ? _hitRecoilKnockback.x : 0f,
        IsHitRecoilActiveY ? _hitRecoilKnockback.y : 0f
    );

    private bool IsHitRecoilActiveX => Time.time < _hitRecoilEndTimeX;
    private bool IsHitRecoilActiveY => Time.time < _hitRecoilEndTimeY;

    private void Awake()
    {
        _input = GetComponent<InputController>();
        _rigidbody = GetComponent<Rigidbody2D>();
        _selfColliders = GetComponents<Collider2D>();
        SfxAudioPlayer.Preload(_swordClip);
        SfxAudioPlayer.Preload(_bossHitClip);

        _cameraFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (_cameraFollow == null)
        {
            _cameraFollow = FindFirstObjectByType<CameraFollow>();
        }

        if (_aimingPoint == null)
        {
            _aimingPoint = GetComponentInChildren<AimingPoint>();
        }

        CreateSlashVisual();
        CreateSlashFrames();
        _input.OnAttackEvent += HandleAttack;
    }

    private void Update()
    {
        UpdateSlashVisual();
    }

    /// <summary>
    /// 근접 공격 입력을 처리하는 함수
    /// </summary>
    private void HandleAttack()
    {
        if (!CanAttack)
        {
            return;
        }

        _lastAttackTime = Time.time;
        _moveSlowEndTime = Time.time + _moveSlowDurationAfterAttack;
        _shootLockEndTime = Time.time + _shootLockDurationAfterAttack;
        PlayerBehaviorTracker.Active?.RecordMeleePerformed();
        PlaySwordSound();

        var direction = _aimingPoint.AimDirection;
        var origin = (Vector2)transform.position;
        var hitCenter = origin + direction * _attackRange;

        var hitEnemy = DetectHits(direction, hitCenter);
        if (hitEnemy)
        {
            ApplyHitRecoil(direction);
        }

        ShowSlash(direction, hitCenter);
    }

    private void PlaySwordSound()
    {
        SfxAudioPlayer.Play(_swordClip, transform.position, _swordVolume, _swordClipStartTime);
    }

    private void PlayBossHitSound(Vector2 hitCenter)
    {
        SfxAudioPlayer.Play(_bossHitClip, hitCenter, _bossHitVolume, _bossHitClipStartTime);
    }

    /// <summary>
    /// 공격 범위 내 충돌체를 검사하는 함수
    /// </summary>
    private bool DetectHits(Vector2 direction, Vector2 hitCenter)
    {
        var hitboxSize = GetSlashHitboxSize();
        var hitboxAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        var hits = Physics2D.OverlapBoxAll(hitCenter, hitboxSize, hitboxAngle, _hitLayer);
        _hitEnemies.Clear();
        var hitEnemy = false;

        for (int i = 0; i < hits.Length; i++)
        {
            if (IsSelfCollider(hits[i]))
            {
                continue;
            }

            var enemy = hits[i].GetComponentInParent<Enemy>();
            if (enemy != null && _hitEnemies.Add(enemy))
            {
                if (enemy.IsDead)
                {
                    continue;
                }

                enemy.TakeDamage(MeleeDamage);
                PlayerBehaviorTracker.Active?.RecordBossMeleeHit();
                PlayBossHitFeedback(enemy, hits[i], direction, hitCenter);
                hitEnemy = true;
                Debug.Log($"근접 공격 적중: Enemy ({MeleeDamage})", hits[i].gameObject);
                continue;
            }

            Debug.Log($"근접 공격 적중: {hits[i].name}", hits[i].gameObject);
        }

        return hitEnemy;
    }

    private void PlayBossHitFeedback(Enemy enemy, Collider2D hitCollider, Vector2 attackDirection, Vector2 hitCenter)
    {
        HitStop.Instance?.Trigger(_bossHitStopDuration);

        if (_cameraFollow == null)
        {
            _cameraFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        }

        if (_cameraFollow != null)
        {
            _cameraFollow.Shake(_bossHitShakeDuration, _bossHitShakeMagnitude);
        }

        enemy.FlashOnHit(_bossHitFlashDuration);
        PlayBossHitSound(hitCenter);
        SpawnBossHitImpact(hitCollider, attackDirection, hitCenter);
    }

    private void SpawnBossHitImpact(Collider2D hitCollider, Vector2 attackDirection, Vector2 hitCenter)
    {
        if (_bossHitImpactPrefab == null)
        {
            return;
        }

        var impactPosition = GetBossHitImpactPosition(hitCollider, attackDirection, hitCenter);
        var direction = attackDirection.sqrMagnitude > 0.001f ? attackDirection.normalized : Vector2.right;
        var angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        var rotation = Quaternion.Euler(0f, 0f, angle);
        var impactObject = Instantiate(
            _bossHitImpactPrefab,
            new Vector3(impactPosition.x, impactPosition.y, 0f),
            rotation
        );

        impactObject.transform.localScale = Vector3.one * _bossHitImpactScale;
        ApplyBossHitImpactColor(impactObject);
        ApplyBossHitImpactRenderOrder(impactObject);
        Destroy(impactObject, Mathf.Max(0.1f, _bossHitImpactLifetime));
    }

    private void ApplyBossHitImpactColor(GameObject impactObject)
    {
        if (impactObject == null)
        {
            return;
        }

        var particleSystems = impactObject.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particleSystems.Length; i++)
        {
            var main = particleSystems[i].main;
            main.startColor = _bossHitImpactColor;
        }

        var renderers = impactObject.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
            {
                continue;
            }

            renderers[i].material.color = _bossHitImpactColor;
        }
    }

    private void ApplyBossHitImpactRenderOrder(GameObject impactObject)
    {
        if (impactObject == null)
        {
            return;
        }

        var renderers = impactObject.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
            {
                continue;
            }

            renderers[i].sortingOrder = _bossHitImpactSortingOrder;
        }
    }

    private Vector2 GetBossHitImpactPosition(Collider2D hitCollider, Vector2 attackDirection, Vector2 hitCenter)
    {
        if (hitCollider == null)
        {
            return hitCenter;
        }

        var direction = attackDirection.sqrMagnitude > 0.001f ? attackDirection.normalized : Vector2.right;
        var slashStart = hitCenter - direction * _attackRange;
        return hitCollider.ClosestPoint(slashStart);
    }

    private void ApplyHitRecoil(Vector2 attackDirection)
    {
        if (_rigidbody == null || attackDirection.sqrMagnitude < 0.001f)
        {
            return;
        }

        var normalizedAttackDirection = attackDirection.normalized;
        var recoilDirection = -normalizedAttackDirection;
        var shouldBounceUp = normalizedAttackDirection.y < DownAttackThreshold;
        var recoil = new Vector2(
            recoilDirection.x * _hitRecoilForceX,
            shouldBounceUp ? _hitRecoilForceY : 0f
        );
        _hitRecoilKnockback = recoil;

        var velocity = _rigidbody.linearVelocity;
        if (_hitRecoilForceX > 0f && Mathf.Abs(recoil.x) > 0.01f)
        {
            velocity.x = recoil.x;
            _hitRecoilEndTimeX = Time.time + _hitRecoilDurationX;
        }

        if (_hitRecoilForceY > 0f && shouldBounceUp)
        {
            velocity.y = Mathf.Max(velocity.y, _hitRecoilForceY);
            _hitRecoilEndTimeY = Time.time + _hitRecoilDurationY;
            _airMeleeBounceCount++;
        }

        _rigidbody.linearVelocity = velocity;
    }

    public void ResetAirMeleeBounceCount()
    {
        _airMeleeBounceCount = 0;
    }

    /// <summary>
    /// 근접 공격 이펙트를 표시하는 함수
    /// </summary>
    private void ShowSlash(Vector2 direction, Vector2 hitCenter)
    {
        if (_slashTransform == null)
        {
            return;
        }

        var angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        _slashTransform.localPosition = new Vector3(direction.x, direction.y, 0f) * _attackRange;
        _slashTransform.localRotation = Quaternion.Euler(0f, 0f, angle + _slashRotationOffset);

        if (_slashFrames != null && _slashFrames.Length > 0)
        {
            _slashRenderer.sprite = _slashFrames[0];
            _slashTransform.localScale = Vector3.one * _slashScale;
        }
        else
        {
            _slashTransform.localScale = new Vector3(1.6f, 0.55f, 1f);
        }

        _slashRenderer.enabled = true;
        _slashTimer = _slashDuration;
    }

    private void UpdateSlashVisual()
    {
        if (_slashRenderer == null || !_slashRenderer.enabled)
        {
            return;
        }

        _slashTimer -= Time.deltaTime;
        if (_slashTimer <= 0f)
        {
            _slashRenderer.enabled = false;
            return;
        }

        if (_slashFrames == null || _slashFrames.Length == 0 || _slashFrameRate <= 0f)
        {
            return;
        }

        var elapsed = _slashDuration - _slashTimer;
        var frameIndex = Mathf.Clamp(Mathf.FloorToInt(elapsed * _slashFrameRate), 0, _slashFrames.Length - 1);
        _slashRenderer.sprite = _slashFrames[frameIndex];
    }

    /// <summary>
    /// 공격 표시용 스프라이트를 생성하는 함수
    /// </summary>
    private void CreateSlashVisual()
    {
        var slashObject = new GameObject("MeleeSlash");
        slashObject.transform.SetParent(transform);

        _slashTransform = slashObject.transform;
        _slashRenderer = slashObject.AddComponent<SpriteRenderer>();

        var visualAnimator = GetComponent<PlayerVisualAnimator>();
        var playerRenderer = visualAnimator != null
            ? visualAnimator.VisualRenderer
            : GetComponent<SpriteRenderer>();
        if (playerRenderer != null)
        {
            _slashRenderer.sprite = playerRenderer.sprite;
        }

        _slashRenderer.color = _slashColor;
        ApplyAdditiveSlashMaterial();
        _slashRenderer.sortingOrder = 10;
        _slashRenderer.enabled = false;
    }

    private void CreateSlashFrames()
    {
        if (_slashSpriteSheet == null || _slashColumns <= 0 || _slashRows <= 0)
        {
            _slashDuration = _slashDisplayDuration;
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

        _slashDuration = _slashFrameRate > 0f
            ? _slashFrames.Length / _slashFrameRate
            : _slashDisplayDuration;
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

    private bool IsSelfCollider(Collider2D collider)
    {
        for (int i = 0; i < _selfColliders.Length; i++)
        {
            if (_selfColliders[i] == collider)
            {
                return true;
            }
        }

        return collider.transform.IsChildOf(transform);
    }

    private Vector2 GetSlashHitboxSize()
    {
        return new Vector2(
            _attackRange * 2f * _slashHitboxLengthMultiplier,
            _attackRadius * 2f * _slashHitboxWidthMultiplier
        );
    }

    private void OnDestroy()
    {
        if (_input != null)
        {
            _input.OnAttackEvent -= HandleAttack;
        }

        if (_slashFrames != null)
        {
            for (int i = 0; i < _slashFrames.Length; i++)
            {
                if (_slashFrames[i] != null)
                {
                    Destroy(_slashFrames[i]);
                }
            }
        }

        if (_slashRuntimeTexture != null)
        {
            Destroy(_slashRuntimeTexture);
        }

        if (_slashMaterial != null)
        {
            Destroy(_slashMaterial);
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (_aimingPoint == null)
        {
            return;
        }

        var origin = (Vector2)transform.position;
        var direction = Application.isPlaying
            ? _aimingPoint.AimDirection
            : Vector2.right;
        var hitCenter = origin + direction * _attackRange;

        Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.5f);
        Gizmos.matrix = Matrix4x4.TRS(
            hitCenter,
            Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg),
            Vector3.one
        );
        var hitboxSize = GetSlashHitboxSize();
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(hitboxSize.x, hitboxSize.y, 0f));
        Gizmos.matrix = Matrix4x4.identity;
    }
#endif
}
