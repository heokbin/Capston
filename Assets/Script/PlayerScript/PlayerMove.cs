using UnityEngine;

/// <summary>
/// 플레이어 이동을 관리하는 클래스
/// </summary>
public class PlayerMove : MonoBehaviour
{

    /// <summary>
    /// 이동 스피드
    /// </summary>
    [SerializeField] private float _moveSpd;

    /// <summary>
    /// 입력 없을 때 수평 속도를 0으로 줄이는 감속 (반작용 후 미끄러짐 방지)
    /// </summary>
    [SerializeField] private float _stopDeceleration = 40f;
    [SerializeField] private float _crouchMoveSpeed = 3f;

    /// <summary>
    /// 물리 사용을 위하여 Rigidbody를 받기
    /// </summary>
    private Rigidbody2D _rigid;

    private PlayerShoot _playerShoot;
    private PlayerMeleeAttack _playerMeleeAttack;
    private PlayerDash _playerDash;
    private PlayerCrouch _playerCrouch;
    private PlayerEnemyCollision _playerEnemyCollision;

    /// <summary>
    /// Input사용을 위하여 InputController를 받기
    /// </summary>
    private InputController _input;

    private void Awake()
    {
        //GetComponent로 찾아오기
        _input = GetComponent<InputController>();
        _rigid = GetComponent<Rigidbody2D>();
        _playerShoot = GetComponent<PlayerShoot>();
        _playerMeleeAttack = GetComponent<PlayerMeleeAttack>();
        _playerDash = GetComponent<PlayerDash>();
        _playerCrouch = GetComponent<PlayerCrouch>();
        _playerEnemyCollision = GetComponent<PlayerEnemyCollision>();

        //Input에 이동 이벤트 구독
        _input.OnMoveEvent += HandleMove;
    }

    /// <summary>
    /// 이동 이벤트를 처리하는 함수
    /// </summary>
    /// <param name="x">입력정보</param>
    private void HandleMove(float x)
    {
        if (IsDashing())
        {
            return;
        }

        if (IsMoveLocked())
        {
            x = 0f;
        }

        var vel = _rigid.linearVelocity;
        var recoil = GetRecoilKnockback();

        if (Mathf.Abs(x) > 0.01f)
        {
            //이동 중에도 반작용 수평 성분이 유지되도록 합산
            vel.x = x * GetCurrentMoveSpeed() + recoil.x;
        }
        else if (!IsRecoilActive())
        {
            vel.x = Mathf.MoveTowards(vel.x, 0f, _stopDeceleration * Time.deltaTime);
        }
        else
        {
            vel.x = Mathf.MoveTowards(vel.x, recoil.x, _stopDeceleration * Time.deltaTime);
        }

        _rigid.linearVelocity = vel;
    }

    private Vector2 GetRecoilKnockback()
    {
        var recoil = Vector2.zero;
        if (_playerShoot != null)
        {
            recoil += _playerShoot.RecoilKnockback;
        }

        if (_playerMeleeAttack != null)
        {
            recoil += _playerMeleeAttack.HitRecoilKnockback;
        }

        if (_playerEnemyCollision != null)
        {
            recoil += _playerEnemyCollision.HitKnockbackVelocity;
        }

        return recoil;
    }

    /// <summary>
    /// 반작용 직후에는 감속을 건너뛰어 넉백이 느껴지도록 함
    /// </summary>
    private bool IsRecoilActive()
    {
        return (_playerShoot != null && _playerShoot.IsRecoilActive)
            || (_playerMeleeAttack != null && _playerMeleeAttack.IsHitRecoilActive)
            || (_playerEnemyCollision != null && _playerEnemyCollision.IsHitKnockbackActive);
    }

    private bool IsMoveLocked()
    {
        return (_playerShoot != null && _playerShoot.IsMoveLocked)
            || (_playerEnemyCollision != null && _playerEnemyCollision.IsHitKnockbackActive);
    }

    private bool IsDashing()
    {
        return _playerDash != null && _playerDash.IsDashing;
    }

    private float GetCurrentMoveSpeed()
    {
        var moveSpeed = _playerCrouch != null && _playerCrouch.IsCrouching
            ? _crouchMoveSpeed
            : _moveSpd;

        if (_playerMeleeAttack != null)
        {
            moveSpeed *= _playerMeleeAttack.MoveSpeedMultiplier;
        }

        return moveSpeed;
    }

    private void OnDestroy()
    {
        //Input이 아직 존재한다면?
        if( _input != null)
        {
            //이벤트 구독을 해제
            _input.OnMoveEvent -= HandleMove;
        }
    }
}