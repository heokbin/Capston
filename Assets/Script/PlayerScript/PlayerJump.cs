using UnityEngine;

public class PlayerJump : MonoBehaviour
{
    private const int MaxAirJumpCount = 1;

    /// <summary>
    /// 점프 하한선이 되는 기본 점프 임펄스
    /// </summary>
    [SerializeField] private float _jumpPower;

    [Header("가변 점프")]
    [SerializeField] private float _jumpHoldForce = 35f;
    [SerializeField] private float _maxJumpHoldTime = 0.22f;
    [SerializeField] private float _jumpReleaseGravityMultiplier = 3.2f;

    [Header("중력")]
    [SerializeField] private float _fallGravityMultiplier = 2.5f;
    [SerializeField] private float _maxFallSpeed = 18f;
    [SerializeField] private float _maxRiseSpeed = 16f;

    [Header("바닥 감지")]
    [SerializeField] private Vector2 _groundCheckOffset = new Vector2(0f, -0.55f);
    [SerializeField] private float _groundCheckRadius = 0.12f;
    [SerializeField] private float _groundCheckDistance = 0.25f;
    [SerializeField] private float _minGroundNormalY = 0.6f;
    [SerializeField] private LayerMask _groundLayer = ~0;

    [Header("점프 보정")]
    [SerializeField] private float _coyoteTime = 0.15f;
    [SerializeField] private float _jumpBufferTime = 0.15f;

    [Header("오디오")]
    [SerializeField] private AudioClip _jump1Clip;
    [SerializeField] private float _jump1Volume = 1f;
    [SerializeField] private float _jump1ClipStartTime;
    [SerializeField] private AudioClip _jump2Clip;
    [SerializeField] private float _jump2Volume = 1f;
    [SerializeField] private float _jump2ClipStartTime;

    private Rigidbody2D _rigid;
    private InputController _input;
    private PlayerDash _playerDash;
    private PlayerShoot _playerShoot;
    private PlayerMeleeAttack _playerMeleeAttack;
    private Collider2D[] _selfColliders;
    private BoxCollider2D _boxCollider;

    /// <summary>
    /// 공중에서 사용한 추가 점프 횟수 (지상 점프는 별도)
    /// </summary>
    private int _airJumpCount;

    private bool _jumpQueued;
    private float _baseGravityScale;
    private float _lastGroundedTime = -999f;
    private float _jumpBufferUntil = -999f;
    private float _jumpHoldTimer;
    private bool _isHoldingJump;

    /// <summary>
    /// 바닥에 닿아 있는지 (FixedUpdate 기준, 다른 스크립트 참조용)
    /// </summary>
    public bool IsGrounded { get; private set; }

    private void Awake()
    {
        _input = GetComponent<InputController>();
        _rigid = GetComponent<Rigidbody2D>();
        _playerDash = GetComponent<PlayerDash>();
        _playerShoot = GetComponent<PlayerShoot>();
        _playerMeleeAttack = GetComponent<PlayerMeleeAttack>();
        _selfColliders = GetComponents<Collider2D>();
        _boxCollider = GetComponent<BoxCollider2D>();
        _baseGravityScale = _rigid.gravityScale;
        _rigid.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        DisableDuplicateCollider();
        ApplyFrictionlessMaterial();

        _input.OnJumpEvent += QueueJump;
        SfxAudioPlayer.Preload(_jump1Clip);
        SfxAudioPlayer.Preload(_jump2Clip);
    }

    private void FixedUpdate()
    {
        var grounded = CheckGrounded();
        var groundedForJump = grounded && _rigid.linearVelocity.y <= 0.01f;
        IsGrounded = groundedForJump;

        if (groundedForJump)
        {
            _airJumpCount = 0;
            _isHoldingJump = false;
            _lastGroundedTime = Time.fixedTime;
            _playerMeleeAttack?.ResetAirMeleeBounceCount();
        }

        if (_playerDash != null && _playerDash.IsAirDashing)
        {
            _isHoldingJump = false;
            return;
        }

        if (_playerShoot != null && _playerShoot.IsRecoilActive)
        {
            _isHoldingJump = false;
            return;
        }

        ApplyVariableJumpGravity();
        ApplyJumpHoldForce();
        ClampVelocity();
        ResolveGroundPenetration();

        var hasJumpInput = _jumpQueued || Time.fixedTime <= _jumpBufferUntil;
        if (!hasJumpInput)
        {
            return;
        }

        if (TryJump(groundedForJump))
        {
            ClearJumpInput();
            return;
        }

        if (!groundedForJump && (_airJumpCount >= MaxAirJumpCount || ShouldBlockAirJumpAfterMeleeBounce()))
        {
            ClearJumpInput();
        }
    }

