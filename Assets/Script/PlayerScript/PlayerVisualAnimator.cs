using UnityEngine;

/// <summary>
/// 플레이어 충돌체는 그대로 두고, 스프라이트 표시만 프레임 애니메이션으로 바꾸는 클래스
/// </summary>
[DefaultExecutionOrder(-100)]
public class PlayerVisualAnimator : MonoBehaviour
{
    private enum VisualState
    {
        Idle,
        Run,
        JumpStart,
        Airborne,
        Land,
        Crouch,
        Dash,
        Emote,
        Attack,
        Death
    }

    [SerializeField] private string _visualObjectName = "PlayerVisual";
    [SerializeField] private bool _invertFacing;
    [SerializeField] private float _visualHeight = 1f;
    [SerializeField] private float _visualBottomOffset = -0.5f;
    [SerializeField] private float _idleFrameRate = 6f;
    [SerializeField] private float _runFrameRate = 12f;
    [SerializeField] private float _jumpStartFrameRate = 12f;
    [SerializeField] private float _airborneFrameRate = 8f;
    [SerializeField] private float _landFrameRate = 12f;
    [SerializeField] private float _crouchFrameRate = 6f;
    [SerializeField] private float _crouchFinalFrameWidthMultiplier = 1.5f;
    [SerializeField] private float _dashFrameRate = 16f;
    [SerializeField] private float _emoteFrameRate = 8f;
    [SerializeField] private float _idleEmoteDelay = 5f;
    [SerializeField] private bool _enableIdleEmote;
    [SerializeField] private float _attackFrameRate = 14f;
    [SerializeField] private float _deathFrameRate = 8f;
    [SerializeField] private int _minimumSortingOrder = 2;
    [SerializeField] private Sprite[] _idleFrames;
    [SerializeField] private Sprite[] _emoteFrames;
    [SerializeField] private Sprite[] _runFrames;
    [SerializeField] private Sprite[] _jumpStartFrames;
    [SerializeField] private Sprite[] _airborneFrames;
    [SerializeField] private Sprite[] _landFrames;
    [SerializeField] private Sprite[] _crouchFrames;
    [SerializeField] private Sprite[] _dashFrames;
    [SerializeField] private Sprite[] _attackFrames;
    [SerializeField] private Sprite[] _deathFrames;

    private Rigidbody2D _rigid;
    private InputController _input;
    private PlayerJump _playerJump;
    private PlayerDash _playerDash;
    private PlayerCrouch _playerCrouch;
    private PlayerMeleeAttack _playerMeleeAttack;
    private PlayerEnemyCollision _playerEnemyCollision;
    private SpriteRenderer _sourceRenderer;
    private Transform _visualTransform;
    private float _facingSign = 1f;
    private float _stateTimer;
    private float _idleTimer;
    private bool _isCrouching;
    private bool _jumpStarted;
    private bool _wasGrounded = true;
    private bool _isDead;
    private bool _wasHitKnockbackActive;
    private bool _holdHitFacingUntilMoveInput;
    private VisualState _currentState = VisualState.Idle;

    public SpriteRenderer VisualRenderer { get; private set; }

