using UnityEngine;

/// <summary>
/// Aiming Point 방향으로 산탄(여러 발)을 발사하는 클래스
/// </summary>
public class PlayerShoot : MonoBehaviour
{
    [SerializeField] private AimingPoint _aimingPoint;
    [SerializeField] private int _pelletCount = 5;
    [SerializeField] private float _spreadAngle = 38f;
    [SerializeField] private float _fireCooldown = 3f;
    [SerializeField] private float _maxRange = 8f;
    [SerializeField] private float _bulletSpeed = 14f;
    [SerializeField] private float _fireOffset = 0.55f;
    [SerializeField] private float _bulletScale = 0.22f;
    [SerializeField] private float _recoilForce = 5.5f;
    [SerializeField] private float _recoilDuration = 0.12f;
    [SerializeField] private float _moveLockDuration = 0.2f;
    [Header("오디오")]
    [SerializeField] private AudioClip _shootClip;
    [SerializeField] private AudioClip _reloadClip;
    [SerializeField] private float _shootVolume = 1f;
    [SerializeField] private float _reloadVolume = 1f;
    [SerializeField] private float _shootClipStartTime = 0.08f;
    [SerializeField] private float _reloadClipStartTime = 0f;
    [SerializeField] private float _reloadSoundLeadTime = 0.2f;

    private static Sprite _fallbackBulletSprite;

    private InputController _input;
    private Rigidbody2D _rigidbody;
    private PlayerMeleeAttack _playerMeleeAttack;
    private Sprite _bulletSprite;
    private float _lastFireTime = -999f;
    private bool _reloadSoundPlayed = true;
    private bool _isRecoilGravitySuppressed;
    private float _gravityScaleBeforeRecoil;

    /// <summary>
    /// 쿨다운이 끝나기까지 남은 시간(초)
    /// </summary>
    public float CooldownRemaining =>
        Mathf.Max(0f, _fireCooldown - (Time.time - _lastFireTime));

    /// <summary>
    /// 쿨다운 진행 비율 (1: 막 발사함, 0: 발사 가능)
    /// </summary>
    public float CooldownRatio =>
        _fireCooldown <= 0f ? 0f : Mathf.Clamp01(CooldownRemaining / _fireCooldown);

    /// <summary>
    /// 지금 발사 가능한지 여부
    /// </summary>
    public bool CanShoot => CooldownRemaining <= 0f
        && (_playerMeleeAttack == null || !_playerMeleeAttack.IsShootLockedAfterAttack);

    /// <summary>
    /// 반작용 넉백이 적용된 직후인지 (이동 감속 예외용)
    /// </summary>
    public bool IsRecoilActive => Time.time < _recoilEndTime;

    /// <summary>
    /// 이동 입력과 합성할 반작용 속도 (이동이 vel.x를 덮어쓰는 것 방지)
    /// </summary>
    public Vector2 RecoilKnockback =>
        IsRecoilActive ? _recoilKnockback : Vector2.zero;

    /// <summary>
    /// 사격 직후 좌우 이동 입력이 잠긴 상태인지
    /// </summary>
    public bool IsMoveLocked => Time.time < _moveLockEndTime;

    private float _recoilEndTime = -999f;
    private float _moveLockEndTime = -999f;
    private Vector2 _recoilKnockback;

    private void Awake()
    {
        _rigidbody = GetComponent<Rigidbody2D>();
        _playerMeleeAttack = GetComponent<PlayerMeleeAttack>();
        SfxAudioPlayer.Preload(_shootClip);
        SfxAudioPlayer.Preload(_reloadClip);
    }

    private void Start()
    {
        _input = GetComponent<InputController>();

        if (_aimingPoint == null)
        {
            _aimingPoint = FindFirstObjectByType<AimingPoint>();
        }

        CreateBulletSprite();

        if (_input == null)
        {
            Debug.LogError("PlayerShoot: InputController를 찾을 수 없습니다.");
            return;
        }

        _input.OnShootEvent += HandleShoot;
    }

    private void Update()
    {
        PlayReloadSoundBeforeReady();
    }

    private void FixedUpdate()
    {
        UpdateRecoilGravity();
    }

