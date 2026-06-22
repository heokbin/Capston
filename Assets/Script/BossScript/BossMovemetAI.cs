using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 보스 이동 AI. _decisionInterval마다 Q-learning + 플레이어 프로필 바이어스로 이동 행동을 선택한다.
/// 행동: MoveToward, Hold, MoveAway, KeepMiddleRange, BaitApproach.
/// BossAI가 공격 중이거나 후딜일 때는 TickMovement가 호출되지 않는다.
/// </summary>
public class BossMovemetAI : MonoBehaviour
{
    [SerializeField] private BossControllerAI _controllerAI;
    [SerializeField] private Enemy _enemy;
    [SerializeField] private PlayerJump _playerJump;
    [SerializeField] private PlayerEnemyCollision _playerHealth;

    // _decisionInterval: 값을 줄이면 → 이동 방향을 더 자주 바꿈(잦은 움직임).
    // 값을 늘리면 → 한 행동을 더 오래 유지(둔한 움직임).
    [SerializeField] private float _decisionInterval = 1f;
    // _closeDistance / _farDistance: BossAttackAI와 맞추면 → 공격·이동 거리 판정이 일관됨.
    [SerializeField] private float _closeDistance = 3f;
    [SerializeField] private float _farDistance = 8f;
    // _middleRangeMin/Max: KeepMiddleRange 행동이 "적정 거리"로 판단하는 구간.
    // 구간을 넓히면 → 보스가 중거리에 머무르기 쉬워짐.
    [SerializeField] private float _middleRangeMin = 3.5f;
    [SerializeField] private float _middleRangeMax = 6.5f;

    [Header("Q Learning")]
    // _learningRate: 값을 올리면 → 한 라운드 안에서 Q값이 빠르게 갱신(급격한 습관 변화).
    // _discount: 값을 올리면 → 미래 보상을 더 중시(장기 포지셔닝 학습).
    [SerializeField] private float _learningRate = 0.35f;
    [SerializeField] private float _discount = 0.75f;
    [SerializeField] private float _explorationRateRound1 = 0.48f;
    [SerializeField] private float _explorationRateRound5 = 0.12f;
    [SerializeField] private float _actionTemperatureRound1 = 0.62f;
    [SerializeField] private float _actionTemperatureRound5 = 0.22f;
    [SerializeField] private float _repeatActionPenalty = 0.12f;
    [SerializeField] private float _profileBiasStrength = 0.35f;
    [SerializeField] private float _idleStreakBoost = 0.24f;
    [SerializeField] private int _idleStreakThreshold = 2;
    [SerializeField] private float _middleRangeReward = 0.5f;
    [SerializeField] private float _closeRangeReward = 0.25f;
    [SerializeField] private float _farRangePenalty = -0.15f;
    [SerializeField] private float _lowHealthDistanceReward = 0.35f;
    [SerializeField] private float _approachPriorityBoost = 0.05f;
    [SerializeField] private float _closeApproachPenalty = 0.15f;

    private readonly Dictionary<string, float> _roundQTable = new Dictionary<string, float>();

    private BossMoveLearningAction _currentAction = BossMoveLearningAction.Hold;
    private BossMoveLearningState _previousState;
    private BossMoveLearningAction _previousAction;
    private float _nextDecisionTime;
    private float _lockedMoveDirection;
    private bool _hasPreviousDecision;
    private int _idleDecisionStreak;

    public Dictionary<string, float> ExportRoundQTable()
    {
        return new Dictionary<string, float>(_roundQTable);
    }

    // BossRoundManager가 라운드 종료 시 호출. 마지막 Q 갱신 후 _roundQTable을 BossLearningMemory로 넘김.
    public void CompleteLearningEpisode(Transform target)
    {
        if (!_hasPreviousDecision || target == null)
        {
            BossLearningMemory.ConsumeMovementReward();
            return;
        }

        var state = GetLearningState(target);
        UpdatePreviousDecision(state, target);
        _hasPreviousDecision = false;
    }

    private void Awake()
    {
        if (_controllerAI == null)
        {
            _controllerAI = GetComponent<BossControllerAI>();
        }

        if (_enemy == null)
        {
            _enemy = GetComponent<Enemy>();
        }
    }

