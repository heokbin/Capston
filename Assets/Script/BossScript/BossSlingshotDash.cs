using UnityEngine;

/// <summary>
/// 커맨드 1: 슬링샷 돌진. 뒤로 짧게 점프(Pullback) 후 플레이어 방향으로 수평 돌진(Dash).
/// BossAttackAI _command1 / 근·중거리 가중치 / 원거리 견제 카운터(돌진)와 연결된다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class BossSlingshotDash : MonoBehaviour
{
    // _commandKey: 디버그용 수동 발동 키. AI는 TryStartAttack()으로 호출.
    [SerializeField] private KeyCode _commandKey = KeyCode.Alpha1;
    // _pullbackDistance: 값을 늘리면 → 돌진 전 뒤로 더 멀리 물러남(예비 동작 길어짐).
    [SerializeField] private float _pullbackDistance = 0.8f;
    // _pullbackJumpHeight: 값을 늘리면 → 예비 점프 아크가 더 높아짐.
    [SerializeField] private float _pullbackJumpHeight = 0.9f;
    // _pullbackDuration: 값을 늘리면 → 예비 동작이 더 느리게 진행.
    [SerializeField] private float _pullbackDuration = 0.25f;
    // _dashSpeed: 값을 늘리면 → 돌진 속도·위협도↑. 너무 크면 벽 관통·회피 난이도 급상승.
    [SerializeField] private float _dashSpeed = 12f;
    // _dashDuration: 값을 늘리면 → 돌진 거리·지속 시간↑.
    [SerializeField] private float _dashDuration = 0.45f;
    // _commandCooldown: 값을 늘리면 → 같은 커맨드 연속 사용 간격↑(AI가 다른 공격을 고를 여지).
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
        BossLearningMemory.BeginSlingshotDashAttack();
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
        var effectiveDuration = _dashDuration + BossLearningMemory.GetSlingshotDashDurationBonus();
        _stateEndTime = Time.time + effectiveDuration;
        _state = AttackState.Dash;
        var effectiveSpeed = _dashSpeed + BossLearningMemory.GetSlingshotDashSpeedBonus();
        _rigid.linearVelocity = new Vector2(_dashDirection * effectiveSpeed, 0f);
    }

    private void UpdateDash()
    {
        if (Time.time >= _stateEndTime)
        {
            FinishDash();
            return;
        }

        var effectiveSpeed = _dashSpeed + BossLearningMemory.GetSlingshotDashSpeedBonus();
        _rigid.linearVelocity = new Vector2(_dashDirection * effectiveSpeed, 0f);
    }

    private void FinishDash()
    {
        BossLearningMemory.EndSlingshotDashAttack();
        _state = AttackState.Idle;
        _nextCommandTime = Time.time + _commandCooldown;
        StopVelocity();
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
