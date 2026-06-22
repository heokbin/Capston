using System.Collections;
using UnityEngine;

/// <summary>
/// 커맨드 3: 웅크리기 회피 레이저. 차징(Charge) → 발사(Fire). 서 있으면 1회 피해, 웅크리면 회피.
/// BossAttackAI _command3 / 원·중거리 가중치 / 원거리 견제 카운터(레이저)와 연결된다.
/// </summary>
public class BossCrouchLaser : MonoBehaviour
{
    [SerializeField] private KeyCode _commandKey = KeyCode.Alpha3;
    // _chargeDuration: 값을 늘리면 → 레이저 예고·차징 시간↑(회피 준비 시간↑).
    [SerializeField] private float _chargeDuration = 1.5f;
    // _fireDuration: 값을 늘리면 → 레이저가 더 오래 유지(지속 압박↑).
    [SerializeField] private float _fireDuration = 3f;
    [SerializeField] private float _commandCooldown = 1f;
    // _laserWorldY: 값을 올리면 → 레이저 높이↑. 플레이어 히트박스와 맞춰 조정 필요.
    [SerializeField] private float _laserWorldY = 0.15f;
    [SerializeField] private float _laserVisualYOffset = 1f;
    // _laserLength: 값을 늘리면 → 레이저 사거리·경고 범위↑.
    [SerializeField] private float _laserLength = 40f;
    // _laserThickness: 값을 늘리면 → 히트 판정 세로 두께↑.
    [SerializeField] private float _laserThickness = 2f;
    // _damage: 값을 올리면 → 레이저 1회 명중 시 플레이어 피해량↑.
    [SerializeField] private int _damage = 1;

    [Header("오디오")]
    [SerializeField] private AudioClip _laserChargeClip;
    [SerializeField] private float _laserChargeVolume = 1f;
    [SerializeField] private float _laserChargeClipStartTime;
    [SerializeField] private AudioClip _laserFireClip;
    [SerializeField] private float _laserFireVolume = 1f;
    [SerializeField] private float _laserFireClipStartTime;

    [SerializeField] private Sprite[] _chargeFrames;
    [SerializeField] private Sprite[] _fireFrames;
    [SerializeField] private float _chargeFrameRate = 8f;
    [SerializeField] private float _fireFrameRate = 12f;
    [SerializeField] private float _laserStartPixelWidth = 48f;
    [SerializeField] private Color _laserLineColor = new Color(0.1f, 0.55f, 1f, 0.8f);
    [SerializeField] private Color _laserWarningFillColor = new Color(1f, 0.05f, 0.02f, 0.28f);
    [SerializeField] private float _laserWarningThickness = 1.2f;
    [SerializeField] private float _laserWarningLineThickness = 0.08f;

    private enum AttackState
    {
        Idle,
        Charge,
        Fire
    }

    private BossController _bossController;
    private Transform _target;
    private PlayerCrouch _playerCrouch;
    private PlayerEnemyCollision _playerHealth;
    private Collider2D[] _playerColliders;
    private SpriteRenderer _chargeRenderer;
    private SpriteRenderer _laserRenderer;
    private SpriteRenderer _laserBodyRenderer;
    private SpriteRenderer _laserLineRenderer;
    private SpriteRenderer _laserBottomLineRenderer;
    private SpriteRenderer _laserWarningFillRenderer;
    private Sprite[] _laserStartFrames;
    private Sprite[] _laserBodyFrames;
    private AttackState _state;
    private float _stateStartTime;
    private float _stateEndTime;
    private float _nextCommandTime;
    private int _fireDirection = 1;
    private bool _hasDamagedThisFire;
    private AudioSource _laserChargeSource;
    private AudioSource _laserFireSource;
    private Coroutine _laserChargeSoundRoutine;
    private Coroutine _laserFireSoundRoutine;

    public bool IsCommandActive => _state != AttackState.Idle;

    public bool TryStartAttack()
    {
        return StartAttack();
    }

    private void Awake()
    {
        _bossController = GetComponent<BossController>();

        var player = GameObject.Find("Player");
        if (player != null)
        {
            _target = player.transform;
            _playerCrouch = player.GetComponent<PlayerCrouch>();
            _playerHealth = player.GetComponent<PlayerEnemyCollision>();
            _playerColliders = player.GetComponentsInChildren<Collider2D>();
        }

        CreateVisuals();
        CreateSplitLaserFrames();
        SetVisuals(false, false, false);
        SfxAudioPlayer.Preload(_laserChargeClip);
        SfxAudioPlayer.Preload(_laserFireClip);
    }

