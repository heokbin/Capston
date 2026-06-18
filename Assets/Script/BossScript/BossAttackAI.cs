using System;
using UnityEngine;

/// <summary>
/// 보스 공격 커맨드의 상황별 가중치와 공격 발동 간격을 관리하는 클래스
/// </summary>
public class BossAttackAI : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform _target;
    [SerializeField] private PlayerJump _playerJump;

    [Header("Attack Timing")]
    [SerializeField] private float _minAttackInterval = 3f;
    [SerializeField] private float _maxAttackInterval = 7f;
    [SerializeField] private float _retryDelayOnFail = 0.25f;

    [Header("Distance")]
    [SerializeField] private float _closeDistance = 3f;
    [SerializeField] private float _farDistance = 8f;
    [SerializeField] private float _airborneDurationForCommand6 = 4f;

    [Header("Commands")]
    [SerializeField] private BossSlingshotDash _command1;
    [SerializeField] private BossJumpSlam _command2;
    [SerializeField] private BossCrouchLaser _command3;
    [SerializeField] private BossRepeatedJumpSlam _command4;
    [SerializeField] private BossMeleeSlash _command5;
    [SerializeField] private BossMeleeSlash _command6;

    [Header("Close Weights")]
    [SerializeField] private float _closeCommand1Weight = 8f;
    [SerializeField] private float _closeCommand2Weight = 1f;
    [SerializeField] private float _closeCommand3Weight = 1f;
    [SerializeField] private float _closeCommand4Weight = 1f;
    [SerializeField] private float _closeCommand5Weight = 8f;
    [SerializeField] private float _closeCommand6Weight = 1f;

    [Header("Middle Weights")]
    [SerializeField] private float _middleCommand1Weight = 2f;
    [SerializeField] private float _middleCommand2Weight = 3f;
    [SerializeField] private float _middleCommand3Weight = 3f;
    [SerializeField] private float _middleCommand4Weight = 8f;
    [SerializeField] private float _middleCommand5Weight = 2f;
    [SerializeField] private float _middleCommand6Weight = 1f;

    [Header("Far Weights")]
    [SerializeField] private float _farCommand1Weight = 1f;
    [SerializeField] private float _farCommand2Weight = 8f;
    [SerializeField] private float _farCommand3Weight = 8f;
    [SerializeField] private float _farCommand4Weight = 2f;
    [SerializeField] private float _farCommand5Weight = 1f;
    [SerializeField] private float _farCommand6Weight = 1f;

    [Header("Airborne Weight")]
    [SerializeField] private float _airborneCommand6WeightBonus = 12f;

    [Header("Learning Counter Weights")]
    [SerializeField] private PlayerBehaviorTracker _behaviorTracker;
    [SerializeField] private float _learnedProfileWeight = 0.65f;
    [SerializeField] private float _closeMeleeCounterBonus = 6f;
    [SerializeField] private float _farShootCounterDashBonus = 5f;
    [SerializeField] private float _farShootCounterLaserBonus = 5f;
    [SerializeField] private float _airAttackCounterBonus = 9f;
    [SerializeField] private float _dashAfterHitCounterBonus = 4f;
    [SerializeField] private float _crouchCounterJumpBonus = 3f;
    [SerializeField] private float _maxLearningBonusPerCommand = 14f;

    private const int CommandCount = 6;

    private readonly float[] _weights = new float[CommandCount];
    private readonly float[] _learningBonuses = new float[CommandCount];
    private readonly bool[] _disabledThisDecision = new bool[CommandCount];
    private float _nextAttackTime;
    private float _airborneStartTime = -1f;
    private bool _wasAttackActive;

    public bool IsAttackActive => IsAnyCommandActive();
    public bool CanStartAttack => !IsAttackActive && Time.time >= _nextAttackTime;

    private void Awake()
    {
        AutoAssignReferences();
        ScheduleNextAttack(Time.time);
    }

    private void Update()
    {
        RefreshTargetIfNeeded();
        UpdateAirborneTimer();
        UpdateAttackEndSchedule();
    }

    public bool TryStartAttack()
    {
        if (_target == null || !CanStartAttack)
        {
            return false;
        }

        CalculateWeights();
        var started = TryStartWeightedCommand();
        if (!started)
        {
            _nextAttackTime = Time.time + Mathf.Max(0.01f, _retryDelayOnFail);
        }

        return started;
    }

    private void AutoAssignReferences()
    {
        if (_command1 == null)
        {
            _command1 = GetComponent<BossSlingshotDash>();
        }

        if (_command2 == null)
        {
            _command2 = GetComponent<BossJumpSlam>();
        }

        if (_command3 == null)
        {
            _command3 = GetComponent<BossCrouchLaser>();
        }

        if (_command4 == null)
        {
            _command4 = GetComponent<BossRepeatedJumpSlam>();
        }

        if (_command5 == null)
        {
            _command5 = GetMeleeSlashForCommand(KeyCode.Alpha5, KeyCode.Keypad5, 0);
        }

        if (_command6 == null)
        {
            _command6 = GetMeleeSlashForCommand(KeyCode.Alpha6, KeyCode.Keypad6, 1);
        }

        RefreshTargetIfNeeded();
        RefreshBehaviorTrackerIfNeeded();
    }

    private BossMeleeSlash GetMeleeSlashForCommand(KeyCode commandKey, KeyCode alternateKey, int fallbackIndex)
    {
        var meleeSlashes = GetComponents<BossMeleeSlash>();
        for (int i = 0; i < meleeSlashes.Length; i++)
        {
            if (meleeSlashes[i] != null
                && (meleeSlashes[i].UsesCommandKey(commandKey) || meleeSlashes[i].UsesCommandKey(alternateKey)))
            {
                return meleeSlashes[i];
            }
        }

        return meleeSlashes != null && meleeSlashes.Length > fallbackIndex ? meleeSlashes[fallbackIndex] : null;
    }

    private void RefreshTargetIfNeeded()
    {
        if (_target == null)
        {
            var player = GameObject.Find("Player");
            if (player != null)
            {
                _target = player.transform;
            }
        }

        if (_playerJump == null && _target != null)
        {
            _playerJump = _target.GetComponent<PlayerJump>();
        }
    }

    private void RefreshBehaviorTrackerIfNeeded()
    {
        if (_behaviorTracker != null)
        {
            return;
        }

        if (_target != null)
        {
            _behaviorTracker = _target.GetComponent<PlayerBehaviorTracker>();
        }

        if (_behaviorTracker == null)
        {
            _behaviorTracker = PlayerBehaviorTracker.Active;
        }
    }

    private void UpdateAirborneTimer()
    {
        if (_playerJump == null || _playerJump.IsGrounded)
        {
            _airborneStartTime = -1f;
            return;
        }

        if (_airborneStartTime < 0f)
        {
            _airborneStartTime = Time.time;
        }
    }

    private void UpdateAttackEndSchedule()
    {
        var isAttackActive = IsAttackActive;
        if (_wasAttackActive && !isAttackActive)
        {
            ScheduleNextAttack(Time.time);
        }

        _wasAttackActive = isAttackActive;
    }

    private void ScheduleNextAttack(float baseTime)
    {
        var minInterval = Mathf.Max(0.01f, _minAttackInterval);
        var maxInterval = Mathf.Max(minInterval, _maxAttackInterval);
        _nextAttackTime = baseTime + UnityEngine.Random.Range(minInterval, maxInterval);
    }

    private void CalculateWeights()
    {
        var distance = GetHorizontalDistanceToTarget();

        if (distance <= _closeDistance)
        {
            SetWeights(
                _closeCommand1Weight,
                _closeCommand2Weight,
                _closeCommand3Weight,
                _closeCommand4Weight,
                _closeCommand5Weight,
                _closeCommand6Weight
            );
        }
        else if (distance >= _farDistance)
        {
            SetWeights(
                _farCommand1Weight,
                _farCommand2Weight,
                _farCommand3Weight,
                _farCommand4Weight,
                _farCommand5Weight,
                _farCommand6Weight
            );
        }
        else
        {
            SetWeights(
                _middleCommand1Weight,
                _middleCommand2Weight,
                _middleCommand3Weight,
                _middleCommand4Weight,
                _middleCommand5Weight,
                _middleCommand6Weight
            );
        }

        if (IsPlayerAirborneLongEnough())
        {
            _weights[5] += Mathf.Max(0f, _airborneCommand6WeightBonus);
        }

        ApplyLearningCounters();
    }

    private void SetWeights(float command1, float command2, float command3, float command4, float command5, float command6)
    {
        _weights[0] = Mathf.Max(0f, command1);
        _weights[1] = Mathf.Max(0f, command2);
        _weights[2] = Mathf.Max(0f, command3);
        _weights[3] = Mathf.Max(0f, command4);
        _weights[4] = Mathf.Max(0f, command5);
        _weights[5] = Mathf.Max(0f, command6);
    }

    private void ApplyLearningCounters()
    {
        RefreshBehaviorTrackerIfNeeded();
        Array.Clear(_learningBonuses, 0, _learningBonuses.Length);

        var learnedProfile = BossLearningMemory.LearnedProfile;
        var currentProfile = _behaviorTracker != null ? _behaviorTracker.CurrentRoundProfile : null;
        var learnedWeight = Mathf.Clamp01(_learnedProfileWeight);
        var currentWeight = currentProfile == null ? 0f : 1f - learnedWeight;

        var closeMeleeRate = GetBlendedValue(learnedProfile.CloseMeleeRate, currentProfile?.CloseMeleeRate ?? 0f, learnedWeight, currentWeight);
        var farShootRate = GetBlendedValue(learnedProfile.FarShootRate, currentProfile?.FarShootRate ?? 0f, learnedWeight, currentWeight);
        var airAttackSuccessRate = GetBlendedValue(learnedProfile.AirAttackSuccessRate, currentProfile?.AirAttackSuccessRate ?? 0f, learnedWeight, currentWeight);
        var dashAfterHitRate = GetBlendedValue(learnedProfile.DashAfterHitRate, currentProfile?.DashAfterHitRate ?? 0f, learnedWeight, currentWeight);
        var crouchRate = GetBlendedValue(learnedProfile.CrouchRate, currentProfile?.CrouchRate ?? 0f, learnedWeight, currentWeight);

        AddLearningBonus(4, closeMeleeRate * _closeMeleeCounterBonus);
        AddLearningBonus(1, closeMeleeRate * _closeMeleeCounterBonus * 0.6f);

        AddLearningBonus(0, farShootRate * _farShootCounterDashBonus);
        AddLearningBonus(2, farShootRate * _farShootCounterLaserBonus);

        AddLearningBonus(5, airAttackSuccessRate * _airAttackCounterBonus);
        AddLearningBonus(3, airAttackSuccessRate * _airAttackCounterBonus * 0.5f);

        AddLearningBonus(0, dashAfterHitRate * _dashAfterHitCounterBonus);
        AddLearningBonus(3, dashAfterHitRate * _dashAfterHitCounterBonus * 0.5f);

        AddLearningBonus(1, crouchRate * _crouchCounterJumpBonus);

        for (int i = 0; i < _weights.Length; i++)
        {
            _weights[i] += Mathf.Min(_learningBonuses[i], Mathf.Max(0f, _maxLearningBonusPerCommand));
        }
    }

    private void AddLearningBonus(int commandIndex, float bonus)
    {
        if (commandIndex < 0 || commandIndex >= _learningBonuses.Length)
        {
            return;
        }

        _learningBonuses[commandIndex] += Mathf.Max(0f, bonus);
    }

    private static float GetBlendedValue(float learnedValue, float currentValue, float learnedWeight, float currentWeight)
    {
        return learnedValue * learnedWeight + currentValue * currentWeight;
    }

    private bool TryStartWeightedCommand()
    {
        Array.Clear(_disabledThisDecision, 0, _disabledThisDecision.Length);

        for (int attempt = 0; attempt < CommandCount; attempt++)
        {
            var commandIndex = PickWeightedCommandIndex();
            if (commandIndex < 0)
            {
                return false;
            }

            if (TryStartCommand(commandIndex))
            {
                return true;
            }

            _disabledThisDecision[commandIndex] = true;
        }

        return false;
    }

    private int PickWeightedCommandIndex()
    {
        var totalWeight = 0f;
        for (int i = 0; i < _weights.Length; i++)
        {
            if (!_disabledThisDecision[i] && HasCommand(i))
            {
                totalWeight += _weights[i];
            }
        }

        if (totalWeight <= 0f)
        {
            return -1;
        }

        var randomWeight = UnityEngine.Random.Range(0f, totalWeight);
        for (int i = 0; i < _weights.Length; i++)
        {
            if (_disabledThisDecision[i] || !HasCommand(i))
            {
                continue;
            }

            randomWeight -= _weights[i];
            if (randomWeight <= 0f)
            {
                return i;
            }
        }

        return -1;
    }

    private bool TryStartCommand(int commandIndex)
    {
        switch (commandIndex)
        {
            case 0:
                return _command1 != null && _command1.TryStartAttack();
            case 1:
                return _command2 != null && _command2.TryStartAttack();
            case 2:
                return _command3 != null && _command3.TryStartAttack();
            case 3:
                return _command4 != null && _command4.TryStartAttack();
            case 4:
                return _command5 != null && _command5.TryStartAttack();
            case 5:
                return _command6 != null && _command6.TryStartAttack();
            default:
                return false;
        }
    }

    private bool HasCommand(int commandIndex)
    {
        switch (commandIndex)
        {
            case 0:
                return _command1 != null;
            case 1:
                return _command2 != null;
            case 2:
                return _command3 != null;
            case 3:
                return _command4 != null;
            case 4:
                return _command5 != null;
            case 5:
                return _command6 != null;
            default:
                return false;
        }
    }

    private bool IsAnyCommandActive()
    {
        return (_command1 != null && _command1.IsCommandActive)
            || (_command2 != null && _command2.IsCommandActive)
            || (_command3 != null && _command3.IsCommandActive)
            || (_command4 != null && _command4.IsCommandActive)
            || (_command5 != null && _command5.IsCommandActive)
            || (_command6 != null && _command6.IsCommandActive);
    }

    private float GetHorizontalDistanceToTarget()
    {
        return _target == null ? 0f : Mathf.Abs(_target.position.x - transform.position.x);
    }

    private bool IsPlayerAirborneLongEnough()
    {
        return _airborneStartTime >= 0f
            && Time.time - _airborneStartTime >= _airborneDurationForCommand6;
    }
}
