using UnityEngine;

/// <summary>
/// 커맨드 4: 연속 점프 슬램. 플레이어 X를 향해 _jumpCount번 포물선 점프를 반복.
/// BossAttackAI _command4 / 중거리 가중치 / 공중·대시 카운터와 연결된다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class BossRepeatedJumpSlam : MonoBehaviour
{
    [SerializeField] private KeyCode _commandKey = KeyCode.Alpha4;
    // _jumpCount: 값을 늘리면 → 연속 점프 횟수·전체 공격 길이↑.
    [SerializeField] private int _jumpCount = 5;
    // _jumpHeight: 값을 늘리면 → 각 점프 아크가 더 높아짐.
    [SerializeField] private float _jumpHeight = 4.5f;
    // _jumpDuration: 값을 늘리면 → 한 번의 점프·착지 사이클이 더 느림.
    [SerializeField] private float _jumpDuration = 0.65f;
    // _landingPauseDuration: 값을 늘리면 → 착지 후 다음 점프까지 대기↑.
    [SerializeField] private float _landingPauseDuration = 0.12f;
    [SerializeField] private float _recoveryDuration = 0.2f;
    [SerializeField] private float _commandCooldown = 1f;
    [SerializeField] private SpriteRenderer _spriteRenderer;
    [SerializeField] private Sprite[] _jumpFrames;
    [SerializeField] private float _jumpFrameRate = 12f;
    [SerializeField] private float _impactShakeDuration = 0.25f;
    [SerializeField] private float _impactShakeMagnitude = 0.28f;
    [SerializeField] private AudioClip _landingClip;
    [SerializeField] private float _landingVolume = 1f;
    [SerializeField] private float _landingClipStartTime;

    private enum AttackState
    {
        Idle,
        Jump,
        LandingPause,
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
    private Vector2 _jumpStart;
    private Vector2 _landingPosition;
    private int _currentJumpIndex;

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

    private void Update()
    {
        if (Input.GetKeyDown(_commandKey) || Input.GetKeyDown(KeyCode.Keypad4))
        {
            StartAttack();
        }
    }

    private void FixedUpdate()
    {
        switch (_state)
        {
            case AttackState.Jump:
                UpdateJump();
                break;
            case AttackState.LandingPause:
                UpdateLandingPause();
                break;
            case AttackState.Recovery:
                UpdateRecovery();
                break;
        }
    }

    private void LateUpdate()
    {
        UpdateAttackSprite();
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

        _currentJumpIndex = 0;
        BossLearningMemory.BeginRepeatedJumpSlamAttack();
        StartNextJump();
        return true;
    }

    private int EffectiveJumpCount =>
        Mathf.Max(1, _jumpCount + BossLearningMemory.GetRepeatedJumpSlamJumpCountBonus());

    private float EffectiveLandingPauseDuration =>
        BossLearningMemory.GetRepeatedJumpSlamLandingPauseDuration(_landingPauseDuration);

    // 매 점프마다 착지 X를 그 시점의 플레이어 X로 갱신(연속 추적).
    private void StartNextJump()
    {
        _jumpStart = _rigid.position;
        _landingPosition = new Vector2(_target.position.x, _jumpStart.y);
        _bossController?.FaceDirection(_landingPosition.x - _jumpStart.x);
        StartState(AttackState.Jump, _jumpDuration);
        StopVelocity();
    }

    private void UpdateJump()
    {
        if (Time.time >= _stateEndTime)
        {
            _rigid.MovePosition(_landingPosition);
            TriggerImpactShake();
            _currentJumpIndex++;
            var jumpCount = EffectiveJumpCount;
            StartState(
                _currentJumpIndex >= jumpCount ? AttackState.Recovery : AttackState.LandingPause,
                _currentJumpIndex >= jumpCount ? _recoveryDuration : EffectiveLandingPauseDuration
            );
            StopVelocity();
            return;
        }

        var t = GetStateProgress(_jumpDuration);
        _rigid.MovePosition(GetParabolaPosition(t));
        StopVelocity();
    }

    private void UpdateLandingPause()
    {
        StopVelocity();

        if (Time.time < _stateEndTime)
        {
            return;
        }

        StartNextJump();
    }

    private void UpdateRecovery()
    {
        StopVelocity();

        if (Time.time < _stateEndTime)
        {
            return;
        }

        BossLearningMemory.EndRepeatedJumpSlamAttack();
        _state = AttackState.Idle;
        _nextCommandTime = Time.time + _commandCooldown;
    }

    private Vector2 GetParabolaPosition(float t)
    {
        var clampedT = Mathf.Clamp01(t);
        var position = Vector2.Lerp(_jumpStart, _landingPosition, clampedT);
        position.y += 4f * _jumpHeight * clampedT * (1f - clampedT);
        return position;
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

    private void TriggerImpactShake()
    {
        if (_cameraFollow != null)
        {
            _cameraFollow.Shake(_impactShakeDuration, _impactShakeMagnitude);
        }

        PlayLandingSound();
    }

    private void PlayLandingSound()
    {
        SfxAudioPlayer.Play(_landingClip, transform.position, _landingVolume, _landingClipStartTime);
    }

    private void UpdateAttackSprite()
    {
        if (_spriteRenderer == null || _jumpFrames == null || _jumpFrames.Length == 0 || _state == AttackState.Idle)
        {
            return;
        }

        if (_state == AttackState.Jump && _currentJumpIndex == 0)
        {
            _spriteRenderer.sprite = GetFrame(_jumpFrames, _jumpFrameRate);
            return;
        }

        _spriteRenderer.sprite = _jumpFrames[_jumpFrames.Length - 1];
    }

    private Sprite GetFrame(Sprite[] frames, float frameRate)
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
        return frames[Mathf.Min(index, frames.Length - 1)];
    }
}