    private void Update()
    {
        if (Input.GetKeyDown(_commandKey) || Input.GetKeyDown(KeyCode.Keypad3))
        {
            StartAttack();
        }

        switch (_state)
        {
            case AttackState.Charge:
                UpdateCharge();
                break;
            case AttackState.Fire:
                UpdateFire();
                break;
        }
    }

    private bool StartAttack()
    {
        if (_target == null || _state != AttackState.Idle)
        {
            return false;
        }

        if (Time.time < _nextCommandTime)
        {
            return false;
        }

        _fireDirection = _target.position.x >= transform.position.x ? 1 : -1;
        _bossController?.FaceDirection(_fireDirection);
        _state = AttackState.Charge;
        _stateStartTime = Time.time;
        var chargeDuration = BossLearningMemory.GetCrouchLaserChargeDuration(_chargeDuration);
        _stateEndTime = Time.time + chargeDuration;
        _hasDamagedThisFire = false;
        BossLearningMemory.BeginCrouchLaserAttack();
        PositionLaserLine();
        SetVisuals(true, false, true);
        PlayLaserChargeSound();
        return true;
    }

    private void UpdateCharge()
    {
        if (_chargeRenderer != null)
        {
            var frame = GetFrame(_chargeFrames, _chargeFrameRate, false);
            if (frame != null)
            {
                _chargeRenderer.sprite = frame;
            }

            _chargeRenderer.color = Color.white;
            CenterChargeVisual();
        }

        if (Time.time < _stateEndTime)
        {
            return;
        }

        StartFire();
    }

    private void StartFire()
    {
        StopLaserChargeSound();
        _state = AttackState.Fire;
        _stateStartTime = Time.time;
        _stateEndTime = Time.time + _fireDuration;
        PositionLaser();
        SetVisuals(false, true, false);
        PlayLaserFireSound();
    }

    private void UpdateFire()
    {
        if (_laserRenderer != null)
        {
            var frameIndex = GetFrameIndex(_laserStartFrames, _fireFrameRate, true);
            if (_laserStartFrames != null && _laserStartFrames.Length > 0)
            {
                _laserRenderer.sprite = _laserStartFrames[frameIndex];
            }

            if (_laserBodyRenderer != null && _laserBodyFrames != null && _laserBodyFrames.Length > 0)
            {
                _laserBodyRenderer.sprite = _laserBodyFrames[frameIndex];
            }

            ApplyLaserScale();
            PositionLaser();
        }

        TryDamageStandingPlayer();

        if (Time.time < _stateEndTime)
        {
            return;
        }

        FinishAttack();
    }

    private void FinishAttack()
    {
        BossLearningMemory.EndCrouchLaserAttack();
        _state = AttackState.Idle;
        _nextCommandTime = Time.time + _commandCooldown;
        StopLaserFireSound();
        SetVisuals(false, false, false);
    }

    private void PlayLaserChargeSound()
    {
        StopLaserChargeSound();

        if (_laserChargeClip == null)
        {
            return;
        }

        _laserChargeSoundRoutine = StartCoroutine(PlayLaserChargeSoundWhenLoaded());
    }

    private IEnumerator PlayLaserChargeSoundWhenLoaded()
    {
        if (_laserChargeClip.loadState == AudioDataLoadState.Unloaded)
        {
            _laserChargeClip.LoadAudioData();
        }

        while (_laserChargeClip.loadState == AudioDataLoadState.Loading)
        {
            yield return null;
        }

        if (_laserChargeClip.loadState != AudioDataLoadState.Loaded)
        {
            Debug.LogWarning($"Failed to load laser charge sound: {_laserChargeClip.name}", this);
            _laserChargeSoundRoutine = null;
            yield break;
        }

        _laserChargeSource = SfxAudioPlayer.Play(
            _laserChargeClip,
            transform.position,
            _laserChargeVolume,
            _laserChargeClipStartTime
        );
        _laserChargeSoundRoutine = null;
    }

    private void StopLaserChargeSound()
    {
        if (_laserChargeSoundRoutine != null)
        {
            StopCoroutine(_laserChargeSoundRoutine);
            _laserChargeSoundRoutine = null;
        }

        SfxAudioPlayer.Stop(_laserChargeSource);
        _laserChargeSource = null;
    }

