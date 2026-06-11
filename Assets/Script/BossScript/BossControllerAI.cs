using UnityEngine;

/// <summary>
/// 보스 AI가 요청한 이동/정지/방향 전환을 실제 Rigidbody에 적용하는 클래스
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class BossControllerAI : MonoBehaviour
{
    [SerializeField] private float _moveSpeed = 3f;
    [SerializeField] private BossController _bossController;

    private Rigidbody2D _rigid;
    private float _moveDirection;
    private bool _hasMovementCommand;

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
        velocity.x = _moveDirection * _moveSpeed;
        _rigid.linearVelocity = velocity;
    }

    public void MoveHorizontal(float direction)
    {
        _moveDirection = Mathf.Abs(direction) > 0.01f ? Mathf.Sign(direction) : 0f;
        _hasMovementCommand = Mathf.Abs(_moveDirection) > 0.01f;

        if (Mathf.Abs(_moveDirection) > 0.01f)
        {
            _bossController?.FaceDirection(_moveDirection);
        }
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