    private void ClearJumpInput()
    {
        _jumpQueued = false;
        _jumpBufferUntil = -999f;
    }

    private void ApplyVariableJumpGravity()
    {
        var velocity = _rigid.linearVelocity;

        if (velocity.y < 0f)
        {
            _rigid.gravityScale = _baseGravityScale * _fallGravityMultiplier;

            if (velocity.y < -_maxFallSpeed)
            {
                velocity.y = -_maxFallSpeed;
                _rigid.linearVelocity = velocity;
            }

            return;
        }

        if (velocity.y > 0f && !_input.JumpHeld)
        {
            _rigid.gravityScale = _baseGravityScale * _jumpReleaseGravityMultiplier;
            return;
        }

        _rigid.gravityScale = _baseGravityScale;
    }

    private void ApplyJumpHoldForce()
    {
        if (!_isHoldingJump)
        {
            return;
        }

        if (!_input.JumpHeld || _jumpHoldTimer >= _maxJumpHoldTime)
        {
            _isHoldingJump = false;
            return;
        }

        _jumpHoldTimer += Time.fixedDeltaTime;
        _rigid.AddForce(Vector2.up * _jumpHoldForce, ForceMode2D.Force);
    }

    /// <summary>
    /// 비정상적으로 큰 속도로 맵 밖으로 날아가는 것을 방지
    /// </summary>
    private void ClampVelocity()
    {
        var velocity = _rigid.linearVelocity;
        var changed = false;

        if (velocity.y > _maxRiseSpeed)
        {
            velocity.y = _maxRiseSpeed;
            changed = true;
        }

        if (velocity.y < -_maxFallSpeed)
        {
            velocity.y = -_maxFallSpeed;
            changed = true;
        }

        if (changed)
        {
            _rigid.linearVelocity = velocity;
        }
    }

    /// <summary>
    /// 보스 충돌·넉백 등으로 콜라이더가 지면 타일 안으로 밀려 들어간 경우 위로 밀어냄
    /// </summary>
    public void ResolveGroundPenetration()
    {
        if (_boxCollider == null || _rigid == null)
        {
            return;
        }

        var correction = Vector2.zero;
        var overlaps = Physics2D.OverlapBoxAll(
            _boxCollider.bounds.center,
            _boxCollider.bounds.size * 0.95f,
            0f,
            _groundLayer
        );

        for (int i = 0; i < overlaps.Length; i++)
        {
            var other = overlaps[i];
            if (other == null || IsSelfCollider(other) || IsEnemyCollider(other))
            {
                continue;
            }

            var separation = _boxCollider.Distance(other);
            if (!separation.isOverlapped || separation.normal.y < _minGroundNormalY)
            {
                continue;
            }

            correction += separation.normal * -separation.distance;
        }

        if (correction.sqrMagnitude <= 0.000001f)
        {
            return;
        }

        _rigid.position += correction;

        var velocity = _rigid.linearVelocity;
        if (velocity.y < 0f && correction.y > 0f)
        {
            velocity.y = 0f;
            _rigid.linearVelocity = velocity;
        }
    }

    private void QueueJump()
    {
        _jumpQueued = true;

        //연속 입력마다 버퍼 시간이 늘어나 착지 후 자동 점프되는 것을 방지
        if (Time.fixedTime > _jumpBufferUntil)
        {
            _jumpBufferUntil = Time.fixedTime + _jumpBufferTime;
        }
    }

    /// <summary>
    /// 점프를 시도하고 성공 여부를 반환하는 함수
    /// </summary>
    private bool TryJump(bool grounded)
    {
        var canUseCoyote = Time.fixedTime - _lastGroundedTime <= _coyoteTime;

        if (!grounded && ShouldBlockAirJumpAfterMeleeBounce())
        {
            return false;
        }

        if (grounded || canUseCoyote)
        {
            ApplyJumpForce();
            PlayJump1Sound();
            _airJumpCount = 0;
            PlayerBehaviorTracker.Active?.RecordJumpPerformed();
            return true;
        }

        if (_airJumpCount >= MaxAirJumpCount)
        {
            return false;
        }

        _airJumpCount++;
        ApplyJumpForce();
        PlayJump2Sound();
        PlayerBehaviorTracker.Active?.RecordJumpPerformed();
        return true;
    }