    private void PlayLaserFireSound()
    {
        StopLaserFireSound();

        if (_laserFireClip == null)
        {
            return;
        }

        _laserFireSoundRoutine = StartCoroutine(PlayLaserFireSoundWhenLoaded());
    }

    private IEnumerator PlayLaserFireSoundWhenLoaded()
    {
        if (_laserFireClip.loadState == AudioDataLoadState.Unloaded)
        {
            _laserFireClip.LoadAudioData();
        }

        while (_laserFireClip.loadState == AudioDataLoadState.Loading)
        {
            yield return null;
        }

        if (_laserFireClip.loadState != AudioDataLoadState.Loaded)
        {
            Debug.LogWarning($"Failed to load laser fire sound: {_laserFireClip.name}", this);
            _laserFireSoundRoutine = null;
            yield break;
        }

        _laserFireSource = SfxAudioPlayer.Play(
            _laserFireClip,
            transform.position,
            _laserFireVolume,
            _laserFireClipStartTime
        );
        _laserFireSoundRoutine = null;
    }

    private void StopLaserFireSound()
    {
        if (_laserFireSoundRoutine != null)
        {
            StopCoroutine(_laserFireSoundRoutine);
            _laserFireSoundRoutine = null;
        }

        SfxAudioPlayer.Stop(_laserFireSource);
        _laserFireSource = null;
    }

    // 웅크리지 않고 레이저 bounds 안에 있으면 1회 피해. _damage·_laserLength·_laserWorldY 조정 시 회피 난이도 변화.
    private void TryDamageStandingPlayer()
    {
        if (_hasDamagedThisFire || _playerHealth == null)
        {
            return;
        }

        var isCrouching = _playerCrouch != null && _playerCrouch.IsCrouching;
        if (isCrouching || !IsPlayerInsideLaserBounds())
        {
            return;
        }

        _hasDamagedThisFire = _playerHealth.TakeDamageFromEnemy(_damage, transform.position);
        if (_hasDamagedThisFire)
        {
            BossLearningMemory.RecordCrouchLaserHit();
        }
    }

    private void PositionLaser()
    {
        if (_laserRenderer == null || _laserBodyRenderer == null)
        {
            return;
        }

        var visualY = _laserWorldY - _laserThickness * 0.5f + _laserVisualYOffset;
        var startWidth = GetSpriteWorldWidth(_laserRenderer);
        _laserRenderer.transform.position = new Vector3(transform.position.x, visualY, 0f);
        _laserBodyRenderer.transform.position = new Vector3(
            transform.position.x + _fireDirection * startWidth,
            visualY,
            0f
        );

        PositionLaserLine();
    }

    private void PositionLaserLine()
    {
        if (_laserLineRenderer == null)
        {
            return;
        }

        var center = new Vector3(
            transform.position.x + _fireDirection * _laserLength * 0.5f,
            _laserWorldY,
            0f
        );

        var warningHalfHeight = GetWarningThickness() * 0.5f;
        _laserLineRenderer.transform.position = center + Vector3.up * warningHalfHeight;

        if (_laserBottomLineRenderer != null)
        {
            _laserBottomLineRenderer.transform.position = center + Vector3.down * warningHalfHeight;
        }

        if (_laserWarningFillRenderer != null)
        {
            _laserWarningFillRenderer.transform.position = center;
        }
    }

    private bool IsPlayerInsideLaserBounds()
    {
        if (_playerColliders == null || _laserRenderer == null)
        {
            return false;
        }

        var laserBounds = new Bounds(
            new Vector3(transform.position.x + _fireDirection * _laserLength * 0.5f, _laserWorldY, 0f),
            new Vector3(_laserLength, _laserThickness, 0.1f)
        );

        for (int i = 0; i < _playerColliders.Length; i++)
        {
            if (_playerColliders[i] != null && _playerColliders[i].bounds.Intersects(laserBounds))
            {
                return true;
            }
        }

        return false;
    }

