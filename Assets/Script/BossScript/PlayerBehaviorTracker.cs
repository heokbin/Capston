using UnityEngine;

/// <summary>
/// 플레이어의 실제 행동(쿨다운·조건 통과 후)과 피격·명중을 수집해 PlayerBehaviorProfile로 변환.
/// 공격성(AggressiveScore)은 보스 피격 시에만 증가한다.
/// BossAttackAI(공격 카운터), BossMovemetAI(이동 바이어스), BossRoundManager(라운드 저장)가 사용.
/// Player 오브젝트에 부착. BossRoundManager가 SetBoss로 보스 Transform을 연결한다.
/// </summary>
public class PlayerBehaviorTracker : MonoBehaviour
{
    // HitReactionWindow: 피격 후 이 시간 안의 행동 → "피격 후 반응"(대시/점프/근접)으로 기록.
    private const float HitReactionWindow = 1.5f;

    // AttackHitWindow: 공격 실행 후 이 시간 안의 보스 피격 → 해당 공격 명중으로 기록.
    private const float AttackHitWindow = 1.8f;

    [SerializeField] private Transform _boss;

    // _closeDistance / _farDistance: BossAttackAI·BossMovemetAI와 맞추면 → 거리 구간 판정 일관.
    [SerializeField] private float _closeDistance = 3f;

    [SerializeField] private float _farDistance = 8f;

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

    private int _meleeAttempts;

    private int _meleeHits;

    private int _shootAttempts;

    private int _shootHits;

    private int _bossMeleeHitCount;

    private int _bossBulletHitCount;

    private int _airAttackAttempts;

    private int _airAttackHits;

    private int _hitReactions;

    private int _dashAfterHit;

    private int _jumpAfterHit;

    private int _meleeAfterHit;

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
        _playerJump = GetComponent<PlayerJump>();
    }

    private void OnDestroy()
    {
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
        var damageWeight = Mathf.Max(1, damage);
        _aggressiveScore += 1.25f * damageWeight;

        var meleeAge = Time.time - _lastMeleeTime;
        var shootAge = Time.time - _lastShootTime;

        if (meleeAge <= AttackHitWindow && meleeAge <= shootAge)
        {
            _meleeHits++;

            if (_lastMeleeWasAirborne)
            {
                _airAttackHits++;
            }

            return;
        }

        if (shootAge <= AttackHitWindow)
        {
            _shootHits++;

            if (_lastShootWasAirborne)
            {
                _airAttackHits++;
            }
        }
    }

    public void RecordBossMeleeHit()
    {
        _bossMeleeHitCount++;
    }

    public void RecordBossBulletHit()
    {
        _bossBulletHitCount++;
    }

    public void RecordMeleePerformed()
    {
        RecordAction(BossLearningPlayerAction.Melee);
        _lastMeleeTime = Time.time;
        _lastMeleeWasAirborne = IsAirborne();
        _meleeAttempts++;

        if (_lastMeleeWasAirborne)
        {
            _airAttackAttempts++;
        }

        if (IsInsideHitReactionWindow())
        {
            _hitReactions++;
            _meleeAfterHit++;
        }
    }

    public void RecordShootPerformed()
    {
        RecordAction(BossLearningPlayerAction.Shoot);
        _lastShootTime = Time.time;
        _lastShootWasAirborne = IsAirborne();
        _shootAttempts++;

        if (_lastShootWasAirborne)
        {
            _airAttackAttempts++;
        }
    }

    public void RecordDashPerformed()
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

    public void RecordJumpPerformed()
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

    public void RecordCrouchPerformed()
    {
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
            _groundScore += 1f;
        }

        _totalActions++;
    }

    private PlayerBehaviorProfile BuildProfile()
    {
        var profile = new PlayerBehaviorProfile
        {
            BossMeleeHitCount = _bossMeleeHitCount,
            BossBulletHitCount = _bossBulletHitCount,
            MeleeSuccessRate = SafeRatio(_meleeHits, _meleeAttempts),
            ShootSuccessRate = SafeRatio(_shootHits, _shootAttempts),
            AirAttackSuccessRate = SafeRatio(_airAttackHits, _airAttackAttempts),
            DashAfterHitRate = SafeRatio(_dashAfterHit, _hitReactions),
            JumpAfterHitRate = SafeRatio(_jumpAfterHit, _hitReactions),
            MeleeAfterHitRate = SafeRatio(_meleeAfterHit, _hitReactions),
            CrouchRate = SafeRatio(_crouchActions, _totalActions),
            AggressiveScore = _aggressiveScore,
            DefensiveScore = _defensiveScore,
            GroundScore = _groundScore,
            AerialScore = _aerialScore
        };

        profile.ApplyRangeRatesFromHitCounts();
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
