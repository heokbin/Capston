using System;
using UnityEngine;

/// <summary>
/// 전반적인 Input을 관리하는 클래스
/// </summary>
public class InputController : MonoBehaviour
{

    /// <summary>
    /// 플레이어의 좌우 입력 이벤트
    /// </summary>
    public event Action<float> OnMoveEvent;

    /// <summary>
    /// 플레이어 점프 이벤트
    /// </summary>
    public event Action OnJumpEvent;

    /// <summary>
    /// 플레이어 근접 공격 이벤트
    /// </summary>
    public event Action OnAttackEvent;

    /// <summary>
    /// 플레이어 사격 이벤트
    /// </summary>
    public event Action OnShootEvent;

    /// <summary>
    /// 플레이어 대쉬 이벤트
    /// </summary>
    public event Action OnDashEvent;

    /// <summary>
    /// 플레이어 숙이기 이벤트 (true: 숙임, false: 일어남)
    /// </summary>
    public event Action<bool> OnCrouchEvent;

    private bool _wasCrouching;

    /// <summary>
    /// 현재 좌우 입력 값 (-1, 0, 1)
    /// </summary>
    public float HorizontalInput { get; private set; }

    /// <summary>
    /// 점프 키를 누르고 있는지 여부
    /// </summary>
    public bool JumpHeld { get; private set; }

    /// <summary>
    /// 숙이기 키를 누르고 있는지 여부
    /// </summary>
    public bool CrouchHeld { get; private set; }

    private PlayerShoot _playerShoot;
    private PlayerCrouch _playerCrouch;
    private float _inputLockEndUnscaledTime = -999f;

    public bool IsInputLocked => Time.unscaledTime < _inputLockEndUnscaledTime;

    private void Awake()
    {
        _playerShoot = GetComponent<PlayerShoot>();
        _playerCrouch = GetComponent<PlayerCrouch>();
    }

    private void Update()
    {
        if (PauseManager.BlocksGameplayInput)
        {
            ClearInputWhileLocked();
            return;
        }

        if (IsInputLocked)
        {
            ClearInputWhileLocked();
            return;
        }

        CrouchPlayer();
        JumpPlayer();
        AttackPlayer();
        ShootPlayer();
        MovePlayer();
        DashPlayer();
    }

    public void LockInput(float duration)
    {
        if (duration <= 0f)
        {
            return;
        }

        _inputLockEndUnscaledTime = Mathf.Max(_inputLockEndUnscaledTime, Time.unscaledTime + duration);
    }

    private void ClearInputWhileLocked()
    {
        JumpHeld = false;
        CrouchHeld = false;
        HorizontalInput = 0f;

        if (_wasCrouching)
        {
            _wasCrouching = false;
            OnCrouchEvent?.Invoke(false);
        }

        OnMoveEvent?.Invoke(0f);
    }

    /// <summary>
    /// 플레이어 근접 공격 입력을 감지하는 함수
    /// </summary>
    private void AttackPlayer()
    {
        if (IsAttackBlockedByCrouch())
        {
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            OnAttackEvent?.Invoke();
        }
    }

    /// <summary>
    /// 플레이어 사격 입력을 감지하는 함수
    /// </summary>
    private void ShootPlayer()
    {
        if (IsAttackBlockedByCrouch())
        {
            return;
        }

        if (Input.GetMouseButtonDown(1))
        {
            OnShootEvent?.Invoke();
        }
    }

    /// <summary>
    /// 플레이어 점프 입력을 감지하는 함수
    /// </summary>
    private void JumpPlayer()
    {
        JumpHeld = Input.GetKey(KeyCode.Space);

        //만약 스페이스바를 눌렀다면?
        if (Input.GetKeyDown(KeyCode.Space))
        {
            //점프 이벤트를 발행
            OnJumpEvent?.Invoke();
        }
    }

    /// <summary>
    /// 플레이어 숙이기 입력을 감지하는 함수
    /// </summary>
    private void CrouchPlayer()
    {
        bool isCrouching = Input.GetKey(KeyCode.S);
        CrouchHeld = isCrouching;

        if (isCrouching == _wasCrouching)
        {
            return;
        }

        _wasCrouching = isCrouching;
        OnCrouchEvent?.Invoke(isCrouching);
    }

    /// <summary>
    /// 플레이어 대쉬 입력을 감지하는 함수
    /// </summary>
    private void DashPlayer()
    {
        if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
        {
            OnDashEvent?.Invoke();
        }
    }

    /// <summary>
    /// 플레이어 이동 입력을 감지하는 함수
    /// </summary>
    private void MovePlayer()
    {
        float x = 0f;

        if (Input.GetKey(KeyCode.A))
        {
            x -= 1f;
        }

        if (Input.GetKey(KeyCode.D))
        {
            x += 1f;
        }

        if (_playerShoot != null && _playerShoot.IsMoveLocked)
        {
            x = 0f;
        }

        HorizontalInput = x;
        OnMoveEvent?.Invoke(x);
    }

    private bool IsAttackBlockedByCrouch()
    {
        return _playerCrouch != null && _playerCrouch.IsCrouching;
    }
}