    private void CreateVisuals()
    {
        var chargeObject = new GameObject("BossLaserCharge");
        chargeObject.transform.SetParent(transform);
        chargeObject.transform.localPosition = Vector3.zero;

        _chargeRenderer = chargeObject.AddComponent<SpriteRenderer>();
        _chargeRenderer.sprite = _chargeFrames != null && _chargeFrames.Length > 0
            ? _chargeFrames[0]
            : CreateSquareSprite();
        _chargeRenderer.sortingOrder = 14;

        var laserObject = new GameObject("BossCrouchLaser");
        _laserRenderer = laserObject.AddComponent<SpriteRenderer>();
        _laserRenderer.sprite = _fireFrames != null && _fireFrames.Length > 0
            ? _fireFrames[0]
            : CreateSquareSprite();
        _laserRenderer.color = Color.white;
        _laserRenderer.sortingOrder = 14;

        var bodyObject = new GameObject("BossCrouchLaserBody");
        _laserBodyRenderer = bodyObject.AddComponent<SpriteRenderer>();
        _laserBodyRenderer.color = Color.white;
        _laserBodyRenderer.sortingOrder = 14;

        var warningFillObject = new GameObject("BossCrouchLaserWarningFill");
        _laserWarningFillRenderer = warningFillObject.AddComponent<SpriteRenderer>();
        _laserWarningFillRenderer.sprite = CreateSquareSprite();
        _laserWarningFillRenderer.color = _laserWarningFillColor;
        _laserWarningFillRenderer.sortingOrder = 12;

        var lineObject = new GameObject("BossCrouchLaserLine");
        _laserLineRenderer = lineObject.AddComponent<SpriteRenderer>();
        _laserLineRenderer.sprite = CreateSquareSprite();
        _laserLineRenderer.color = _laserLineColor;
        _laserLineRenderer.sortingOrder = 13;

        var bottomLineObject = new GameObject("BossCrouchLaserBottomLine");
        _laserBottomLineRenderer = bottomLineObject.AddComponent<SpriteRenderer>();
        _laserBottomLineRenderer.sprite = CreateSquareSprite();
        _laserBottomLineRenderer.color = _laserLineColor;
        _laserBottomLineRenderer.sortingOrder = 13;

        ApplyLaserScale();
    }

    private void ApplyLaserScale()
    {
        if (_laserRenderer == null)
        {
            return;
        }

        var startSize = _laserRenderer.sprite != null
            ? _laserRenderer.sprite.bounds.size
            : Vector3.one;
        var startScale = startSize.y > 0f ? _laserThickness / startSize.y : 1f;
        _laserRenderer.flipX = false;
        _laserRenderer.transform.localScale = new Vector3(startScale * _fireDirection, startScale, 1f);

        if (_laserBodyRenderer == null)
        {
            return;
        }

        var bodySize = _laserBodyRenderer.sprite != null
            ? _laserBodyRenderer.sprite.bounds.size
            : Vector3.one;
        var startWidth = Mathf.Abs(startSize.x * startScale);
        var bodyLength = Mathf.Max(0.01f, _laserLength - startWidth);
        var bodyScaleX = bodySize.x > 0f ? bodyLength / bodySize.x : bodyLength;
        var bodyScaleY = bodySize.y > 0f ? _laserThickness / bodySize.y : 1f;
        _laserBodyRenderer.flipX = false;
        _laserBodyRenderer.transform.localScale = new Vector3(bodyScaleX * _fireDirection, bodyScaleY, 1f);

        if (_laserLineRenderer != null)
        {
            _laserLineRenderer.color = _laserLineColor;
            _laserLineRenderer.transform.localScale = new Vector3(
                _laserLength,
                Mathf.Max(0.01f, _laserWarningLineThickness),
                1f
            );
        }

        if (_laserBottomLineRenderer != null)
        {
            _laserBottomLineRenderer.color = _laserLineColor;
            _laserBottomLineRenderer.transform.localScale = new Vector3(
                _laserLength,
                Mathf.Max(0.01f, _laserWarningLineThickness),
                1f
            );
        }

        if (_laserWarningFillRenderer != null)
        {
            _laserWarningFillRenderer.color = _laserWarningFillColor;
            _laserWarningFillRenderer.transform.localScale = new Vector3(_laserLength, GetWarningThickness(), 1f);
        }
    }

    private float GetWarningThickness()
    {
        return Mathf.Max(0.01f, _laserWarningThickness);
    }

    private float GetSpriteWorldWidth(SpriteRenderer renderer)
    {
        if (renderer == null || renderer.sprite == null)
        {
            return 0f;
        }

        return Mathf.Abs(renderer.sprite.bounds.size.x * renderer.transform.localScale.x);
    }

