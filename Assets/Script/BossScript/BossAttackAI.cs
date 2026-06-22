using System;
using UnityEngine;

/// <summary>
/// 보스 공격 선택 AI. 거리·플레이어 공중 상태·학습 프로필에 따라 6개 커맨드 중 하나를 가중치 랜덤으로 고른다.
/// 커맨드: 1=돌진, 2=점프슬램, 3=레이저, 4=연속점프, 5=근접베기, 6=대공 근접베기.
/// </summary>
public class BossAttackAI : MonoBehaviour
{
    [Header("Target")]
    // _target: 비워두면 → "Player" 자동 탐색.
    [SerializeField] private Transform _target;
    [SerializeField] private PlayerJump _playerJump;

    [Header("Attack Timing")]
    // _min/_maxAttackInterval: 범위를 좁히면 → 공격 간격이 일정해짐.
    // 최솟값을 줄이면 → 보스가 더 자주 공격 시도.
    [SerializeField] private float _minAttackInterval = 3f;
    [SerializeField] private float _maxAttackInterval = 7f;
    // _retryDelayOnFail: 선택된 커맨드가 TryStartAttack에 실패하면 → 이 시간 후 재시도.
    [SerializeField] private float _retryDelayOnFail = 0.25f;

    [Header("Distance")]
    // _closeDistance: 값을 늘리면 → "근거리" 판정 구간이 넓어져 Close Weights가 더 자주 적용.
    // _farDistance: 값을 줄이면 → "원거리" 판정이 쉬워져 Far Weights(레이저·점프슬램 등) 비율 증가.
    [SerializeField] private float _closeDistance = 3f;
    [SerializeField] private float _farDistance = 8f;
    // _airborneDurationForCommand6: 공중 이 시간 도달 순간 1회 공중 가중치 보너스를 예약한다.
    [SerializeField] private float _airborneDurationForCommand6 = 2f;

    [Header("Commands")]
    // 각 커맨드 슬롯: null이면 → GetComponent로 자동 탐색. 해당 스크립트가 없으면 → 그 커맨드는 선택 불가.
    [SerializeField] private BossSlingshotDash _command1;
    [SerializeField] private BossJumpSlam _command2;
    [SerializeField] private BossCrouchLaser _command3;
    [SerializeField] private BossRepeatedJumpSlam _command4;
    [SerializeField] private BossMeleeSlash _command5;
    [SerializeField] private BossMeleeSlash _command6;

    [Header("Close Weights")]
    // 근거리(≤ _closeDistance) 기본: 1-30, 2-10, 3-10, 4-10, 5-30, 6-10
    [SerializeField] private float _closeCommand1Weight = 30f;
    [SerializeField] private float _closeCommand2Weight = 10f;
    [SerializeField] private float _closeCommand3Weight = 10f;
    [SerializeField] private float _closeCommand4Weight = 10f;
    [SerializeField] private float _closeCommand5Weight = 30f;
    [SerializeField] private float _closeCommand6Weight = 10f;

    [Header("Middle Weights")]
    // 중거리(_closeDistance ~ _farDistance) 기본: 1-10, 2-30, 3-20, 4-30, 5-10, 6-5
    [SerializeField] private float _middleCommand1Weight = 10f;
    [SerializeField] private float _middleCommand2Weight = 30f;
    [SerializeField] private float _middleCommand3Weight = 20f;
    [SerializeField] private float _middleCommand4Weight = 30f;
    [SerializeField] private float _middleCommand5Weight = 10f;
    [SerializeField] private float _middleCommand6Weight = 5f;

    [Header("Far Weights")]
    // 원거리(≥ _farDistance) 기본: 1-10, 2-30, 3-30, 4-10, 5-10, 6-10
    [SerializeField] private float _farCommand1Weight = 10f;
    [SerializeField] private float _farCommand2Weight = 30f;
    [SerializeField] private float _farCommand3Weight = 30f;
    [SerializeField] private float _farCommand4Weight = 10f;
    [SerializeField] private float _farCommand5Weight = 10f;
    [SerializeField] private float _farCommand6Weight = 10f;

    [Header("Airborne Weight")]
    // 공중 2초 도달 순간 1회만 해당 커맨드 가중치에 더해진다(다음 공격 선택 시 소모, 착지 시 소멸).
    [SerializeField] private float _airborneCommand4WeightBonus = 50f;
    [SerializeField] private float _airborneWeightBonus = 100f;

