using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 1초마다 강화학습식 Q 점수에 따라 보스 이동 행동을 선택하는 클래스
/// </summary>
public class BossMovemetAI : MonoBehaviour
{
    [SerializeField] private BossControllerAI _controllerAI;
    [SerializeField] private Enemy _enemy;
    [SerializeField] private PlayerJump _playerJump;
    [SerializeField] private PlayerEnemyCollision _playerHealth;
    [SerializeField] private float _decisionInterval = 1f;
    [SerializeField] private float _closeDistance = 3f;
    [SerializeField] private float _farDistance = 8f;
    [SerializeField] private float _middleRangeMin = 3.5f;
    [SerializeField] private float _middleRangeMax = 6.5f;

    [Header("Q Learning")]
    [SerializeField] private float _learningRate = 0.22f;
    [SerializeField] private float _discount = 0.75f;
    [SerializeField] private float _explorationRateRound1 = 0.28f;
    [SerializeField] private float _explorationRateRound5 = 0.07f;
    [SerializeField] private float _middleRangeReward = 0.35f;
    [SerializeField] private float _dangerRangePenalty = -0.2f;
    [SerializeField] private float _lowHealthDistanceReward = 0.25f;

    private readonly Dictionary<string, float> _roundQTable = new Dictionary<string, float>();

    private BossMoveLearningAction _currentAction = BossMoveLearningAction.Hold;
    private BossMoveLearningState _previousState;
    private BossMoveLearningAction _previousAction;
    private float _nextDecisionTime;
    private float _lockedMoveDirection;
    private bool _hasPreviousDecision;

    public Dictionary<string, float> ExportRoundQTable()
    {
        return new Dictionary<string, float>(_roundQTable);
    }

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
            _currentAction = PickMovementAction(state);
            _lockedMoveDirection = GetMoveDirectionForAction(_currentAction, target);
            _nextDecisionTime = Time.time + Mathf.Max(0.01f, _decisionInterval);
            _previousState = state;
            _previousAction = _currentAction;
            _hasPreviousDecision = true;
        }

        ApplyMovement();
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

        var reward = BossLearningMemory.ConsumeMovementReward() + EvaluatePositionReward(target);
        var oldQ = GetQ(_previousState, _previousAction);
        var bestNextQ = GetBestQ(nextState);
        var updatedQ = oldQ + Mathf.Clamp01(_learningRate) * (reward + Mathf.Clamp01(_discount) * bestNextQ - oldQ);
        SetQ(_previousState, _previousAction, updatedQ);
    }

    private BossMoveLearningAction PickMovementAction(BossMoveLearningState state)
    {
        if (Random.value < GetExplorationRate())
        {
            return PickRandomAction();
        }

        return PickBestAction(state);
    }

    private BossMoveLearningAction PickBestAction(BossMoveLearningState state)
    {
        var actions = GetActions();
        var bestAction = actions[0];
        var bestScore = float.NegativeInfinity;

        for (int i = 0; i < actions.Length; i++)
        {
            var score = GetQ(state, actions[i]);
            if (score > bestScore)
            {
                bestScore = score;
                bestAction = actions[i];
            }
        }

        return bestAction;
    }

    private BossMoveLearningAction PickRandomAction()
    {
        var actions = GetActions();
        return actions[Random.Range(0, actions.Length)];
    }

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
                    return -directionToPlayer;
                }

                return distance > _middleRangeMax ? directionToPlayer : 0f;
            case BossMoveLearningAction.BaitApproach:
                return distance <= _closeDistance ? -directionToPlayer : 0f;
            default:
                return 0f;
        }
    }

    private void ApplyMovement()
    {
        switch (_currentAction)
        {
            case BossMoveLearningAction.MoveToward:
            case BossMoveLearningAction.MoveAway:
            case BossMoveLearningAction.KeepMiddleRange:
            case BossMoveLearningAction.BaitApproach:
                _controllerAI.MoveHorizontal(_lockedMoveDirection);
                break;
            default:
                _controllerAI.Stop();
                break;
        }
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
        else if (distance <= _closeDistance * 0.75f)
        {
            reward += _dangerRangePenalty;
        }

        if (_enemy != null && _enemy.HealthRatio <= 0.35f && distance >= _middleRangeMin)
        {
            reward += _lowHealthDistanceReward;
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

    private static BossMoveLearningAction[] GetActions()
    {
        return new[]
        {
            BossMoveLearningAction.MoveToward,
            BossMoveLearningAction.Hold,
            BossMoveLearningAction.MoveAway,
            BossMoveLearningAction.KeepMiddleRange,
            BossMoveLearningAction.BaitApproach
        };
    }
}