    private void CenterChargeVisual()
    {
        if (_chargeRenderer == null || _chargeRenderer.sprite == null)
        {
            return;
        }

        var spriteBounds = _chargeRenderer.sprite.bounds;
        var scale = 1f + Mathf.PingPong(Time.time * 4f, 0.2f);
        _chargeRenderer.transform.localScale = Vector3.one * scale;
        _chargeRenderer.transform.localPosition = new Vector3(
            -spriteBounds.center.x * scale,
            _laserWorldY - transform.position.y - spriteBounds.center.y * scale,
            0f
        );
    }

    private Sprite GetFrame(Sprite[] frames, float frameRate, bool loop)
    {
        if (frames == null || frames.Length == 0)
        {
            return null;
        }

        if (frames.Length == 1 || frameRate <= 0f)
        {
            return frames[0];
        }

        var index = Mathf.FloorToInt((Time.time - _stateStartTime) * frameRate);
        index = loop ? index % frames.Length : Mathf.Min(index, frames.Length - 1);
        return frames[index];
    }

    private int GetFrameIndex(Sprite[] frames, float frameRate, bool loop)
    {
        if (frames == null || frames.Length <= 1 || frameRate <= 0f)
        {
            return 0;
        }

        var index = Mathf.FloorToInt((Time.time - _stateStartTime) * frameRate);
        return loop ? index % frames.Length : Mathf.Min(index, frames.Length - 1);
    }

    private void CreateSplitLaserFrames()
    {
        if (_fireFrames == null || _fireFrames.Length == 0)
        {
            return;
        }

        _laserStartFrames = new Sprite[_fireFrames.Length];
        _laserBodyFrames = new Sprite[_fireFrames.Length];

        for (int i = 0; i < _fireFrames.Length; i++)
        {
            if (_fireFrames[i] == null)
            {
                continue;
            }

            var source = _fireFrames[i];
            var rect = source.rect;
            var startWidth = Mathf.Clamp(_laserStartPixelWidth, 1f, rect.width - 1f);
            var startRect = new Rect(rect.x, rect.y, startWidth, rect.height);
            var bodyRect = new Rect(rect.x + startWidth, rect.y, rect.width - startWidth, rect.height);

            _laserStartFrames[i] = Sprite.Create(source.texture, startRect, Vector2.zero, source.pixelsPerUnit);
            _laserBodyFrames[i] = Sprite.Create(source.texture, bodyRect, Vector2.zero, source.pixelsPerUnit);
        }

        if (_laserRenderer != null)
        {
            _laserRenderer.sprite = _laserStartFrames[0];
        }

        if (_laserBodyRenderer != null)
        {
            _laserBodyRenderer.sprite = _laserBodyFrames[0];
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        ApplyLaserScale();
    }
#endif

    private void SetVisuals(bool showCharge, bool showLaser, bool showLine)
    {
        if (_chargeRenderer != null)
        {
            _chargeRenderer.enabled = showCharge;
        }

        if (_laserRenderer != null)
        {
            _laserRenderer.enabled = showLaser;
        }

        if (_laserBodyRenderer != null)
        {
            _laserBodyRenderer.enabled = showLaser;
        }

        if (_laserLineRenderer != null)
        {
            _laserLineRenderer.enabled = showLine;
        }

        if (_laserBottomLineRenderer != null)
        {
            _laserBottomLineRenderer.enabled = showLine;
        }

        if (_laserWarningFillRenderer != null)
        {
            _laserWarningFillRenderer.enabled = showLine;
        }
    }

    private void OnDestroy()
    {
        StopLaserChargeSound();
        StopLaserFireSound();
        DestroySprites(_laserStartFrames);
        DestroySprites(_laserBodyFrames);
    }

    private void OnDisable()
    {
        StopLaserChargeSound();
        StopLaserFireSound();
        SetVisuals(false, false, false);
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

    private static Sprite CreateSquareSprite()
    {
        var texture = new Texture2D(8, 8);
        var pixels = new Color[64];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = Color.white;
        }

        texture.SetPixels(pixels);
        texture.Apply();
        texture.filterMode = FilterMode.Point;

        return Sprite.Create(
            texture,
            new Rect(0f, 0f, 8f, 8f),
            new Vector2(0.5f, 0.5f),
            8f
        );
    }
}
