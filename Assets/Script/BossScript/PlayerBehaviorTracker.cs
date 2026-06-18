using UnityEngine;

public class PlayerBehaviorTracker : MonoBehaviour
{
    private const float HitReactionWindow = 1.5f;
    private const float AttackHitWindow = 1.8f;

    [SerializeField] private Transform _boss;
    [SerializeField] private float _closeDistance = 3f;
    [SerializeField] private float _farDistance = 8f;

    private InputController _input;
    private PlayerJump _playerJump;
    private float _lastPlayerHitTime = -999f;
    private float _lastMeleeTime = -999f;
    private float _lastShootTime = -999f;
    private bool _lastMeleeWasAirborne;
    private bool _lastShootWasAirborne;

    private int _closeActions;
    private int _middleActions;
    private int _farActions;
    private int _closeMeleeActions;
    private int _farShootActions;
    private int _airAttackAttempts;
    private int _airAttackHits;
    private int _hitReactions;
    private int _dashAfterHit;
    private int _jumpAfterHit;
    private int _crouchActions;
    private int _totalActions;
    private float _aggressiveScore;
    private float _defensiveScore;
    private float _groundScore;
    private float _aerialScore;

    public static PlayerBehaviorTracker Active { get; private set; }

    public PlayerBehaviorProfile CurrentRoundProfile => BuildProfile();

    private void Awake()
    {
        Active = this;
        _input = GetComponent<InputController>();
        _playerJump = GetComponent<PlayerJump>();
        SubscribeInput();
    }

    private void OnDestroy()
    {
        UnsubscribeInput();
        if (Active == this)
        {
            Active = null;
        }
    }

    public void SetBoss(Transform boss)
    {
        _boss = boss;
    }

    public void RecordPlayerDamaged()
    {
        _lastPlayerHitTime = Time.time;
    }

    public void RecordEnemyDamaged(int damage)
    {
        var meleeAge = Time.time - _lastMeleeTime;
        var shootAge = Time.time - _lastShootTime;

        if (meleeAge <= AttackHitWindow && meleeAge <= shootAge)
        {
            if (_lastMeleeWasAirborne)
            {
                _airAttackHits++;
            }

            _aggressiveScore += 1.5f * Mathf.Max(1, damage);
            return;
        }

        if (shootAge <= AttackHitWindow)
        {
            if (_lastShootWasAirborne)
            {
                _airAttackHits++;
            }

            _aggressiveScore += 1f * Mathf.Max(1, damage);
        }
    }

    private void SubscribeInput()
    {
        if (_input == null)
        {
            return;
        }

        _input.OnDashEvent += HandleDash;
        _input.OnShootEvent += HandleShoot;
        _input.OnAttackEvent += HandleMelee;
        _input.OnJumpEvent += HandleJump;
        _input.OnCrouchEvent += HandleCrouch;
    }

    private void UnsubscribeInput()
    {
        if (_input == null)
        {
            return;
        }

        _input.OnDashEvent -= HandleDash;
        _input.OnShootEvent -= HandleShoot;
        _input.OnAttackEvent -= HandleMelee;
        _input.OnJumpEvent -= HandleJump;
        _input.OnCrouchEvent -= HandleCrouch;
    }

    private void HandleDash()
    {
        RecordAction(BossLearningPlayerAction.Dash);
        _defensiveScore += 1f;

        if (IsInsideHitReactionWindow())
        {
            _hitReactions++;
            _dashAfterHit++;
            _defensiveScore += 2f;
        }
    }

    private void HandleShoot()
    {
        RecordAction(BossLearningPlayerAction.Shoot);
        _lastShootTime = Time.time;
        _lastShootWasAirborne = IsAirborne();
        _aggressiveScore += 1f;

        if (_lastShootWasAirborne)
        {
            _airAttackAttempts++;
        }
    }

    private void HandleMelee()
    {
        RecordAction(BossLearningPlayerAction.Melee);
        _lastMeleeTime = Time.time;
        _lastMeleeWasAirborne = IsAirborne();
        _aggressiveScore += 1.25f;

        if (_lastMeleeWasAirborne)
        {
            _airAttackAttempts++;
        }
    }

    private void HandleJump()
    {
        RecordAction(BossLearningPlayerAction.Jump);
        _aerialScore += 1f;

        if (IsInsideHitReactionWindow())
        {
            _hitReactions++;
            _jumpAfterHit++;
            _defensiveScore += 1.5f;
        }
    }

    private void HandleCrouch(bool isCrouching)
    {
        if (!isCrouching)
        {
            return;
        }

        RecordAction(BossLearningPlayerAction.Crouch);
        _crouchActions++;
        _defensiveScore += 0.75f;
        _groundScore += 0.5f;
    }

    private void RecordAction(BossLearningPlayerAction action)
    {
        var zone = GetDistanceZone();
        switch (zone)
        {
            case BossLearningDistanceZone.Close:
                _closeActions++;
                if (action == BossLearningPlayerAction.Melee)
                {
                    _closeMeleeActions++;
                }
                break;
            case BossLearningDistanceZone.Middle:
                _middleActions++;
                break;
            case BossLearningDistanceZone.Far:
                _farActions++;
                if (action == BossLearningPlayerAction.Shoot)
                {
                    _farShootActions++;
                }
                break;
        }

        if (action == BossLearningPlayerAction.Jump || IsAirborne())
        {
            _aerialScore += 0.5f;
        }
        else
        {
            _groundScore += 0.5f;
        }

        _totalActions++;
    }

    private PlayerBehaviorProfile BuildProfile()
    {
        var profile = new PlayerBehaviorProfile
        {
            CloseMeleeRate = SafeRatio(_closeMeleeActions, _closeActions),
            FarShootRate = SafeRatio(_farShootActions, _farActions),
            AirAttackSuccessRate = SafeRatio(_airAttackHits, _airAttackAttempts),
            DashAfterHitRate = SafeRatio(_dashAfterHit, _hitReactions),
            JumpAfterHitRate = SafeRatio(_jumpAfterHit, _hitReactions),
            CrouchRate = SafeRatio(_crouchActions, _totalActions),
            AggressiveScore = _aggressiveScore,
            DefensiveScore = _defensiveScore,
            GroundScore = _groundScore,
            AerialScore = _aerialScore
        };

        return profile;
    }

    private BossLearningDistanceZone GetDistanceZone()
    {
        if (_boss == null)
        {
            return BossLearningDistanceZone.Middle;
        }

        var distance = Mathf.Abs(_boss.position.x - transform.position.x);
        if (distance <= _closeDistance)
        {
            return BossLearningDistanceZone.Close;
        }

        return distance >= _farDistance ? BossLearningDistanceZone.Far : BossLearningDistanceZone.Middle;
    }

    private bool IsInsideHitReactionWindow()
    {
        return Time.time - _lastPlayerHitTime <= HitReactionWindow;
    }

    private bool IsAirborne()
    {
        return _playerJump != null && !_playerJump.IsGrounded;
    }

    private static float SafeRatio(int value, int total)
    {
        return total <= 0 ? 0f : value / (float)total;
    }
}