    public void TickMovement(Transform target)
    {
        if (_controllerAI == null || target == null)
        {
            return;
        }

        if (Time.time >= _nextDecisionTime)
        {
            RefreshPlayerReferences(target);
            var state = GetLearningState(target);
            UpdatePreviousDecision(state, target);
            _currentAction = PickMovementAction(state, target);
            _lockedMoveDirection = GetMoveDirectionForAction(_currentAction, target);
            if (Mathf.Abs(_lockedMoveDirection) <= 0.01f)
            {
                _idleDecisionStreak++;
            }
            else
            {
                _idleDecisionStreak = 0;
            }
            _nextDecisionTime = Time.time + Mathf.Max(0.01f, _decisionInterval);
            _previousState = state;
            _previousAction = _currentAction;
            _hasPreviousDecision = true;
        }

        ApplyMovement(target);
    }

    public void StopMovement()
    {
        _controllerAI?.Stop();
    }

    private void RefreshPlayerReferences(Transform target)
    {
        if (target == null)
        {
            return;
        }

        if (_playerJump == null)
        {
            _playerJump = target.GetComponent<PlayerJump>();
        }

        if (_playerHealth == null)
        {
            _playerHealth = target.GetComponent<PlayerEnemyCollision>();
        }
    }

    private void UpdatePreviousDecision(BossMoveLearningState nextState, Transform target)
    {
        if (!_hasPreviousDecision)
        {
            BossLearningMemory.ConsumeMovementReward();
            return;
        }

        var reward = BossLearningMemory.ConsumeMovementReward()
            + EvaluateActionReward(_previousAction, target);
        var oldQ = GetQ(_previousState, _previousAction);
        var bestNextQ = GetBestQ(nextState);
        var updatedQ = oldQ + Mathf.Clamp01(_learningRate) * (reward + Mathf.Clamp01(_discount) * bestNextQ - oldQ);
        SetQ(_previousState, _previousAction, updatedQ);
    }

    // GetExplorationRate() 미만 확률이면 → 무작위 행동(탐색). 그 외 → Q값이 가장 높은 행동(활용).
    private BossMoveLearningAction PickMovementAction(BossMoveLearningState state, Transform target)
    {
        if (Random.value < GetExplorationRate())
        {
            return PickRandomAction();
        }

        return PickSoftmaxAction(state, target);
    }

    private BossMoveLearningAction PickSoftmaxAction(BossMoveLearningState state, Transform target)
    {
        var actions = GetActions();
        var temperature = GetActionTemperature();
        var maxScore = float.NegativeInfinity;
        var weights = new float[actions.Length];

        for (int i = 0; i < actions.Length; i++)
        {
            maxScore = Mathf.Max(maxScore, GetSelectionScore(state, actions[i], target));
        }

        var sum = 0f;
        for (int i = 0; i < actions.Length; i++)
        {
            weights[i] = Mathf.Exp((GetSelectionScore(state, actions[i], target) - maxScore) / Mathf.Max(0.05f, temperature));
            sum += weights[i];
        }

        if (sum <= 0f)
        {
            return PickRandomAction();
        }

        var roll = Random.value * sum;
        for (int i = 0; i < actions.Length; i++)
        {
            roll -= weights[i];
            if (roll <= 0f)
            {
                return actions[i];
            }
        }

        return actions[actions.Length - 1];
    }

    private float GetSelectionScore(BossMoveLearningState state, BossMoveLearningAction action, Transform target)
    {
        var score = GetQ(state, action) + GetProfileMovementBias(state, action);
        if (_hasPreviousDecision && action == _previousAction && _previousAction != BossMoveLearningAction.Hold)
        {
            score -= _repeatActionPenalty;
        }

        if (target == null)
        {
            return score;
        }

        var distance = Mathf.Abs(target.position.x - transform.position.x);
        score += GetEngagementSelectionBoost(action, target, distance);

        if (_idleDecisionStreak >= _idleStreakThreshold
            && Mathf.Abs(GetMoveDirectionForAction(action, target)) > 0.01f)
        {
            score += _idleStreakBoost;
        }

        if (action == BossMoveLearningAction.MoveToward)
        {
            score += _approachPriorityBoost;
            if (distance <= _closeDistance)
            {
                score -= _closeApproachPenalty;
            }
        }

        return score;
    }