    private void Awake()
    {
        _rigid = GetComponent<Rigidbody2D>();
        _input = GetComponent<InputController>();
        _playerJump = GetComponent<PlayerJump>();
        _playerDash = GetComponent<PlayerDash>();
        _playerCrouch = GetComponent<PlayerCrouch>();
        _playerMeleeAttack = GetComponent<PlayerMeleeAttack>();
        _playerEnemyCollision = GetComponent<PlayerEnemyCollision>();
        _sourceRenderer = GetComponent<SpriteRenderer>();

        EnsureVisualRenderer();

        if (!_enableIdleEmote)
        {
            _emoteFrames = null;
        }

        if (_input != null)
        {
            _input.OnCrouchEvent += HandleCrouch;
            _input.OnJumpEvent += HandleJump;
            _input.OnAttackEvent += HandleMeleeAttack;
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
        {
            BeginJumpAnimation();
        }
    }

    private void LateUpdate()
    {
        if (_visualTransform == null)
        {
            return;
        }

        UpdateFacing();

        var nextState = GetNextState();
        if (nextState != _currentState)
        {
            _currentState = nextState;
            _stateTimer = 0f;
        }

        _stateTimer += Time.deltaTime;
        var currentSprite = GetCurrentSprite();
        VisualRenderer.sprite = currentSprite;
        UpdateCrouchScale(currentSprite);
        ApplyVisualPlacement();

        if (_sourceRenderer != null)
        {
            _sourceRenderer.enabled = false;
        }
    }

    private void EnsureVisualRenderer()
    {
        var visual = transform.Find(_visualObjectName);
        if (visual == null)
        {
            var visualObject = new GameObject(_visualObjectName);
            visual = visualObject.transform;
            visual.SetParent(transform);
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one;
        }

        _visualTransform = visual;
        VisualRenderer = visual.GetComponent<SpriteRenderer>();
        if (VisualRenderer == null)
        {
            VisualRenderer = visual.gameObject.AddComponent<SpriteRenderer>();
        }

        if (_sourceRenderer != null)
        {
            VisualRenderer.sprite = _sourceRenderer.sprite;
            VisualRenderer.color = _sourceRenderer.color;
            VisualRenderer.flipY = _sourceRenderer.flipY;
            VisualRenderer.sortingLayerID = _sourceRenderer.sortingLayerID;
            VisualRenderer.sortingOrder = Mathf.Max(_sourceRenderer.sortingOrder, _minimumSortingOrder);
            VisualRenderer.sharedMaterial = _sourceRenderer.sharedMaterial;
            _sourceRenderer.enabled = false;
        }

        if (_idleFrames != null && _idleFrames.Length > 0)
        {
            VisualRenderer.sprite = _idleFrames[0];
        }

        ApplyVisualPlacement();
    }

    private void UpdateFacing()
    {
        if (_isDead)
        {
            return;
        }

        var isHitKnockbackActive = IsHitKnockbackActive();
        if (!isHitKnockbackActive && _wasHitKnockbackActive)
        {
            _wasHitKnockbackActive = false;
            FaceLastHitSource();
            _holdHitFacingUntilMoveInput = true;
            return;
        }

        _wasHitKnockbackActive = isHitKnockbackActive;

        if (_currentState == VisualState.Attack && !IsAnimationFinished(_attackFrames, _attackFrameRate))
        {
            return;
        }

        var inputX = _input != null ? _input.HorizontalInput : 0f;
        if (Mathf.Abs(inputX) > 0.01f)
        {
            _holdHitFacingUntilMoveInput = false;
            _facingSign = Mathf.Sign(inputX);
            return;
        }

        if (_holdHitFacingUntilMoveInput)
        {
            return;
        }

        if (_rigid != null && Mathf.Abs(_rigid.linearVelocity.x) > 0.08f)
        {
            var velocitySign = Mathf.Sign(_rigid.linearVelocity.x);
            _facingSign = isHitKnockbackActive ? -velocitySign : velocitySign;
        }
    }

    private bool IsHitKnockbackActive()
    {
        return _playerEnemyCollision != null && _playerEnemyCollision.IsHitKnockbackActive;
    }

    private void FaceLastHitSource()
    {
        if (_playerEnemyCollision == null || !_playerEnemyCollision.HasLastHitSourcePosition)
        {
            return;
        }

        var directionX = _playerEnemyCollision.LastHitSourcePosition.x - transform.position.x;
        if (Mathf.Abs(directionX) > 0.01f)
        {
            _facingSign = Mathf.Sign(directionX);
        }
    }

    private VisualState GetNextState()
    {
        if (_isDead)
        {
            return VisualState.Death;
        }

        if (_currentState == VisualState.Attack && !IsAnimationFinished(_attackFrames, _attackFrameRate))
        {
            return VisualState.Attack;
        }

        if (_currentState == VisualState.Emote && _enableIdleEmote && HasFrames(_emoteFrames))
        {
            var velocityForEmote = _rigid != null ? _rigid.linearVelocity : Vector2.zero;
            if (IsMoving(velocityForEmote))
            {
                ResetIdleTimer();
            }
            else if (!IsAnimationFinished(_emoteFrames, _emoteFrameRate))
            {
                return VisualState.Emote;
            }
        }

        var grounded = _playerJump == null || _playerJump.IsGrounded;
        var velocity = _rigid != null ? _rigid.linearVelocity : Vector2.zero;

        if (!grounded)
        {
            _isCrouching = false;
        }
        else if (_playerCrouch != null && _playerCrouch.IsCrouching)
        {
            _isCrouching = true;
        }

        if (_currentState == VisualState.JumpStart && !IsAnimationFinished(_jumpStartFrames, _jumpStartFrameRate))
        {
            ResetIdleTimer();
            return VisualState.JumpStart;
        }

        if (_playerDash != null && _playerDash.IsDashing)
        {
            ResetIdleTimer();
            _wasGrounded = grounded;
            return VisualState.Dash;
        }

        if (_isCrouching)
        {
            ResetIdleTimer();
            _wasGrounded = true;
            return VisualState.Crouch;
        }

        if (_currentState == VisualState.Land && !IsAnimationFinished(_landFrames, _landFrameRate))
        {
            return VisualState.Land;
        }

        if (!_wasGrounded && grounded)
        {
            ResetIdleTimer();
            _wasGrounded = grounded;
            return VisualState.Land;
        }

        if (!grounded)
        {
            ResetIdleTimer();
            if (_wasGrounded || _jumpStarted)
            {
                _wasGrounded = false;
                _jumpStarted = false;
                return VisualState.JumpStart;
            }

            return VisualState.Airborne;
        }

        _jumpStarted = false;
        _wasGrounded = true;

        if (IsMoving(velocity))
        {
            ResetIdleTimer();
            return VisualState.Run;
        }

        _idleTimer += Time.deltaTime;
        if (_enableIdleEmote && _idleTimer >= _idleEmoteDelay && HasFrames(_emoteFrames))
        {
            _idleTimer = 0f;
            return VisualState.Emote;
        }

        return VisualState.Idle;
    }

    private bool IsMoving(Vector2 velocity)
    {
        var inputX = _input != null ? _input.HorizontalInput : 0f;
        return Mathf.Abs(inputX) > 0.01f || Mathf.Abs(velocity.x) > 0.08f;
    }

    private Sprite GetCurrentSprite()
    {
        return _currentState switch
        {
            VisualState.Run => GetFrame(_runFrames, _runFrameRate, true),
            VisualState.JumpStart => GetFrame(_jumpStartFrames, _jumpStartFrameRate, false),
            VisualState.Airborne => GetFrame(_airborneFrames, _airborneFrameRate, true),
            VisualState.Land => GetFrame(_landFrames, _landFrameRate, false),
            VisualState.Crouch => GetFrame(_crouchFrames, _crouchFrameRate, false),
            VisualState.Dash => GetFrame(_dashFrames, _dashFrameRate, true),
            VisualState.Emote => GetFrame(_emoteFrames, _emoteFrameRate, false),
            VisualState.Attack => GetFrame(_attackFrames, _attackFrameRate, false),
            VisualState.Death => GetFrame(_deathFrames, _deathFrameRate, false),
            _ => GetFrame(_idleFrames, _idleFrameRate, true)
        };
    }

    private static bool HasFrames(Sprite[] frames)
    {
        return frames != null && frames.Length > 0;
    }

    private void ResetIdleTimer()
    {
        _idleTimer = 0f;
    }

    private Sprite GetFrame(Sprite[] frames, float frameRate, bool loop)
    {
        if (frames == null || frames.Length == 0)
        {
            return _sourceRenderer != null ? _sourceRenderer.sprite : null;
        }

        if (frames.Length == 1 || frameRate <= 0f)
        {
            return frames[0];
        }

        var index = Mathf.FloorToInt(_stateTimer * frameRate);
        index = loop ? index % frames.Length : Mathf.Min(index, frames.Length - 1);
        return frames[index];
    }

    private bool IsAnimationFinished(Sprite[] frames, float frameRate)
    {
        if (frames == null || frames.Length <= 1 || frameRate <= 0f)
        {
            return _stateTimer > 0.12f;
        }

        return _stateTimer >= frames.Length / frameRate;
    }

    private void UpdateCrouchScale(Sprite currentSprite)
    {
        if (_playerCrouch == null)
        {
            return;
        }

        var shouldScale = _currentState == VisualState.Crouch
            && _crouchFrames != null
            && _crouchFrames.Length > 0
            && currentSprite == _crouchFrames[_crouchFrames.Length - 1];

        _playerCrouch.SetCrouchScaleActive(shouldScale);
    }

    private void ApplyVisualPlacement()
    {
        if (VisualRenderer.sprite == null)
        {
            return;
        }

        var spriteBounds = VisualRenderer.sprite.bounds;
        var spriteSize = spriteBounds.size;
        var visualScale = spriteSize.y > 0f ? _visualHeight / spriteSize.y : 1f;
        var frameScale = GetCurrentFrameScale();
        var visualScaleX = visualScale * frameScale.x;
        var visualScaleY = visualScale * frameScale.y;
        var flipX = _invertFacing ? _facingSign > 0f : _facingSign < 0f;

        VisualRenderer.flipX = flipX;
        _visualTransform.localScale = new Vector3(visualScaleX, visualScaleY, visualScale);
        _visualTransform.localRotation = Quaternion.identity;
        _visualTransform.localPosition = new Vector3(
            -spriteBounds.center.x * visualScaleX,
            _visualBottomOffset - spriteBounds.min.y * visualScaleY,
            0f
        );
    }

    private Vector2 GetCurrentFrameScale()
    {
        if (_currentState == VisualState.Crouch && _playerCrouch != null && _playerCrouch.IsCrouchScaleActive)
        {
            var crouchScale = _playerCrouch.CrouchHeightScale;
            return new Vector2(crouchScale * _crouchFinalFrameWidthMultiplier, crouchScale);
        }

        if (_currentState != VisualState.Death || _deathFrames == null)
        {
            return Vector2.one;
        }

        if (_deathFrames.Length > 3 && VisualRenderer.sprite == _deathFrames[3])
        {
            return Vector2.one * 0.5f;
        }

        if (_deathFrames.Length > 2 && VisualRenderer.sprite == _deathFrames[2])
        {
            return Vector2.one * 0.75f;
        }

        return Vector2.one;
    }

    private void HandleCrouch(bool isCrouching)
    {
        if (_isDead)
        {
            return;
        }

        if (isCrouching && _playerJump != null && !_playerJump.IsGrounded)
        {
            _isCrouching = false;
            return;
        }

        _isCrouching = isCrouching;
    }

    private void HandleJump()
    {
        if (_isDead)
        {
            return;
        }

        _isCrouching = false;
        BeginJumpAnimation();
    }

    private void BeginJumpAnimation()
    {
        if (_playerJump != null && !_playerJump.IsGrounded)
        {
            return;
        }

        _jumpStarted = true;
        _currentState = VisualState.JumpStart;
        _stateTimer = 0f;
        ResetIdleTimer();
    }

    private void HandleMeleeAttack()
    {
        if (_isDead)
        {
            return;
        }

        if (_playerMeleeAttack != null && !_playerMeleeAttack.CanAttack)
        {
            return;
        }

        if (_playerMeleeAttack != null)
        {
            ApplyFacingFromDirection(_playerMeleeAttack.AimDirection);
        }

        BeginAttackAnimation();
    }

    private void BeginAttackAnimation()
    {
        _currentState = VisualState.Attack;
        _stateTimer = 0f;
    }

    public void PlayDeathAnimation()
    {
        if (_isDead)
        {
            return;
        }

        _isDead = true;
        _isCrouching = false;
        _currentState = VisualState.Death;
        _stateTimer = 0f;
        ResetIdleTimer();

        if (_playerCrouch != null)
        {
            _playerCrouch.SetCrouchScaleActive(false);
        }
    }

    private void ApplyFacingFromDirection(Vector2 direction)
    {
        if (Mathf.Abs(direction.x) <= 0.01f)
        {
            return;
        }

        _facingSign = Mathf.Sign(direction.x);
    }

    private void OnDestroy()
    {
        if (_input == null)
        {
            return;
        }

        _input.OnCrouchEvent -= HandleCrouch;
        _input.OnJumpEvent -= HandleJump;
        _input.OnAttackEvent -= HandleMeleeAttack;
    }
}
