using UnityEngine;

/// <summary>
/// 플레이어 숙이기를 관리하는 클래스
/// </summary>
public class PlayerCrouch : MonoBehaviour
{
    [SerializeField] private float _crouchHeightScale = 0.5f;

    private InputController _input;
    private Rigidbody2D _rigid;
    private BoxCollider2D _collider;
    private PlayerJump _playerJump;
    private Vector3 _originalScale;
    private Vector2 _originalColliderSize;
    private Vector2 _originalColliderOffset;
    private bool _isCrouching;
    private bool _isCrouchScaleActive;

    private void Awake()
    {
        _input = GetComponent<InputController>();
        _rigid = GetComponent<Rigidbody2D>();
        _collider = GetComponent<BoxCollider2D>();
        _playerJump = GetComponent<PlayerJump>();
        _originalScale = transform.localScale;

        if (_collider != null)
        {
            _originalColliderSize = _collider.size;
            _originalColliderOffset = _collider.offset;
        }

        _input.OnCrouchEvent += HandleCrouch;
        _input.OnJumpEvent += HandleJump;
    }

    private void Update()
    {
        if (_isCrouching && !CanCrouch())
        {
            SetCrouch(false);
            return;
        }

        if (!_isCrouching && CanCrouch() && _input != null && _input.CrouchHeld)
        {
            SetCrouch(true);
        }
    }

    private void HandleCrouch(bool isCrouching)
    {
        if (isCrouching && !CanCrouch())
        {
            return;
        }

        SetCrouch(isCrouching);
    }

    private void HandleJump()
    {
        if (_isCrouching)
        {
            SetCrouch(false);
        }
    }

    private void SetCrouch(bool isCrouching)
    {
        if (isCrouching && !_isCrouching)
        {
            PlayerBehaviorTracker.Active?.RecordCrouchPerformed();
        }

        _isCrouching = isCrouching;
        var bottomY = GetColliderBottomY();
        transform.localScale = _originalScale;

        if (isCrouching)
        {
            ApplyCrouchColliderAndScale();
            SnapToBottomY(bottomY);
            return;
        }

        ApplyStandColliderAndScale();
        SnapToBottomY(bottomY);
    }

    private bool CanCrouch()
    {
        return _playerJump == null || _playerJump.IsGrounded;
    }

    /// <summary>
    /// 숙이기 스케일/콜라이더 적용
    /// </summary>
    private void ApplyCrouchColliderAndScale()
    {
        if (_collider == null)
        {
            return;
        }

        _collider.size = new Vector2(
            _originalColliderSize.x,
            _originalColliderSize.y * _crouchHeightScale
        );
        var originalBottomY = _originalColliderOffset.y - _originalColliderSize.y * 0.5f;
        _collider.offset = new Vector2(
            _originalColliderOffset.x,
            originalBottomY + _collider.size.y * 0.5f
        );
    }

    /// <summary>
    /// 일어서기 스케일/콜라이더 복구
    /// </summary>
    private void ApplyStandColliderAndScale()
    {
        SetCrouchScaleActive(false);
        transform.localScale = _originalScale;

        if (_collider == null)
        {
            return;
        }

        _collider.size = _originalColliderSize;
        _collider.offset = _originalColliderOffset;
    }

    public void SetCrouchScaleActive(bool active)
    {
        if (_isCrouchScaleActive == active)
        {
            return;
        }

        _isCrouchScaleActive = active;
        transform.localScale = _originalScale;
    }

    /// <summary>
    /// 콜라이더 발밑 Y를 targetBottomY에 맞추는 함수
    /// </summary>
    private void SnapToBottomY(float targetBottomY)
    {
        Physics2D.SyncTransforms();

        var deltaY = targetBottomY - GetColliderBottomY();
        if (Mathf.Approximately(deltaY, 0f))
        {
            return;
        }

        if (_rigid != null)
        {
            _rigid.position += new Vector2(0f, deltaY);

            var vel = _rigid.linearVelocity;
            if (Mathf.Abs(vel.y) > 12f)
            {
                vel.y = Mathf.Clamp(vel.y, -12f, 12f);
                _rigid.linearVelocity = vel;
            }

            return;
        }

        transform.position += new Vector3(0f, deltaY, 0f);
    }

    /// <summary>
    /// 현재 콜라이더 발밑 월드 Y 좌표
    /// </summary>
    private float GetColliderBottomY()
    {
        if (_collider != null)
        {
            return _collider.bounds.min.y;
        }

        var halfHeight = _originalScale.y * 0.5f;
        return transform.position.y - halfHeight;
    }

    public bool IsCrouching => _isCrouching;
    public bool IsCrouchScaleActive => _isCrouchScaleActive;
    public float CrouchHeightScale => _crouchHeightScale;

    public void ForceStandCollider()
    {
        _isCrouching = false;
        ApplyStandColliderAndScale();
    }

    private void OnDestroy()
    {
        if (_input != null)
        {
            _input.OnCrouchEvent -= HandleCrouch;
            _input.OnJumpEvent -= HandleJump;
        }
    }
}