    // 거리별로 선호 행동을 나눈다. 원거리는 접근·중거리 유지, 근거리는 대기·후퇴 비중을 올린다.
    private float GetEngagementSelectionBoost(
        BossMoveLearningAction action,
        Transform target,
        float distance)
    {
        var boost = 0f;

        if (distance > _middleRangeMax)
        {
            if (action == BossMoveLearningAction.KeepMiddleRange)
            {
                boost += 0.18f;
            }
            else if (action == BossMoveLearningAction.MoveToward)
            {
                boost += 0.14f;
            }
            else if (action == BossMoveLearningAction.BaitApproach)
            {
                boost += 0.12f;
            }
            else if (action == BossMoveLearningAction.Hold || action == BossMoveLearningAction.MoveAway)
            {
                boost += 0.10f;
            }
        }
        else if (distance < _middleRangeMin)
        {
            if (action == BossMoveLearningAction.Hold)
            {
                boost += 0.14f;
            }
            else if (action == BossMoveLearningAction.MoveAway)
            {
                boost += 0.12f;
            }
            else if (action == BossMoveLearningAction.KeepMiddleRange)
            {
                boost += 0.12f;
            }
            else if (action == BossMoveLearningAction.MoveToward)
            {
                boost += 0.08f;
            }
        }
        else
        {
            if (action == BossMoveLearningAction.KeepMiddleRange)
            {
                boost += 0.18f;
            }
            else if (action == BossMoveLearningAction.Hold || action == BossMoveLearningAction.MoveAway)
            {
                boost += 0.12f;
            }
            else if (action == BossMoveLearningAction.MoveToward)
            {
                boost += 0.06f;
            }
        }

        return boost;
    }

    private BossMoveLearningAction PickRandomAction()
    {
        var actions = GetActions();
        return actions[Random.Range(0, actions.Length)];
    }

    // 행동별 실제 이동 방향(-1, 0, 1). KeepMiddleRange는 _middleRangeMin/Max 기준으로 접근·후퇴·정지.
    private float GetMoveDirectionForAction(BossMoveLearningAction action, Transform target)
    {
        if (target == null)
        {
            return 0f;
        }

        var deltaX = target.position.x - transform.position.x;
        var directionToPlayer = Mathf.Sign(deltaX);
        var distance = Mathf.Abs(deltaX);
        if (Mathf.Abs(deltaX) <= 0.01f)
        {
            directionToPlayer = Mathf.Abs(_lockedMoveDirection) > 0.01f ? _lockedMoveDirection : 1f;
        }

        switch (action)
        {
            case BossMoveLearningAction.MoveToward:
                return directionToPlayer;
            case BossMoveLearningAction.MoveAway:
                return -directionToPlayer;
            case BossMoveLearningAction.KeepMiddleRange:
                if (distance < _middleRangeMin)
                {
                    return directionToPlayer;
                }

                return distance > _middleRangeMax ? directionToPlayer : 0f;
            case BossMoveLearningAction.BaitApproach:
                if (distance <= _closeDistance)
                {
                    return -directionToPlayer;
                }

                return directionToPlayer;
            default:
                return 0f;
        }
    }

    private void ApplyMovement(Transform target)
    {
        var direction = _currentAction == BossMoveLearningAction.Hold
            ? 0f
            : GetMoveDirectionForAction(_currentAction, target);

        if (Mathf.Abs(direction) <= 0.01f)
        {
            _controllerAI.Stop();
            return;
        }

        _controllerAI.MoveHorizontal(direction);
    }

    private BossMoveLearningState GetLearningState(Transform target)
    {
        if (_enemy != null && _enemy.HealthRatio <= 0.35f)
        {
            return BossMoveLearningState.BossLowHealth;
        }

        if (_playerHealth != null && _playerHealth.MaxHp > 0 && _playerHealth.CurrentHp / (float)_playerHealth.MaxHp <= 0.35f)
        {
            return BossMoveLearningState.PlayerLowHealth;
        }

        var distance = Mathf.Abs(target.position.x - transform.position.x);
        var airborne = _playerJump != null && !_playerJump.IsGrounded;

        if (distance <= _closeDistance)
        {
            return airborne ? BossMoveLearningState.CloseAir : BossMoveLearningState.CloseGround;
        }

        if (distance >= _farDistance)
        {
            return airborne ? BossMoveLearningState.FarAir : BossMoveLearningState.FarGround;
        }

        return airborne ? BossMoveLearningState.MiddleAir : BossMoveLearningState.MiddleGround;
    }

