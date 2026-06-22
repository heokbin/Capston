using UnityEngine;

/// <summary>
/// 커맨드 2: 점프 슬램. 수직 상승(Rise) → 플레이어 X 위치로 낙하(Fall) → 착지 시 스파이크·카메라 쉐이크.
/// BossAttackAI _command2 / 원·중거리 가중치 / 웅크리기 카운터(점프)와 연결된다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class BossJumpSlam : MonoBehaviour
{
    [SerializeField] private KeyCode _commandKey = KeyCode.Alpha2;
    // _jumpHeight: 값을 늘리면 → 상승 높이·공격 예고 시간↑.
    [SerializeField] private float _jumpHeight = 5f;
    // _riseDuration: 값을 늘리면 → 상승이 더 느림(회피·대응 시간↑).
    [SerializeField] private float _riseDuration = 0.45f;
    // _fallSpeed: 값을 늘리면 → 낙하가 빨라져 착지 타이밍이 급해짐.
    [SerializeField] private float _fallSpeed = 6f;
    // _recoveryDuration: 값을 늘리면 → 착지 후 Idle 전 대기(후딜)↑.
    [SerializeField] private float _recoveryDuration = 0.25f;
    [SerializeField] private float _commandCooldown = 1f;
    [SerializeField] private SpriteRenderer _spriteRenderer;
    [SerializeField] private Sprite[] _riseFrames;
    [SerializeField] private float _riseFrameRate = 12f;
    // _impactShakeDuration/Magnitude: 값을 키우면 → 착지 시 카메라 흔들림이 더 크고 길어짐.
    [SerializeField] private float _impactShakeDuration = 0.25f;
    [SerializeField] private float _impactShakeMagnitude = 0.28f;
    [SerializeField] private AudioClip _landingClip;
    [SerializeField] private float _landingVolume = 1f;
    [SerializeField] private float _landingClipStartTime;
    // _groundSpikeSpawner: 할당 시 → 착지마다 BossGroundSpikeSpawner.SpawnSpikes() 호출.
    // null이면 → 착지 이펙트만(가시 없음).
    [SerializeField] private BossGroundSpikeSpawner _groundSpikeSpawner;

    private enum AttackState
    {
        Idle,
        Rise,
        Fall,
        Recovery
    }

    private Rigidbody2D _rigid;
    private BossController _bossController;
    private CameraFollow _cameraFollow;
    private Transform _target;
    private AttackState _state;
    private float _stateStartTime;
    private float _stateEndTime;
    private float _nextCommandTime;
    private Vector2 _riseStart;
    private Vector2 _apexPosition;
    private Vector2 _fallStart;
    private Vector2 _landingPosition;
    private float _nextImpactShakeTime;
    private bool _groundImpactTriggered;

    public bool IsCommandActive => _state != AttackState.Idle;

    public bool TryStartAttack()
    {
        return StartAttack();
    }

    private void Awake()
    {
        _rigid = GetComponent<Rigidbody2D>();
        _bossController = GetComponent<BossController>();
        if (_spriteRenderer == null)
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
        }

        if (_groundSpikeSpawner == null)
        {
            _groundSpikeSpawner = GetComponent<BossGroundSpikeSpawner>();
        }

        var mainCamera = Camera.main;
        if (mainCamera != null)
        {
            _cameraFollow = mainCamera.GetComponent<CameraFollow>();
        }

        if (_cameraFollow == null)
        {
            _cameraFollow = FindFirstObjectByType<CameraFollow>();
        }

        if (_rigid == null)
        {
            _rigid = gameObject.AddComponent<Rigidbody2D>();
            _rigid.bodyType = RigidbodyType2D.Dynamic;
            _rigid.mass = 1000f;
            _rigid.gravityScale = 1f;
            _rigid.linearDamping = 8f;
            _rigid.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _rigid.constraints = RigidbodyConstraints2D.FreezeRotation;
        }

        var player = GameObject.Find("Player");
        if (player != null)
        {
            _target = player.transform;
        }

        SfxAudioPlayer.Preload(_landingClip);
    }

    private void LateUpdate()
    {
        UpdateAttackSprite();
    }

    private void Update()
    {
        if (Input.GetKeyDown(_commandKey) || Input.GetKeyDown(KeyCode.Keypad2))
        {
            StartAttack();
        }
    }

    private void FixedUpdate()
    {
        switch (_state)
        {
            case AttackState.Rise:
                UpdateRise();
                break;
            case AttackState.Fall:
                UpdateFall();
                break;
            case AttackState.Recovery:
                UpdateRecovery();
                break;
        }
    }

    private bool StartAttack()
    {
        if (_target == null || _rigid == null || _state != AttackState.Idle)
        {
            return false;
        }

        if (Time.time < _nextCommandTime)
        {
            return false;
        }

        _riseStart = _rigid.position;
        _apexPosition = _riseStart + Vector2.up * _jumpHeight;
        _bossController?.FaceTarget(_target);
        _nextImpactShakeTime = 0f;
        _groundImpactTriggered = false;
        BossLearningMemory.BeginJumpSlamAttack();
        StartState(AttackState.Rise, _riseDuration);
        StopVelocity();
        return true;
    }

    private void UpdateRise()
    {
        if (Time.time >= _stateEndTime)
        {
            StartFall();
            return;
        }

        var t = GetStateProgress(_riseDuration);
        var easedT = Mathf.SmoothStep(0f, 1f, t);
        _rigid.MovePosition(Vector2.Lerp(_riseStart, _apexPosition, easedT));
        StopVelocity();
    }

    // 낙하 목표 X는 공격 시작 시점의 플레이어 X(추적 낙하 아님). Fall 중 벽 충돌 시 X만 조정.
    private void StartFall()
    {
        _fallStart = _rigid.position;
        _landingPosition = new Vector2(_target.position.x, _riseStart.y);
        _bossController?.FaceDirection(_landingPosition.x - _fallStart.x);
        StartState(AttackState.Fall, float.PositiveInfinity);
        StopVelocity();
    }

    private void UpdateFall()
    {
        var fallSpeed = BossLearningMemory.GetJumpSlamFallSpeed(_fallSpeed);
        var nextPosition = Vector2.MoveTowards(
            _rigid.position,
            _landingPosition,
            Mathf.Max(0.01f, fallSpeed) * Time.fixedDeltaTime
        );

        _rigid.MovePosition(nextPosition);
        StopVelocity();

        if (Vector2.Distance(nextPosition, _landingPosition) <= 0.001f)
        {
            CompleteFall(_landingPosition);
        }
    }

    private void CompleteFall(Vector2 landingPosition)
    {
        _rigid.MovePosition(landingPosition);
        TriggerGroundImpactEffects();
        StartState(AttackState.Recovery, _recoveryDuration);
        StopVelocity();
    }

    private void UpdateRecovery()
    {
        StopVelocity();

        if (Time.time < _stateEndTime)
        {
            return;
        }

        BossLearningMemory.EndJumpSlamAttack();
        _state = AttackState.Idle;
        _nextCommandTime = Time.time + _commandCooldown;
    }

    private void StartState(AttackState nextState, float duration)
    {
        _state = nextState;
        _stateStartTime = Time.time;
        _stateEndTime = Time.time + Mathf.Max(0.001f, duration);
    }

    private float GetStateProgress(float duration)
    {
        if (duration <= 0f)
        {
            return 1f;
        }

        return Mathf.Clamp01((Time.time - _stateStartTime) / duration);
    }

    private void StopVelocity()
    {
        if (_rigid == null)
        {
            return;
        }

        _rigid.linearVelocity = Vector2.zero;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryShakeOnEnvironmentCollision(collision);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        TryShakeOnEnvironmentCollision(collision);
    }

    private void TryShakeOnEnvironmentCollision(Collision2D collision)
    {
        if (_state != AttackState.Fall)
        {
            return;
        }

        if (collision.collider == null || IsTargetCollider(collision.collider))
        {
            return;
        }

        if (HasGroundImpactNormal(collision))
        {
            CompleteFall(_rigid.position);
            return;
        }

        if (HasWallImpactNormal(collision))
        {
            _landingPosition = new Vector2(_rigid.position.x, _riseStart.y);
            StopVelocity();
        }
    }

    private bool IsTargetCollider(Collider2D collider)
    {
        return _target != null && collider.transform.IsChildOf(_target);
    }

    private bool HasGroundImpactNormal(Collision2D collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y > 0.5f)
            {
                return true;
            }
        }

        return false;
    }

    private bool HasWallImpactNormal(Collision2D collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (Mathf.Abs(collision.GetContact(i).normal.x) > 0.5f)
            {
                return true;
            }
        }

        return false;
    }

    private void TriggerImpactShake()
    {
        if (_cameraFollow == null || Time.time < _nextImpactShakeTime)
        {
            return;
        }

        _cameraFollow.Shake(_impactShakeDuration, _impactShakeMagnitude);
        _nextImpactShakeTime = Time.time + _impactShakeDuration;
    }

    private void TriggerGroundImpactEffects()
    {
        if (_groundImpactTriggered)
        {
            return;
        }

        _groundImpactTriggered = true;
        TriggerImpactShake();
        PlayLandingSound();

        if (_groundSpikeSpawner != null)
        {
            _groundSpikeSpawner.SpawnSpikes();
        }
    }

    private void PlayLandingSound()
    {
        SfxAudioPlayer.Play(_landingClip, transform.position, _landingVolume, _landingClipStartTime);
    }

    private void UpdateAttackSprite()
    {
        if (_spriteRenderer == null || _riseFrames == null || _riseFrames.Length == 0)
        {
            return;
        }

        if (_state == AttackState.Rise)
        {
            _spriteRenderer.sprite = GetFrame(_riseFrames, _riseFrameRate, false);
            return;
        }

        if (_state == AttackState.Fall)
        {
            _spriteRenderer.sprite = _riseFrames[_riseFrames.Length - 1];
        }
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
}
