using UnityEngine;

/// <summary>
/// Shift 입력으로 좌우 대쉬를 처리하는 클래스 (히트박스/콜라이더 크기는 변경하지 않음)
/// </summary>
public class PlayerDash : MonoBehaviour
{
    [SerializeField] private float _dashSpeed = 20f;
    [SerializeField] private float _dashDuration = 0.14f;
    [SerializeField] private float _dashCooldown = 0.5f;
    [SerializeField] private bool _allowAirDash = true;
    [SerializeField] private AudioClip _dashClip;
    [SerializeField] private float _dashVolume = 1f;
    [SerializeField] private float _dashClipStartTime;

    private InputController _input;
    private Rigidbody2D _rigid;
    private PlayerJump _playerJump;
    private PlayerShoot _playerShoot;
    private PlayerCrouch _playerCrouch;

    private bool _isDashing;
    private bool _isAirDashing;
    private bool _airDashUsed;
    private float _dashEndTime;
    private float _cooldownEndTime;
    private float _gravityScaleBeforeDash;
    private int _dashDirection = 1;
    private int _lastMoveDirection = 1;

    /// <summary>
    /// 대쉬 중인지 여부
    /// </summary>
    public bool IsDashing => _isDashing;
    public bool IsAirDashing => _isDashing && _isAirDashing;

    private void Awake()
    {
        _input = GetComponent<InputController>();
        _rigid = GetComponent<Rigidbody2D>();
        _playerJump = GetComponent<PlayerJump>();
        _playerShoot = GetComponent<PlayerShoot>();
        _playerCrouch = GetComponent<PlayerCrouch>();

        if (_input != null)
        {
            _input.OnMoveEvent += HandleMove;
            _input.OnDashEvent += HandleDash;
        }

        SfxAudioPlayer.Preload(_dashClip);
    }

    private void FixedUpdate()
    {
        var grounded = _playerJump == null || _playerJump.IsGrounded;
        if (grounded)
        {
            _airDashUsed = false;
        }

        if (!_isDashing)
        {
            return;
        }

        if (Time.time >= _dashEndTime)
        {
            EndDash();
            return;
        }

        var velocity = _rigid.linearVelocity;
        velocity.x = _dashDirection * _dashSpeed;
        if (_isAirDashing)
        {
            velocity.y = 0f;
            _rigid.gravityScale = 0f;
        }

        _rigid.linearVelocity = velocity;
    }

    /// <summary>
    /// 대쉬 입력 처리
    /// </summary>
    private void HandleDash()
    {
        if (_isDashing || Time.time < _cooldownEndTime)
        {
            return;
        }

        if (_playerShoot != null && _playerShoot.IsMoveLocked)
        {
            return;
        }

        if (_playerCrouch != null && _playerCrouch.IsCrouching)
        {
            return;
        }

        var grounded = _playerJump == null || _playerJump.IsGrounded;
        if (!grounded && (!_allowAirDash || _airDashUsed))
        {
            return;
        }

        var inputX = GetHorizontalInput();
        if (Mathf.Abs(inputX) > 0.01f)
        {
            _dashDirection = inputX > 0f ? 1 : -1;
            _lastMoveDirection = _dashDirection;
        }
        else
        {
            _dashDirection = _lastMoveDirection;
        }

        _isDashing = true;
        _isAirDashing = !grounded;
        if (_isAirDashing)
        {
            _airDashUsed = true;
        }

        _dashEndTime = Time.time + _dashDuration;
        _cooldownEndTime = Time.time + _dashCooldown;
        PlayerBehaviorTracker.Active?.RecordDashPerformed();
        _gravityScaleBeforeDash = _rigid.gravityScale;

        if (_isAirDashing)
        {
            _rigid.gravityScale = 0f;
        }

        var velocity = _rigid.linearVelocity;
        velocity.x = _dashDirection * _dashSpeed;
        if (_isAirDashing)
        {
            velocity.y = 0f;
        }

        _rigid.linearVelocity = velocity;
        PlayDashSound();
    }

    private void PlayDashSound()
    {
        SfxAudioPlayer.Play(_dashClip, transform.position, _dashVolume, _dashClipStartTime);
    }

    private void EndDash()
    {
        _isDashing = false;

        var velocity = _rigid.linearVelocity;
        velocity.x = 0f;
        _rigid.linearVelocity = velocity;

        if (_isAirDashing)
        {
            _rigid.gravityScale = _gravityScaleBeforeDash;
            _isAirDashing = false;
        }
    }

    private void HandleMove(float x)
    {
        if (Mathf.Abs(x) <= 0.01f)
        {
            return;
        }

        _lastMoveDirection = x > 0f ? 1 : -1;
    }

    /// <summary>
    /// 현재 A/D 입력 (없으면 마지막 이동 방향으로 대쉬)
    /// </summary>
    private float GetHorizontalInput()
    {
        var x = 0f;

        if (Input.GetKey(KeyCode.A))
        {
            x -= 1f;
        }

        if (Input.GetKey(KeyCode.D))
        {
            x += 1f;
        }

        return x;
    }

    private void OnDestroy()
    {
        if (_input != null)
        {
            _input.OnMoveEvent -= HandleMove;
            _input.OnDashEvent -= HandleDash;
        }
    }
}
