using UnityEngine;

/// <summary>
/// 보스 1번 커맨드: 뒤로 짧게 점프한 뒤 플레이어 방향으로 지면 돌진
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class BossSlingshotDash : MonoBehaviour
{
    [SerializeField] private KeyCode _commandKey = KeyCode.Alpha1;
    [SerializeField] private float _pullbackDistance = 0.8f;
    [SerializeField] private float _pullbackJumpHeight = 0.9f;
    [SerializeField] private float _pullbackDuration = 0.25f;
    [SerializeField] private float _dashSpeed = 12f;
    [SerializeField] private float _dashDuration = 0.45f;
    [SerializeField] private float _commandCooldown = 1f;

    private enum AttackState
    {
        Idle,
        Pullback,
        Dash
    }

    private Rigidbody2D _rigid;
    private BossController _bossController;
    private Transform _target;
    private AttackState _state;
    private float _stateEndTime;
    private float _nextCommandTime;
    private float _pullbackStartX;
    private float _pullbackTargetX;
    private float _groundedY;
    private int _dashDirection = 1;

    public bool IsCommandActive => _state != AttackState.Idle;

    public bool TryStartAttack()
    {
        return StartAttack();
    }

    private void Awake()
    {
        _rigid = GetComponent<Rigidbody2D>();
        _bossController = GetComponent<BossController>();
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
    }

    private void Update()
    {
        if (Input.GetKeyDown(_commandKey) || Input.GetKeyDown(KeyCode.Keypad1))
        {
            StartAttack();
        }
    }

    private void FixedUpdate()
    {
        switch (_state)
        {
            case AttackState.Pullback:
                UpdatePullback();
                break;
            case AttackState.Dash:
                UpdateDash();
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

        _dashDirection = _target.position.x >= transform.position.x ? 1 : -1;
        _bossController?.FaceDirection(_dashDirection);
        _groundedY = _rigid.position.y;
        _pullbackStartX = _rigid.position.x;
        _pullbackTargetX = _pullbackStartX - _dashDirection * _pullbackDistance;
        _stateEndTime = Time.time + _pullbackDuration;
        _state = AttackState.Pullback;
        StopVelocity();
        return true;
    }

    private void UpdatePullback()
    {
        if (_pullbackDuration <= 0f || Time.time >= _stateEndTime)
        {
            StartDash();
            return;
        }

        var elapsed = _pullbackDuration - (_stateEndTime - Time.time);
        var t = Mathf.Clamp01(elapsed / _pullbackDuration);
        var easedT = Mathf.SmoothStep(0f, 1f, t);
        var nextX = Mathf.Lerp(_pullbackStartX, _pullbackTargetX, easedT);
        var jumpOffsetY = 4f * _pullbackJumpHeight * t * (1f - t);

        _rigid.MovePosition(new Vector2(nextX, _groundedY + jumpOffsetY));
        StopVelocity();
    }

    private void StartDash()
    {
        _stateEndTime = Time.time + _dashDuration;
        _state = AttackState.Dash;
        _rigid.linearVelocity = new Vector2(_dashDirection * _dashSpeed, 0f);
    }

    private void UpdateDash()
    {
        if (Time.time >= _stateEndTime)
        {
            _state = AttackState.Idle;
            _nextCommandTime = Time.time + _commandCooldown;
            StopVelocity();
            return;
        }

        _rigid.linearVelocity = new Vector2(_dashDirection * _dashSpeed, 0f);
    }

    private void StopVelocity()
    {
        if (_rigid == null)
        {
            return;
        }

        _rigid.linearVelocity = Vector2.zero;
    }
}