    private void PlayJump1Sound()
    {
        SfxAudioPlayer.Play(_jump1Clip, transform.position, _jump1Volume, _jump1ClipStartTime);
    }

    private void PlayJump2Sound()
    {
        SfxAudioPlayer.Play(_jump2Clip, transform.position, _jump2Volume, _jump2ClipStartTime);
    }

    private bool ShouldBlockAirJumpAfterMeleeBounce()
    {
        return _playerMeleeAttack != null && _playerMeleeAttack.AirMeleeBounceCount >= 2;
    }

    private void ApplyJumpForce()
    {
        var vel = _rigid.linearVelocity;
        vel.y = 0f;
        _rigid.linearVelocity = vel;
        _rigid.AddForce(Vector2.up * _jumpPower, ForceMode2D.Impulse);
        _jumpHoldTimer = 0f;
        _isHoldingJump = true;
    }

    private bool CheckGrounded()
    {
        var hits = GetGroundHits();

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider == null
                || IsSelfCollider(hits[i].collider)
                || IsEnemyCollider(hits[i].collider))
            {
                continue;
            }

            if (hits[i].normal.y < _minGroundNormalY)
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private RaycastHit2D[] GetGroundHits()
    {
        if (_boxCollider == null)
        {
            var checkPos = GetGroundCheckPosition();
            var raycastOrigin = checkPos + Vector2.up * 0.08f;
            return Physics2D.RaycastAll(
                raycastOrigin,
                Vector2.down,
                _groundCheckDistance + 0.08f,
                _groundLayer
            );
        }

        var bounds = _boxCollider.bounds;
        var castSize = new Vector2(bounds.size.x * 0.75f, Mathf.Max(0.02f, _groundCheckRadius * 0.5f));
        var boxCastOrigin = new Vector2(bounds.center.x, bounds.min.y + castSize.y * 0.5f + 0.02f);

        return Physics2D.BoxCastAll(
            boxCastOrigin,
            castSize,
            0f,
            Vector2.down,
            _groundCheckDistance,
            _groundLayer
        );
    }

    private Vector2 GetGroundCheckPosition()
    {
        if (_boxCollider != null)
        {
            var bounds = _boxCollider.bounds;
            return new Vector2(bounds.center.x, bounds.min.y + 0.02f);
        }

        return (Vector2)transform.position + _groundCheckOffset;
    }

    private bool IsSelfCollider(Collider2D collider)
    {
        for (int i = 0; i < _selfColliders.Length; i++)
        {
            if (_selfColliders[i] == collider)
            {
                return true;
            }
        }

        return collider.transform.IsChildOf(transform);
    }

    private static bool IsEnemyCollider(Collider2D collider)
    {
        return collider != null && collider.GetComponentInParent<Enemy>() != null;
    }

    private void DisableDuplicateCollider()
    {
        var box = GetComponent<BoxCollider2D>();
        var capsule = GetComponent<CapsuleCollider2D>();

        if (box != null && capsule != null && capsule.enabled)
        {
            capsule.enabled = false;
        }
    }

    private void ApplyFrictionlessMaterial()
    {
        var material = new PhysicsMaterial2D("PlayerFrictionless")
        {
            friction = 0f,
            bounciness = 0f
        };

        for (int i = 0; i < _selfColliders.Length; i++)
        {
            if (_selfColliders[i] != null)
            {
                _selfColliders[i].sharedMaterial = material;
            }
        }
    }

    private void OnDestroy()
    {
        if (_input != null)
        {
            _input.OnJumpEvent -= QueueJump;
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        var checkPos = Application.isPlaying ? GetGroundCheckPosition() : (Vector2)transform.position + _groundCheckOffset;

        Gizmos.color = Color.green;

        if (_boxCollider == null)
        {
            var castOrigin = checkPos + Vector2.up * 0.08f;
            Gizmos.DrawWireSphere(checkPos, _groundCheckRadius);
            Gizmos.DrawLine(castOrigin, castOrigin + Vector2.down * (_groundCheckDistance + 0.08f));
            return;
        }

        var bounds = _boxCollider.bounds;
        var castSize = new Vector2(bounds.size.x * 0.75f, Mathf.Max(0.02f, _groundCheckRadius * 0.5f));
        var castOriginBox = new Vector2(bounds.center.x, bounds.min.y + castSize.y * 0.5f + 0.02f);
        Gizmos.DrawWireCube(castOriginBox, castSize);
        Gizmos.DrawWireCube(castOriginBox + Vector2.down * _groundCheckDistance, castSize);
    }
#endif
}