    private float EvaluateActionReward(BossMoveLearningAction action, Transform target)
    {
        if (target == null)
        {
            return 0f;
        }

        var distance = Mathf.Abs(target.position.x - transform.position.x);
        var reward = EvaluatePositionReward(target) * 0.45f;

        switch (action)
        {
            case BossMoveLearningAction.MoveToward:
                if (distance <= _closeDistance)
                {
                    reward += 0.05f;
                }
                else if (distance > _middleRangeMax)
                {
                    reward += 0.18f;
                }
                else
                {
                    reward += 0.06f;
                }

                break;
            case BossMoveLearningAction.MoveAway:
                if (distance <= _closeDistance)
                {
                    reward += 0.14f;
                }
                else if (distance < _middleRangeMin)
                {
                    reward += 0.10f;
                }
                else if (distance >= _farDistance)
                {
                    reward -= 0.08f;
                }

                break;
            case BossMoveLearningAction.KeepMiddleRange:
                if (distance >= _middleRangeMin && distance <= _middleRangeMax)
                {
                    reward += 0.25f;
                }
                else
                {
                    reward += 0.14f;
                }

                break;
            case BossMoveLearningAction.Hold:
                if (distance <= _closeDistance)
                {
                    reward += 0.12f;
                }
                else if (distance >= _middleRangeMin && distance <= _middleRangeMax)
                {
                    reward += 0.15f;
                }
                else if (distance >= _farDistance)
                {
                    reward -= 0.03f;
                }

                break;
            case BossMoveLearningAction.BaitApproach:
                if (distance <= _closeDistance)
                {
                    reward += 0.10f;
                }
                else if (distance >= _middleRangeMin && distance <= _middleRangeMax)
                {
                    reward += 0.12f;
                }
                else if (distance >= _farDistance)
                {
                    reward += 0.14f;
                }

                break;
        }

        return reward;
    }

    private float EvaluatePositionReward(Transform target)
    {
        if (target == null)
        {
            return 0f;
        }

        var distance = Mathf.Abs(target.position.x - transform.position.x);
        var reward = 0f;

        if (distance >= _middleRangeMin && distance <= _middleRangeMax)
        {
            reward += _middleRangeReward;
        }
        else if (distance <= _closeDistance)
        {
            reward += _closeRangeReward;
        }
        else if (distance >= _farDistance)
        {
            reward += _farRangePenalty;
        }

        if (_enemy != null && _enemy.HealthRatio <= 0.35f && distance >= _middleRangeMin * 0.75f)
        {
            reward += _lowHealthDistanceReward * 0.35f;
        }

        return reward;
    }

    private float GetQ(BossMoveLearningState state, BossMoveLearningAction action)
    {
        var key = BossLearningMemory.GetQKey(state, action);
        if (_roundQTable.TryGetValue(key, out var value))
        {
            return value;
        }

        return BossLearningMemory.GetLearnedQ(state, action);
    }

    private float GetEffectiveQ(BossMoveLearningState state, BossMoveLearningAction action)
    {
        return GetQ(state, action);
    }