    [Header("Learning Counter Weights")]
    // _learnedProfileWeight: 낮을수록 현재 라운드 실시간 패턴 반영↑ (기본 0.45 = 55% 실시간).
    [SerializeField] private PlayerBehaviorTracker _behaviorTracker;
    [SerializeField] private float _learnedProfileWeight = 0.45f;
    [SerializeField] private float _closeMeleeCounterBonus = 10f;
    [SerializeField] private float _farShootCounterDashBonus = 8f;
    [SerializeField] private float _farShootCounterLaserBonus = 8f;
    [SerializeField] private float _airAttackCounterBonus = 14f;
    [SerializeField] private float _dashAfterHitCounterBonus = 7f;
    [SerializeField] private float _meleeAfterHitCounterBonus = 8f;
    [SerializeField] private float _crouchCounterJumpBonus = 5f;
    [SerializeField] private float _maxLearningBonusPerCommand = 22f;

    private const int CommandCount = 6;

    private readonly float[] _weights = new float[CommandCount];
    private readonly float[] _learningBonuses = new float[CommandCount];
    private readonly bool[] _disabledThisDecision = new bool[CommandCount];
    private float _nextAttackTime;
    private float _airborneStartTime = -1f;
    private bool _airborneThresholdTriggered;
    private float _pendingAirborneCommand4WeightBonus;
    private float _pendingAirborneWeightBonus;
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

    // BossAI가 호출. 가중치 계산 → 랜덤 커맨드 선택 → TryStartAttack 시도(최대 6회 재추첨).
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
            _airborneThresholdTriggered = false;
            _pendingAirborneCommand4WeightBonus = 0f;
            _pendingAirborneWeightBonus = 0f;
            return;
        }

        if (_airborneStartTime < 0f)
        {
            _airborneStartTime = Time.time;
            _airborneThresholdTriggered = false;
        }

        if (!_airborneThresholdTriggered
            && Time.time - _airborneStartTime >= _airborneDurationForCommand6)
        {
            _airborneThresholdTriggered = true;
            _pendingAirborneCommand4WeightBonus = Mathf.Max(0f, _airborneCommand4WeightBonus);
            _pendingAirborneWeightBonus = Mathf.Max(0f, _airborneWeightBonus);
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
        var minInterval = Mathf.Max(0.01f, BossLearningMemory.GetAttackIntervalMin(_minAttackInterval));
        var maxInterval = Mathf.Max(minInterval, BossLearningMemory.GetAttackIntervalMax(_maxAttackInterval));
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

        if (_pendingAirborneCommand4WeightBonus > 0f)
        {
            _weights[3] += _pendingAirborneCommand4WeightBonus;
            _pendingAirborneCommand4WeightBonus = 0f;
        }

        if (_pendingAirborneWeightBonus > 0f)
        {
            _weights[5] += _pendingAirborneWeightBonus;
            _pendingAirborneWeightBonus = 0f;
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

    // 1라운드부터 누적·실시간 프로필(45:55) 기반으로 공격 가중치 보너스를 더함.
    private void ApplyLearningCounters()
    {
        RefreshBehaviorTrackerIfNeeded();
        Array.Clear(_learningBonuses, 0, _learningBonuses.Length);

        var blendedProfile = BossLearningMemory.GetBlendedLearningProfile(_learnedProfileWeight);
        var counterStrength = BossLearningMemory.GetCounterStrength();

        var closeMeleeRate = blendedProfile.CloseMeleeRate;
        var farShootRate = blendedProfile.FarShootRate;
        var airAttackSuccessRate = blendedProfile.AirAttackSuccessRate;
        var dashAfterHitRate = blendedProfile.DashAfterHitRate;
        var meleeAfterHitRate = blendedProfile.MeleeAfterHitRate;
        var crouchRate = blendedProfile.CrouchRate;

        var closeThreat = closeMeleeRate;
        var farThreat = farShootRate;

        AddLearningBonus(4, closeThreat * _closeMeleeCounterBonus);
        AddLearningBonus(1, closeThreat * _closeMeleeCounterBonus * 0.6f);

        AddLearningBonus(0, farThreat * _farShootCounterDashBonus);
        AddLearningBonus(2, farThreat * _farShootCounterLaserBonus);

        AddLearningBonus(5, airAttackSuccessRate * _airAttackCounterBonus);
        AddLearningBonus(3, airAttackSuccessRate * _airAttackCounterBonus * 0.5f);

        AddLearningBonus(0, dashAfterHitRate * _dashAfterHitCounterBonus);
        AddLearningBonus(3, dashAfterHitRate * _dashAfterHitCounterBonus * 0.5f);

        AddLearningBonus(4, meleeAfterHitRate * _meleeAfterHitCounterBonus);
        AddLearningBonus(5, meleeAfterHitRate * _meleeAfterHitCounterBonus * 0.5f);

        AddLearningBonus(1, crouchRate * _crouchCounterJumpBonus);

        for (int i = 0; i < _weights.Length; i++)
        {
            var cappedBonus = Mathf.Min(_learningBonuses[i], Mathf.Max(0f, _maxLearningBonusPerCommand));
            _weights[i] += cappedBonus * counterStrength;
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
}