    private void CreateBulletSprite()
    {
        if (_fallbackBulletSprite == null)
        {
            const int textureSize = 16;
            const float pixelsPerUnit = 16f;

            var texture = new Texture2D(textureSize, textureSize);
            var pixels = new Color[textureSize * textureSize];
            var center = new Vector2((textureSize - 1) * 0.5f, (textureSize - 1) * 0.5f);
            var radius = textureSize * 0.5f - 1f;

            for (int y = 0; y < textureSize; y++)
            {
                for (int x = 0; x < textureSize; x++)
                {
                    var distance = Vector2.Distance(new Vector2(x, y), center);
                    var alpha = distance <= radius ? 1f : 0f;
                    pixels[y * textureSize + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;

            _fallbackBulletSprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, textureSize, textureSize),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit
            );
        }

        _bulletSprite = _fallbackBulletSprite;
    }

    /// <summary>
    /// 사격 입력 처리 (1회 입력 = 산탄 5발)
    /// </summary>
    private void HandleShoot()
    {
        if (_aimingPoint == null)
        {
            return;
        }

        if (!CanShoot)
        {
            return;
        }

        _lastFireTime = Time.time;
        _reloadSoundPlayed = false;
        PlayerBehaviorTracker.Active?.RecordShootPerformed();
        PlayOneShot(_shootClip, _shootVolume, _shootClipStartTime);

        var baseDirection = _aimingPoint.AimDirection;
        if (baseDirection.sqrMagnitude < 0.001f)
        {
            baseDirection = Vector2.right;
        }

        var spawnPos = (Vector2)transform.position + baseDirection * _fireOffset;
        ApplyRecoil(baseDirection);
        _moveLockEndTime = Time.time + _moveLockDuration;
        FireShotgun(spawnPos, baseDirection);
    }

    private void PlayReloadSoundBeforeReady()
    {
        if (_reloadSoundPlayed || _reloadClip == null || _fireCooldown <= 0f)
        {
            return;
        }

        if (CooldownRemaining > _reloadSoundLeadTime)
        {
            return;
        }

        _reloadSoundPlayed = true;
        PlayOneShot(_reloadClip, _reloadVolume, _reloadClipStartTime);
    }

    private void PlayOneShot(AudioClip clip, float volume, float startTime)
    {
        SfxAudioPlayer.Play(clip, transform.position, volume, startTime);
    }

    /// <summary>
    /// 발사 방향 정반대로 속도를 더해 반작용을 적용하는 함수
    /// </summary>
    private void ApplyRecoil(Vector2 fireDirection)
    {
        if (_rigidbody == null || _recoilForce <= 0f)
        {
            return;
        }

        var recoil = -fireDirection.normalized * _recoilForce;
        _recoilKnockback = recoil;
        _rigidbody.linearVelocity = recoil;
        _recoilEndTime = Time.time + _recoilDuration;
        SuppressGravityDuringRecoil();
    }

    private void SuppressGravityDuringRecoil()
    {
        if (!_isRecoilGravitySuppressed)
        {
            _gravityScaleBeforeRecoil = _rigidbody.gravityScale;
            _isRecoilGravitySuppressed = true;
        }

        _rigidbody.gravityScale = 0f;
    }

    private void UpdateRecoilGravity()
    {
        if (_rigidbody == null || !_isRecoilGravitySuppressed)
        {
            return;
        }

        if (IsRecoilActive)
        {
            _rigidbody.gravityScale = 0f;
            return;
        }

        _rigidbody.gravityScale = _gravityScaleBeforeRecoil;
        _isRecoilGravitySuppressed = false;
    }

    /// <summary>
    /// 조준 방향 기준으로 퍼진 산탄을 발사하는 함수
    /// </summary>
    private void FireShotgun(Vector2 spawnPos, Vector2 baseDirection)
    {
        var halfSpread = _spreadAngle * 0.5f;

        for (int i = 0; i < _pelletCount; i++)
        {
            var t = _pelletCount <= 1 ? 0.5f : i / (float)(_pelletCount - 1);
            var angle = Mathf.Lerp(-halfSpread, halfSpread, t);
            var direction = RotateDirection(baseDirection, angle);
            SpawnBullet(spawnPos, direction);
        }
    }

    /// <summary>
    /// 2D 방향 벡터를 각도만큼 회전하는 함수
    /// </summary>
    private static Vector2 RotateDirection(Vector2 direction, float angleDegrees)
    {
        var rad = angleDegrees * Mathf.Deg2Rad;
        var cos = Mathf.Cos(rad);
        var sin = Mathf.Sin(rad);

        return new Vector2(
            direction.x * cos - direction.y * sin,
            direction.x * sin + direction.y * cos
        ).normalized;
    }

    /// <summary>
    /// 총알 생성 및 발사
    /// </summary>
    private void SpawnBullet(Vector2 position, Vector2 direction)
    {
        var bulletObject = new GameObject("Bullet");
        bulletObject.transform.position = new Vector3(position.x, position.y, 0f);
        bulletObject.transform.localScale = Vector3.one * _bulletScale;

        var spriteRenderer = bulletObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = _bulletSprite;
        spriteRenderer.color = new Color(1f, 0.9f, 0.2f, 1f);
        spriteRenderer.sortingOrder = 14;

        var rigidbody = bulletObject.AddComponent<Rigidbody2D>();
        rigidbody.bodyType = RigidbodyType2D.Kinematic;
        rigidbody.gravityScale = 0f;
        rigidbody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rigidbody.constraints = RigidbodyConstraints2D.FreezeRotation;

        var collider = bulletObject.AddComponent<CircleCollider2D>();
        collider.isTrigger = true;
        collider.radius = 0.35f;

        IgnoreCollisionWithPlayer(collider);

        var bullet = bulletObject.AddComponent<Bullet>();
        bullet.Init(transform, direction, _bulletSpeed, _maxRange);
    }

    /// <summary>
    /// 총알이 플레이어를 밀어내지 않도록 충돌 무시
    /// </summary>
    private void IgnoreCollisionWithPlayer(Collider2D bulletCollider)
    {
        var playerColliders = GetComponentsInChildren<Collider2D>();
        for (int i = 0; i < playerColliders.Length; i++)
        {
            Physics2D.IgnoreCollision(bulletCollider, playerColliders[i], true);
        }
    }

    private void OnDestroy()
    {
        if (_input != null)
        {
            _input.OnShootEvent -= HandleShoot;
        }
    }
}