    // 1라운드부터 누적·실시간 프로필 기반으로 Q값에 바이어스를 더함.
    private float GetProfileMovementBias(BossMoveLearningState state, BossMoveLearningAction action)
    {
        var profile = BossLearningMemory.GetBlendedLearningProfile(BossLearningMemory.DefaultLearnedProfileWeight);
        var counterStrength = BossLearningMemory.GetCounterStrength() * _profileBiasStrength;
        var styleAxes = profile.GetStyleAxes();
        var bias = 0f;

        var closeThreat = profile.CloseMeleeRate;
        var farThreat = profile.FarShootRate;
        var evasiveThreat = profile.DashAfterHitRate * 0.65f + profile.JumpAfterHitRate * 0.35f;

        if (farThreat > 0.08f)
        {
            if (action == BossMoveLearningAction.KeepMiddleRange)
            {
                bias += farThreat * 0.35f;
            }
            else if (action == BossMoveLearningAction.MoveToward)
            {
                bias += farThreat * 0.25f;
            }
            else if (action == BossMoveLearningAction.BaitApproach)
            {
                bias += farThreat * 0.15f;
            }
            else if (action == BossMoveLearningAction.Hold)
            {
                bias += farThreat * 0.12f;
            }
        }

        if (closeThreat > 0.08f)
        {
            if (action == BossMoveLearningAction.KeepMiddleRange)
            {
                bias += closeThreat * 0.30f;
            }
            else if (action == BossMoveLearningAction.MoveToward)
            {
                bias += closeThreat * 0.35f;
            }
            else if (action == BossMoveLearningAction.Hold)
            {
                bias += closeThreat * 0.18f;
            }
            else if (action == BossMoveLearningAction.MoveAway)
            {
                bias += closeThreat * 0.16f;
            }
        }

        if (profile.AirAttackSuccessRate > 0.08f)
        {
            if (action == BossMoveLearningAction.Hold)
            {
                bias += profile.AirAttackSuccessRate * 0.22f;
            }
            else if (action == BossMoveLearningAction.KeepMiddleRange)
            {
                bias += profile.AirAttackSuccessRate * 0.15f;
            }
            else if (action == BossMoveLearningAction.MoveToward)
            {
                bias += profile.AirAttackSuccessRate * 0.20f;
            }
        }

        if (evasiveThreat > 0.1f)
        {
            if (action == BossMoveLearningAction.Hold)
            {
                bias += evasiveThreat * 0.40f;
            }
            else if (action == BossMoveLearningAction.MoveAway)
            {
                bias += evasiveThreat * 0.30f;
            }
        }

        if (profile.MeleeAfterHitRate > 0.1f)
        {
            if (action == BossMoveLearningAction.MoveToward)
            {
                bias += profile.MeleeAfterHitRate * 0.25f;
            }
            else if (action == BossMoveLearningAction.Hold)
            {
                bias += profile.MeleeAfterHitRate * 0.22f;
            }
            else if (action == BossMoveLearningAction.MoveAway)
            {
                bias += profile.MeleeAfterHitRate * 0.18f;
            }
        }

        if (styleAxes.x > 0.12f)
        {
            if (action == BossMoveLearningAction.KeepMiddleRange)
            {
                bias += styleAxes.x * 0.22f;
            }
            else if (action == BossMoveLearningAction.BaitApproach)
            {
                bias += styleAxes.x * 0.15f;
            }
        }

        if (styleAxes.x < -0.12f && action == BossMoveLearningAction.Hold)
        {
            bias += Mathf.Abs(styleAxes.x) * 0.2f;
        }

        if (styleAxes.y > 0.12f)
        {
            if (action == BossMoveLearningAction.KeepMiddleRange)
            {
                bias += styleAxes.y * 0.18f;
            }
            else if (action == BossMoveLearningAction.Hold)
            {
                bias += styleAxes.y * 0.14f;
            }
        }

        if (state == BossMoveLearningState.BossLowHealth)
        {
            if (action == BossMoveLearningAction.Hold || action == BossMoveLearningAction.MoveAway)
            {
                bias += 0.14f;
            }
            else if (action == BossMoveLearningAction.MoveToward)
            {
                bias += 0.06f;
            }
        }

        return bias * counterStrength;
    }

    private void SetQ(BossMoveLearningState state, BossMoveLearningAction action, float value)
    {
        _roundQTable[BossLearningMemory.GetQKey(state, action)] = value;
    }

    private float GetBestQ(BossMoveLearningState state)
    {
        var actions = GetActions();
        var best = float.NegativeInfinity;
        for (int i = 0; i < actions.Length; i++)
        {
            best = Mathf.Max(best, GetQ(state, actions[i]));
        }

        return best;
    }

    private float GetExplorationRate()
    {
        var roundProgress = BossLearningMemory.MaxRounds <= 1
            ? 1f
            : (BossLearningMemory.CurrentRound - 1f) / (BossLearningMemory.MaxRounds - 1f);
        return Mathf.Lerp(_explorationRateRound1, _explorationRateRound5, Mathf.Clamp01(roundProgress));
    }

    private float GetActionTemperature()
    {
        var roundProgress = BossLearningMemory.MaxRounds <= 1
            ? 1f
            : (BossLearningMemory.CurrentRound - 1f) / (BossLearningMemory.MaxRounds - 1f);
        return Mathf.Lerp(_actionTemperatureRound1, _actionTemperatureRound5, Mathf.Clamp01(roundProgress));
    }

    private static BossMoveLearningAction[] GetActions()
    {
        return new[]
        {
            BossMoveLearningAction.Hold,
            BossMoveLearningAction.KeepMiddleRange,
            BossMoveLearningAction.BaitApproach,
            BossMoveLearningAction.MoveAway,
            BossMoveLearningAction.MoveToward
        };
    }
}
