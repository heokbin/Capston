using UnityEngine;

/// <summary>
/// BossMovemetAI가 선택한 이동 명령을 Rigidbody2D 속도로 변환하는 실행 계층.
/// AI 판단 로직은 없으며, MoveHorizontal / Stop 호출만 처리한다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class BossControllerAI : MonoBehaviour
{
    // _moveSpeed: 값을 늘리면 → 보스가 좌우로 더 빠르게 이동.
    // 값을 줄이면 → 접근·후퇴·유지 거리 조정이 더 느리고 여유롭게 느껴짐.
    [SerializeField] private float _moveSpeed = 3f;
    [SerializeField] private BossController _bossController;

    private Rigidbody2D _rigid;
    private float _moveDirection;
    private bool _hasMovementCommand;

    public float BaseMoveSpeed => _moveSpeed;
    public float EffectiveMoveSpeed => BossLearningMemory.GetBossMoveSpeed();

    private void Awake()
    {
        _rigid = GetComponent<Rigidbody2D>();
        if (_bossController == null)
        {
            _bossController = GetComponent<BossController>();
        }
    }

    private void FixedUpdate()
    {
        if (_rigid == null || !_hasMovementCommand)
        {
            return;
        }

        var velocity = _rigid.linearVelocity;
        velocity.x = _moveDirection * BossLearningMemory.GetBossMoveSpeed();
        _rigid.linearVelocity = velocity;
    }

    // direction > 0 → 오른쪽, < 0 → 왼쪽. 이동 방향에 맞춰 스프라이트도 자동 반전.
    public void MoveHorizontal(float direction)
    {
        _moveDirection = Mathf.Abs(direction) > 0.01f ? Mathf.Sign(direction) : 0f;
        _hasMovementCommand = Mathf.Abs(_moveDirection) > 0.01f;

        if (!_hasMovementCommand)
        {
            if (_rigid != null)
            {
                var velocity = _rigid.linearVelocity;
                velocity.x = 0f;
                _rigid.linearVelocity = velocity;
            }

            return;
        }

        _bossController?.FaceDirection(_moveDirection);
    }

    public void MoveToward(Transform target)
    {
        if (target == null)
        {
            Stop();
            return;
        }

        MoveHorizontal(target.position.x - transform.position.x);
    }

    public void MoveAwayFrom(Transform target)
    {
        if (target == null)
        {
            Stop();
            return;
        }

        MoveHorizontal(transform.position.x - target.position.x);
    }

    public void Stop()
    {
        _moveDirection = 0f;
        _hasMovementCommand = false;

        if (_rigid == null)
        {
            return;
        }

        var velocity = _rigid.linearVelocity;
        velocity.x = 0f;
        _rigid.linearVelocity = velocity;
    }
}
