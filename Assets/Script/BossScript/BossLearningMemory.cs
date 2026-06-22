using System.Collections.Generic;

using UnityEngine;



// ── 학습 시스템 enum / 데이터 ──────────────────────────────────────────────
// BossAttackAI, BossMovemetAI, PlayerBehaviorTracker가 공유하는 거리·행동·상태 정의.

public enum BossLearningDistanceZone

{

    Close,

    Middle,

    Far

}



public enum BossLearningPlayerAction

{

    Dash,

    Shoot,

    Melee,

    Jump,

    AirMelee,

    Crouch

}



public enum BossMoveLearningState

{
    // BossMovemetAI.GetLearningState: 거리×공중 + 체력 특수 상태.
    // BossLowHealth / PlayerLowHealth는 거리·공중보다 우선 적용.

    CloseGround,

    CloseAir,

    MiddleGround,

    MiddleAir,

    FarGround,

    FarAir,

    BossLowHealth,

    PlayerLowHealth

}



public enum BossMoveLearningAction

{
    // BossMovemetAI.GetActions: 이 5개 중 하나를 매 _decisionInterval마다 선택.
    // GetMoveDirectionForAction에서 실제 좌우 이동(-1/0/1)으로 변환.

    MoveToward,       // 플레이어 방향
    Hold,             // 정지
    MoveAway,         // 플레이어 반대
    KeepMiddleRange,  // _middleRangeMin~Max 유지
    BaitApproach      // 가까우면 후퇴, 멀면 대기(유인)

}



public class PlayerBehaviorProfile

{
    // 아래 Rate 필드: 0~1 비율. BossAttackAI ApplyLearningCounters에서 카운터 보너스 계산에 사용.
    // Score 필드: 공격성/회피성·지상/공중( GetPostureStyle ). GetStyleAxes Y=공중, X=근↔원거리.

    // CloseMeleeRate / FarShootRate: BossMeleeHitCount·BossBulletHitCount에서 계산 (근접×1.5 vs 총알×1).
    public float CloseMeleeRate;

    public float FarShootRate;

    public float BossMeleeHitCount;

    public float BossBulletHitCount;

    private const float MeleeHitWeight = 1.5f;

    private const float BulletHitWeight = 1f;

    public void ApplyRangeRatesFromHitCounts()
    {
        var meleePreference = BossMeleeHitCount * MeleeHitWeight;
        var rangedPreference = BossBulletHitCount * BulletHitWeight;
        var preferenceTotal = meleePreference + rangedPreference;

        if (preferenceTotal <= 0f)
        {
            CloseMeleeRate = 0f;
            FarShootRate = 0f;
            return;
        }

        CloseMeleeRate = meleePreference / preferenceTotal;
        FarShootRate = rangedPreference / preferenceTotal;
    }

    public float MeleeSuccessRate;

    public float ShootSuccessRate;

    public float AirAttackSuccessRate;

    public float DashAfterHitRate;

    public float JumpAfterHitRate;

    public float MeleeAfterHitRate;

    public float CrouchRate;

    public float AggressiveScore;

    public float DefensiveScore;

    public float GroundScore;

    public float AerialScore;



    public void BlendFrom(PlayerBehaviorProfile other, float otherWeight)

    {

        if (other == null)

        {

            return;

        }



        var currentWeight = 1f - Mathf.Clamp01(otherWeight);

        otherWeight = Mathf.Clamp01(otherWeight);



        CloseMeleeRate = CloseMeleeRate * currentWeight + other.CloseMeleeRate * otherWeight;

        FarShootRate = FarShootRate * currentWeight + other.FarShootRate * otherWeight;

        BossMeleeHitCount = BossMeleeHitCount * currentWeight + other.BossMeleeHitCount * otherWeight;

        BossBulletHitCount = BossBulletHitCount * currentWeight + other.BossBulletHitCount * otherWeight;

        MeleeSuccessRate = MeleeSuccessRate * currentWeight + other.MeleeSuccessRate * otherWeight;

        ShootSuccessRate = ShootSuccessRate * currentWeight + other.ShootSuccessRate * otherWeight;

        AirAttackSuccessRate = AirAttackSuccessRate * currentWeight + other.AirAttackSuccessRate * otherWeight;

        DashAfterHitRate = DashAfterHitRate * currentWeight + other.DashAfterHitRate * otherWeight;

        JumpAfterHitRate = JumpAfterHitRate * currentWeight + other.JumpAfterHitRate * otherWeight;

        MeleeAfterHitRate = MeleeAfterHitRate * currentWeight + other.MeleeAfterHitRate * otherWeight;

        CrouchRate = CrouchRate * currentWeight + other.CrouchRate * otherWeight;

        AggressiveScore = AggressiveScore * currentWeight + other.AggressiveScore * otherWeight;

        DefensiveScore = DefensiveScore * currentWeight + other.DefensiveScore * otherWeight;

        GroundScore = GroundScore * currentWeight + other.GroundScore * otherWeight;

        AerialScore = AerialScore * currentWeight + other.AerialScore * otherWeight;

        ApplyRangeRatesFromHitCounts();

    }



    public string GetAttackRangeStyle()
    {
        var totalPreference = CloseMeleeRate + FarShootRate;
        if (totalPreference <= 0.001f)
        {
            return "관찰 중";
        }

        var diff = Mathf.Abs(CloseMeleeRate - FarShootRate);
        const float hybridBand = 0.18f;
        if (diff < hybridBand)
        {
            return "근·원 혼합형";
        }

        return CloseMeleeRate > FarShootRate ? "근거리 공격형" : "원거리 공격형";
    }

    public string GetPostureStyle()
    {
        if (AggressiveScore + DefensiveScore <= 0.01f && GroundScore + AerialScore <= 0.01f)
        {
            return "관찰 중";
        }

        var attackText = AggressiveScore >= DefensiveScore ? "공격" : "회피";
        var heightText = AerialScore >= GroundScore ? "공중" : "지상";
        return $"{heightText}·{attackText}";
    }

    public string GetRangeStyleBreakdown()
    {
        if (GetAttackRangeStyle() == "관찰 중")
        {
            return "데이터 수집 중";
        }

        return $"근거리 {CloseMeleeRate * 100f:0}% / 원거리 {FarShootRate * 100f:0}%";
    }

    public string GetDominantStyle()
    {
        var rangeStyle = GetAttackRangeStyle();
        if (rangeStyle == "관찰 중")
        {
            return "관찰 중";
        }

        return rangeStyle;
    }

    public Vector2 GetStyleAxes()
    {
        var rangeAxis = CloseMeleeRate + FarShootRate <= 0.01f
            ? 0f
            : (CloseMeleeRate - FarShootRate) / (CloseMeleeRate + FarShootRate);

        var heightAxis = GroundScore + AerialScore <= 0.01f
            ? 0f
            : (AerialScore - GroundScore) / (GroundScore + AerialScore);

        return new Vector2(Mathf.Clamp(rangeAxis, -1f, 1f), Mathf.Clamp(heightAxis, -1f, 1f));
    }



    public string GetPrimaryThreat()

    {

        var threats = new List<(string label, float score)>

        {

            ("근접 러시", CloseMeleeRate),

            ("원거리 견제", FarShootRate),

            ("공중 압박", AirAttackSuccessRate),

            ("회피 후 반격", DashAfterHitRate * 0.6f + JumpAfterHitRate * 0.4f),

            ("피격 후 근접", MeleeAfterHitRate)

        };



        threats.Sort((a, b) => b.score.CompareTo(a.score));

        return threats[0].score <= 0.05f ? "관찰 중" : threats[0].label;

    }

}



public struct RunRoundSnapshot
{
    public int Round;
    public int MaxHealth;
    public float MoveSpeed;
    public float AttackIntervalMin;
    public float AttackIntervalMax;
    public float CounterStrength;
    public float[] CloseAttackWeights;
    public float[] MiddleAttackWeights;
    public float[] FarAttackWeights;
    public float[] MovementWeights;
}


/// <summary>
/// 라운드 간 누적되는 학습 데이터 저장소(정적).
/// - LearnedProfile: 플레이어 행동 비율(공격 AI 카운터, 이동 AI 바이어스에 사용)
/// - LearnedQTable: 이동 Q-learning 값(라운드 종료 시 BossMovemetAI에서 병합)
/// BossRoundManager가 CompleteRound / AdvanceRound를 호출한다.
/// ResetRun은 전체 런 초기화용(현재 플레이어 사망 시에는 호출하지 않음).
/// </summary>
public static class BossLearningMemory

{

    // MaxRounds: 값을 늘리면 → 학습·카운터 강도가 더 천천히 최대치에 도달.
    public const int MaxRounds = 5;



    // ProfileMomentum: 라운드 종료 시 이번 라운드 프로필 반영 상한. ↑면 라운드 간 변화가 더 큼.
    private const float ProfileMomentum = 0.50f;

    // QTableMomentumRound1/5: 라운드 Q-table 병합 비율. ↑면 이동 학습이 더 빨리 누적됨.
    // Round1은 낮게 두어 1라운드만으로 MoveToward 등 한 행동에 고정되지 않게 한다.
    private const float QTableMomentumRound1 = 0.12f;

    private const float QTableMomentumRound5 = 0.50f;

    // DefeatRoundLearningMultiplier: 플레이어 사망 시 CompleteRound 대비 이번 라운드 반영 비율 (승리보다 약하게).
    private const float DefeatRoundLearningMultiplier = 0.35f;

    // CounterStrengthByRound: 공격·이동 학습 카운터 전체 배율 (라운드 1~4). 5라운드 이상은 1.0 유지.
    private static readonly float[] CounterStrengthByRound = { 0.7f, 0.8f, 0.9f, 1.0f };

    // 전투 중 블렌드: LearnedProfile 비율. 낮을수록 현재 라운드(실시간) 반영↑.
    public const float DefaultLearnedProfileWeight = 0.45f;



    private static readonly Dictionary<string, float> LearnedQTable = new Dictionary<string, float>();



    public static int CurrentRound { get; private set; } = 1;

    public static PlayerBehaviorProfile LearnedProfile { get; } = new PlayerBehaviorProfile();

    public static float PendingMovementReward { get; private set; }

    public static string LastCounterSummary { get; private set; } = string.Empty;

    // BonusMaxHealth: 승리 시 여유 HP에 따라 누적(+30/+20/+10), 패배 시 -10. 최대 100까지.
    public static int BonusMaxHealth { get; private set; }

    // 라운드 시작 UI: 직전 라운드 시작 시점의 보너스 HP (이전 → 현재 비교용).
    private static int _bonusMaxHealthAtPreviousRoundStart;
    private static int _bonusMaxHealthAtCurrentRoundStart;

    public const int MaxBonusMaxHealth = 100;

    private static readonly List<RunRoundSnapshot> RunRoundHistory = new List<RunRoundSnapshot>();

    private const int DefeatHealthPenalty = 10;

    // BossAttackAI 기본값과 동일 — 런 요약용 학습 보너스 계산.
    private const float SummaryCloseMeleeCounterBonus = 10f;
    private const float SummaryFarShootCounterDashBonus = 8f;
    private const float SummaryFarShootCounterLaserBonus = 8f;
    private const float SummaryAirAttackCounterBonus = 14f;
    private const float SummaryDashAfterHitCounterBonus = 7f;
    private const float SummaryMeleeAfterHitCounterBonus = 8f;
    private const float SummaryCrouchCounterJumpBonus = 5f;
    private const float SummaryMaxLearningBonusPerCommand = 22f;
    private const float SummaryProfileBiasStrength = 0.35f;

    // BossAttackAI 기본 거리별 가중치와 동일.
    private static readonly float[] SummaryCloseBaseWeights = { 30f, 10f, 10f, 10f, 30f, 10f };
    private static readonly float[] SummaryMiddleBaseWeights = { 10f, 30f, 20f, 30f, 10f, 5f };
    private static readonly float[] SummaryFarBaseWeights = { 10f, 30f, 30f, 10f, 10f, 10f };
    private const int SummaryAttackCommandCount = 6;

    private static readonly string[] SummaryAttackCommandLabels =
    {
        "돌진",
        "지면 파쇄",
        "레이저",
        "연속 점프",
        "근접 공격",
        "공중 공격"
    };

    // 슬링샷 돌진: 라운드마다 사용된 모든 돌진을 피하면 속도 +1·지속 +0.1 (라운드당 증가량, 누적).
    private const float SlingshotDashSpeedBonusPerRound = 1f;
    private const float SlingshotDashDurationBonusPerRound = 0.1f;

    // 점프 슬램: 라운드마다 모두 회피 시 낙하 속도 +1·한쪽 가시 +1 (누적).
    private const float JumpSlamFallSpeedBonusPerRound = 1f;
    private const int JumpSlamSpikesPerSideBonusPerRound = 1;
    private const float MinJumpSlamFallSpeed = 1f;

    private static bool _jumpSlamAttackActive;
    private static bool _jumpSlamHitThisAttack;
    private static int _jumpSlamUseCountThisRound;
    private static int _jumpSlamDodgeCountThisRound;
    private static float _jumpSlamFallSpeedBonus;
    private static int _jumpSlamSpikesPerSideBonus;

    // 웅크리기 레이저: 라운드마다 모두 회피 시 차징 -0.1초 (누적).
    private const float CrouchLaserChargeDurationReductionPerRound = 0.1f;
    private const float MinCrouchLaserChargeDuration = 0.1f;

    // 연속 점프 슬램: 라운드마다 모두 회피 시 착지 대기 -0.02초 (누적). 완벽 회피 2라운드마다 점프 횟수 +1.
    private const float RepeatedJumpSlamLandingPauseReductionPerRound = 0.02f;
    private const float MinRepeatedJumpSlamLandingPauseDuration = 0.01f;
    private const int RepeatedJumpSlamPerfectRoundsPerJumpCountBonus = 2;

    private static bool _slingshotDashAttackActive;
    private static bool _slingshotDashHitThisAttack;
    private static int _slingshotDashUseCountThisRound;
    private static int _slingshotDashDodgeCountThisRound;
    private static float _slingshotDashSpeedBonus;
    private static float _slingshotDashDurationBonus;

    private static bool _crouchLaserAttackActive;
    private static bool _crouchLaserHitThisAttack;
    private static int _crouchLaserUseCountThisRound;
    private static int _crouchLaserDodgeCountThisRound;
    private static float _crouchLaserChargeDurationReduction;

    private static bool _repeatedJumpSlamAttackActive;
    private static bool _repeatedJumpSlamHitThisAttack;
    private static int _repeatedJumpSlamUseCountThisRound;
    private static int _repeatedJumpSlamDodgeCountThisRound;
    private static float _repeatedJumpSlamLandingPauseReduction;
    private static int _repeatedJumpSlamJumpCountBonus;
    private static int _repeatedJumpSlamPerfectRoundProgress;

    // 근접 베기 5·6: 커맨드별로 모두 회피 시 경고 시간 -0.075초 (누적, 각각 독립).
    private const float MeleeSlashWarningDurationReductionPerRound = 0.075f;
    private const float MinMeleeSlashWarningDuration = 0.05f;

    private static bool _meleeSlash5AttackActive;
    private static bool _meleeSlash5HitThisAttack;
    private static int _meleeSlash5UseCountThisRound;
    private static int _meleeSlash5DodgeCountThisRound;
    private static float _meleeSlash5WarningDurationReduction;

    private static bool _meleeSlash6AttackActive;
    private static bool _meleeSlash6HitThisAttack;
    private static int _meleeSlash6UseCountThisRound;
    private static int _meleeSlash6DodgeCountThisRound;
    private static float _meleeSlash6WarningDurationReduction;

    private static bool _lastRoundHadAttackAdaptation;



    public static int GetEffectiveBossMaxHealth(int baseMaxHealth)

    {

        return Mathf.Max(1, baseMaxHealth + BonusMaxHealth);

    }



    public static int GetVictoryHealthBonus(int playerHpRemaining)

    {

        switch (playerHpRemaining)

        {

            case 5:

                return 30;

            case 4:

                return 20;

            case 3:

                return 10;

            default:

                return 0;

        }

    }



    public static void ApplyVictoryHealthBonus(int playerHpRemaining)

    {

        BonusMaxHealth = Mathf.Min(MaxBonusMaxHealth, BonusMaxHealth + GetVictoryHealthBonus(playerHpRemaining));

    }



    // BonusMaxHealth 구간별 보스 이동 속도 (배율 없이 절대값). 라운드 3+ 최소 4.
    public const float DefaultBossMoveSpeed = 3f;

    private const float BossMoveSpeedAtBonus30 = 4f;

    private const float BossMoveSpeedAtBonus60 = 5f;

    private const float BossMoveSpeedAtBonus90 = 6f;

    private const float BossMoveSpeedRound3Min = 4f;



    public static float GetBossMoveSpeed()

    {

        return GetBossMoveSpeedForRound(CurrentRound);

    }



    public static float GetBossMoveSpeedForRound(int round)

    {

        return GetBossMoveSpeedForRound(round, BonusMaxHealth);

    }



    public static float GetBossMoveSpeedForRound(int round, int bonusMaxHealth)

    {

        var speed = DefaultBossMoveSpeed;

        if (bonusMaxHealth >= 90)

        {

            speed = BossMoveSpeedAtBonus90;

        }

        else if (bonusMaxHealth >= 60)

        {

            speed = BossMoveSpeedAtBonus60;

        }

        else if (bonusMaxHealth >= 30)

        {

            speed = BossMoveSpeedAtBonus30;

        }



        if (round >= 3)

        {

            speed = Mathf.Max(speed, BossMoveSpeedRound3Min);

        }



        return speed;

    }



    // 보너스 HP 20/50/80/100 이상일 때 공격 간격 단축 (BossAttackAI). 라운드 3+ 최소 3~6.
    public static float GetAttackIntervalMin(float defaultMin)

    {

        return GetAttackIntervalMinForRound(defaultMin, CurrentRound);

    }



    public static float GetAttackIntervalMinForRound(float defaultMin, int round)

    {

        return GetAttackIntervalMinForRound(defaultMin, round, BonusMaxHealth);

    }



    public static float GetAttackIntervalMinForRound(float defaultMin, int round, int bonusMaxHealth)

    {

        var interval = defaultMin;

        if (bonusMaxHealth >= 100)

        {

            interval = 1f;

        }

        else if (bonusMaxHealth >= 80)

        {

            interval = 2f;

        }

        else if (bonusMaxHealth >= 50)

        {

            interval = 3f;

        }

        else if (bonusMaxHealth >= 20)

        {

            interval = 3f;

        }



        if (round >= 3)

        {

            interval = Mathf.Max(interval, 3f);

        }



        return interval;

    }



    public static float GetAttackIntervalMax(float defaultMax)

    {

        return GetAttackIntervalMaxForRound(defaultMax, CurrentRound);

    }



    public static float GetAttackIntervalMaxForRound(float defaultMax, int round)

    {

        return GetAttackIntervalMaxForRound(defaultMax, round, BonusMaxHealth);

    }



    public static float GetAttackIntervalMaxForRound(float defaultMax, int round, int bonusMaxHealth)

    {

        var interval = defaultMax;

        if (bonusMaxHealth >= 100)

        {

            interval = 4f;

        }

        else if (bonusMaxHealth >= 80)

        {

            interval = 5f;

        }

        else if (bonusMaxHealth >= 50)

        {

            interval = 5f;

        }

        else if (bonusMaxHealth >= 20)

        {

            interval = 6f;

        }



        if (round >= 3)

        {

            interval = Mathf.Min(interval, 6f);

        }



        return interval;

    }



    public static void ApplyDefeatHealthPenalty()

    {

        BonusMaxHealth = Mathf.Max(0, BonusMaxHealth - DefeatHealthPenalty);

    }



    private static bool _hasShownControlsBriefing;



    public static bool ShouldShowControlsBriefing => !_hasShownControlsBriefing;



    public static void MarkControlsBriefingShown()

    {

        _hasShownControlsBriefing = true;

    }



    // ResetRun: 전체 런 초기화(CurrentRound=1, Q-table·프로필 삭제). 수동 리셋용.
    public static void ResetRun()

    {

        CurrentRound = 1;

        PendingMovementReward = 0f;

        LastCounterSummary = string.Empty;

        LearnedQTable.Clear();

        LearnedProfile.BlendFrom(new PlayerBehaviorProfile(), 1f);

        BonusMaxHealth = 0;

        _bonusMaxHealthAtPreviousRoundStart = 0;

        _bonusMaxHealthAtCurrentRoundStart = 0;

        _hasShownControlsBriefing = false;

        ResetAttackAdaptationBonuses();

        RunRoundHistory.Clear();

    }



    public static void AdvanceRound()

    {

        DampenLearnedMovementQ(0.72f);

        _bonusMaxHealthAtPreviousRoundStart = _bonusMaxHealthAtCurrentRoundStart;

        _bonusMaxHealthAtCurrentRoundStart = BonusMaxHealth;

        CurrentRound = Mathf.Clamp(CurrentRound + 1, 1, MaxRounds);

        PendingMovementReward = 0f;

    }



    // CompleteRound: 보스 처치 시 BossRoundManager가 호출. 프로필·Q-table을 누적 병합.
    public static void CompleteRound(PlayerBehaviorProfile roundProfile, Dictionary<string, float> roundQTable)

    {

        if (roundProfile != null)

        {

            LearnedProfile.BlendFrom(roundProfile, GetRoundProfileWeight());

        }



        BlendQTable(roundQTable, GetQTableBlendWeight());

        LastCounterSummary = BuildCounterSummary();

        PendingMovementReward = 0f;

        ApplyAttackAdaptationFromRound();

    }



    // CompletePartialRound: 플레이어 사망 시 BossRoundManager가 호출. 승리 대비 약한 비율로만 병합, 라운드는 진행하지 않음.
    public static void CompletePartialRound(PlayerBehaviorProfile roundProfile, Dictionary<string, float> roundQTable)

    {

        if (roundProfile != null)

        {

            LearnedProfile.BlendFrom(roundProfile, GetRoundProfileWeight() * DefeatRoundLearningMultiplier);

        }



        BlendQTable(roundQTable, GetQTableBlendWeight() * DefeatRoundLearningMultiplier);

        LastCounterSummary = BuildCounterSummary();

        PendingMovementReward = 0f;

    }



    public static float GetLearnedQ(BossMoveLearningState state, BossMoveLearningAction action)

    {

        var key = GetQKey(state, action);

        if (!LearnedQTable.TryGetValue(key, out var value))

        {

            return 0f;

        }

        return value * GetLearnedQInfluence();

    }



    // 3라운드까지 Q-table 영향 0%. 4~5라운드에 점진 반영해 초반 MoveToward 고착을 완화.
    public static float GetLearnedQInfluence()

    {

        return GetLearnedQInfluenceForRound(CurrentRound);

    }



    public static string GetQKey(BossMoveLearningState state, BossMoveLearningAction action)

    {

        return $"{state}:{action}";

    }



    public static float GetCounterStrength()

    {

        return GetCounterStrengthForRound(CurrentRound);

    }



    public static float GetCounterStrengthForRound(int round)

    {

        var clampedRound = Mathf.Max(1, round);

        var index = Mathf.Min(clampedRound - 1, CounterStrengthByRound.Length - 1);

        return CounterStrengthByRound[index];

    }



    public static bool HasRunCompleteSummary => RunRoundHistory.Count > 0;



    public static void RecordRoundStartSnapshot(
        int baseMaxHealth,
        float baseMoveSpeed,
        float defaultAttackMin,
        float defaultAttackMax)
    {
        UpsertRunRoundSnapshot(BuildRunRoundSnapshot(
            CurrentRound,
            baseMaxHealth,
            baseMoveSpeed,
            defaultAttackMin,
            defaultAttackMax,
            GetBlendedLearningProfile(DefaultLearnedProfileWeight)));
    }



    public static void RecordRoundEndSnapshot(
        int baseMaxHealth,
        float baseMoveSpeed,
        float defaultAttackMin,
        float defaultAttackMax)
    {
        UpsertRunRoundSnapshot(BuildRunRoundSnapshot(
            CurrentRound,
            baseMaxHealth,
            baseMoveSpeed,
            defaultAttackMin,
            defaultAttackMax,
            GetBlendedLearningProfile(DefaultLearnedProfileWeight)));
    }



    public static string BuildRunCompleteFullSummary()
    {
        return string.Join(
            "\n\n",
            "[ 보스 스펙 ]\n" + BuildRunCompleteSpecSummary(),
            "[ 공격 가중치 ]\n" + BuildRunCompleteAttackWeightSummary(),
            "[ 이동 가중치 ]\n" + BuildRunCompleteMovementWeightSummary());
    }



    public static string BuildRunCompleteSpecSummary()
    {
        var lines = new List<string>
        {
            "5라운드 동안 보스 스펙이 이렇게 변했습니다.",
            ""
        };

        AppendProgressionLine(lines, "최대 HP", snapshot => snapshot.MaxHealth.ToString());
        AppendProgressionLine(lines, "이동 속도", snapshot => $"{snapshot.MoveSpeed:0.#}");
        AppendProgressionLine(
            lines,
            "공격 간격",
            snapshot => $"{snapshot.AttackIntervalMin:0.#}~{snapshot.AttackIntervalMax:0.#}초");
        AppendProgressionLine(
            lines,
            "대응 강도",
            snapshot => $"{snapshot.CounterStrength * 100f:0}%");

        return string.Join("\n", lines);
    }



    public static string BuildRunCompleteAttackWeightSummary()
    {
        var lines = new List<string>
        {
            "거리별 공격 가중치(기본 + 학습 보너스) 변화입니다.",
            ""
        };

        if (RunRoundHistory.Count == 0)
        {
            lines.Add("기록 없음");
            return string.Join("\n", lines);
        }

        AppendAttackDistanceSection(lines, "근거리", snapshot => snapshot.CloseAttackWeights);
        AppendAttackDistanceSection(lines, "중거리", snapshot => snapshot.MiddleAttackWeights);
        AppendAttackDistanceSection(lines, "원거리", snapshot => snapshot.FarAttackWeights);

        return string.Join("\n", lines);
    }



    public static string BuildRunCompleteMovementWeightSummary()
    {
        var lines = new List<string>
        {
            "근거리·지상 기준 이동 선택 가중치(Q + 패턴 바이어스) 변화입니다.",
            ""
        };

        AppendProgressionLine(lines, "접근", snapshot => FormatWeight(snapshot.MovementWeights[0]));
        AppendProgressionLine(lines, "대기", snapshot => FormatWeight(snapshot.MovementWeights[1]));
        AppendProgressionLine(lines, "후퇴", snapshot => FormatWeight(snapshot.MovementWeights[2]));
        AppendProgressionLine(lines, "중거리 유지", snapshot => FormatWeight(snapshot.MovementWeights[3]));
        AppendProgressionLine(lines, "유인", snapshot => FormatWeight(snapshot.MovementWeights[4]));

        return string.Join("\n", lines);
    }



    private static RunRoundSnapshot BuildRunRoundSnapshot(
        int round,
        int baseMaxHealth,
        float baseMoveSpeed,
        float defaultAttackMin,
        float defaultAttackMax,
        PlayerBehaviorProfile blendedProfile)
    {
        var attackBonuses = ComputeAttackLearningBonuses(blendedProfile, round);
        var movementWeights = ComputeMovementSelectionWeights(blendedProfile, round);

        return new RunRoundSnapshot
        {
            Round = round,
            MaxHealth = GetEffectiveBossMaxHealth(baseMaxHealth),
            MoveSpeed = GetBossMoveSpeedForRound(round, BonusMaxHealth),
            AttackIntervalMin = GetAttackIntervalMinForRound(defaultAttackMin, round, BonusMaxHealth),
            AttackIntervalMax = GetAttackIntervalMaxForRound(defaultAttackMax, round, BonusMaxHealth),
            CounterStrength = GetCounterStrengthForRound(round),
            CloseAttackWeights = CombineAttackWeights(SummaryCloseBaseWeights, attackBonuses),
            MiddleAttackWeights = CombineAttackWeights(SummaryMiddleBaseWeights, attackBonuses),
            FarAttackWeights = CombineAttackWeights(SummaryFarBaseWeights, attackBonuses),
            MovementWeights = movementWeights
        };
    }



    private static float[] CombineAttackWeights(float[] baseWeights, float[] learningBonuses)
    {
        var combined = new float[SummaryAttackCommandCount];
        for (var i = 0; i < SummaryAttackCommandCount; i++)
        {
            combined[i] = baseWeights[i] + learningBonuses[i];
        }

        return combined;
    }



    private static void UpsertRunRoundSnapshot(RunRoundSnapshot snapshot)
    {
        for (var i = 0; i < RunRoundHistory.Count; i++)
        {
            if (RunRoundHistory[i].Round != snapshot.Round)
            {
                continue;
            }

            RunRoundHistory[i] = snapshot;
            return;
        }

        RunRoundHistory.Add(snapshot);
        RunRoundHistory.Sort((a, b) => a.Round.CompareTo(b.Round));
    }



    private static void AppendProgressionLine(
        List<string> lines,
        string label,
        System.Func<RunRoundSnapshot, string> valueSelector)
    {
        if (RunRoundHistory.Count == 0)
        {
            lines.Add($"· {label} : 기록 없음");
            return;
        }

        var values = new List<string>(RunRoundHistory.Count);
        foreach (var snapshot in RunRoundHistory)
        {
            values.Add(valueSelector(snapshot));
        }

        lines.Add($"· {label}");
        lines.Add($"  {string.Join("  →  ", values)}");
        lines.Add("");
    }



    private static void AppendAttackDistanceSection(
        List<string> lines,
        string zoneLabel,
        System.Func<RunRoundSnapshot, float[]> weightSelector)
    {
        lines.Add($"[{zoneLabel}]");

        for (var i = 0; i < SummaryAttackCommandLabels.Length; i++)
        {
            var commandIndex = i;
            AppendProgressionLine(
                lines,
                SummaryAttackCommandLabels[i],
                snapshot => FormatWeight(weightSelector(snapshot)[commandIndex]));
        }
    }



    private static string FormatWeight(float value)
    {
        return value <= 0.001f ? "0" : $"{value:0.#}";
    }



    private static float[] ComputeAttackLearningBonuses(PlayerBehaviorProfile profile, int round)
    {
        var rawBonuses = new float[6];
        var closeThreat = profile.CloseMeleeRate;
        var farThreat = profile.FarShootRate;

        AddSummaryLearningBonus(rawBonuses, 4, closeThreat * SummaryCloseMeleeCounterBonus);
        AddSummaryLearningBonus(rawBonuses, 1, closeThreat * SummaryCloseMeleeCounterBonus * 0.6f);
        AddSummaryLearningBonus(rawBonuses, 0, farThreat * SummaryFarShootCounterDashBonus);
        AddSummaryLearningBonus(rawBonuses, 2, farThreat * SummaryFarShootCounterLaserBonus);
        AddSummaryLearningBonus(rawBonuses, 5, profile.AirAttackSuccessRate * SummaryAirAttackCounterBonus);
        AddSummaryLearningBonus(rawBonuses, 3, profile.AirAttackSuccessRate * SummaryAirAttackCounterBonus * 0.5f);
        AddSummaryLearningBonus(rawBonuses, 0, profile.DashAfterHitRate * SummaryDashAfterHitCounterBonus);
        AddSummaryLearningBonus(rawBonuses, 3, profile.DashAfterHitRate * SummaryDashAfterHitCounterBonus * 0.5f);
        AddSummaryLearningBonus(rawBonuses, 4, profile.MeleeAfterHitRate * SummaryMeleeAfterHitCounterBonus);
        AddSummaryLearningBonus(rawBonuses, 5, profile.MeleeAfterHitRate * SummaryMeleeAfterHitCounterBonus * 0.5f);
        AddSummaryLearningBonus(rawBonuses, 1, profile.CrouchRate * SummaryCrouchCounterJumpBonus);

        var counterStrength = GetCounterStrengthForRound(round);
        var appliedBonuses = new float[6];
        for (var i = 0; i < appliedBonuses.Length; i++)
        {
            var cappedBonus = Mathf.Min(rawBonuses[i], SummaryMaxLearningBonusPerCommand);
            appliedBonuses[i] = cappedBonus * counterStrength;
        }

        return appliedBonuses;
    }



    private static void AddSummaryLearningBonus(float[] bonuses, int commandIndex, float bonus)
    {
        if (commandIndex < 0 || commandIndex >= bonuses.Length)
        {
            return;
        }

        bonuses[commandIndex] += Mathf.Max(0f, bonus);
    }



    private static float[] ComputeMovementSelectionWeights(PlayerBehaviorProfile profile, int round)
    {
        const BossMoveLearningState referenceState = BossMoveLearningState.CloseGround;
        var actions = new[]
        {
            BossMoveLearningAction.MoveToward,
            BossMoveLearningAction.Hold,
            BossMoveLearningAction.MoveAway,
            BossMoveLearningAction.KeepMiddleRange,
            BossMoveLearningAction.BaitApproach
        };

        var weights = new float[actions.Length];
        for (var i = 0; i < actions.Length; i++)
        {
            weights[i] = GetLearnedQForRound(referenceState, actions[i], round)
                + ComputeProfileMovementBias(referenceState, actions[i], profile, round);
        }

        return weights;
    }



    private static float GetLearnedQForRound(BossMoveLearningState state, BossMoveLearningAction action, int round)
    {
        var key = GetQKey(state, action);
        if (!LearnedQTable.TryGetValue(key, out var value))
        {
            return 0f;
        }

        return value * GetLearnedQInfluenceForRound(round);
    }



    private static float GetLearnedQInfluenceForRound(int round)
    {
        if (MaxRounds <= 1)
        {
            return 1f;
        }

        if (round <= 2)
        {
            return 0f;
        }

        var progress = (round - 2f) / (MaxRounds - 2f);
        return Mathf.Lerp(0f, 1f, Mathf.Clamp01(progress));
    }



    private static float ComputeProfileMovementBias(
        BossMoveLearningState state,
        BossMoveLearningAction action,
        PlayerBehaviorProfile profile,
        int round)
    {
        var counterStrength = GetCounterStrengthForRound(round) * SummaryProfileBiasStrength;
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



    // 라운드 시작 브리핑 UI용. useComparisonFormat=false면 기본 스펙만, true면 직전 라운드 → 현재 라운드 비교.
    public static string BuildRoundStartBriefing(
        int baseMaxHealth,
        float baseMoveSpeed,
        float defaultAttackMin = 3f,
        float defaultAttackMax = 7f,
        bool useComparisonFormat = true)
    {
        var round = CurrentRound;
        var previousRound = Mathf.Max(1, round - 1);
        var previousBonusMaxHealth = round > 1 ? _bonusMaxHealthAtPreviousRoundStart : 0;
        var currentBonusMaxHealth = BonusMaxHealth;

        var previousMaxHealth = Mathf.Max(1, baseMaxHealth + previousBonusMaxHealth);
        var currentMaxHealth = GetEffectiveBossMaxHealth(baseMaxHealth);

        var previousEffectiveMove = GetBossMoveSpeedForRound(previousRound, previousBonusMaxHealth);
        var currentEffectiveMove = GetBossMoveSpeedForRound(round, currentBonusMaxHealth);

        var previousAttackMin = GetAttackIntervalMinForRound(defaultAttackMin, previousRound, previousBonusMaxHealth);
        var previousAttackMax = GetAttackIntervalMaxForRound(defaultAttackMax, previousRound, previousBonusMaxHealth);
        var currentAttackMin = GetAttackIntervalMinForRound(defaultAttackMin, round, currentBonusMaxHealth);
        var currentAttackMax = GetAttackIntervalMaxForRound(defaultAttackMax, round, currentBonusMaxHealth);

        var previousCounter = GetCounterStrengthForRound(previousRound);
        var currentCounter = GetCounterStrengthForRound(round);

        var lines = new List<string>();

        if (useComparisonFormat)
        {
            lines.Add(FormatCompareLine("최대 HP", FormatHealthCurrent(previousMaxHealth, baseMaxHealth), FormatHealthCurrent(currentMaxHealth, baseMaxHealth)));
            lines.Add(FormatCompareLine("이동 속도", FormatMoveSpeed(previousEffectiveMove), FormatMoveSpeed(currentEffectiveMove)));
            lines.Add(FormatCompareLine("공격 간격", FormatAttackInterval(previousAttackMin, previousAttackMax), FormatAttackInterval(currentAttackMin, currentAttackMax)));
            lines.Add(FormatCompareLine("대응 강도", FormatPercent(previousCounter), FormatPercent(currentCounter)));
        }
        else
        {
            lines.Add(FormatBaseLine("최대 HP", FormatHealthCurrent(currentMaxHealth, baseMaxHealth)));
            lines.Add(FormatBaseLine("이동 속도", FormatMoveSpeed(currentEffectiveMove)));
            lines.Add(FormatBaseLine("공격 간격", FormatAttackInterval(currentAttackMin, currentAttackMax)));
            lines.Add(FormatBaseLine("대응 강도", FormatPercent(currentCounter)));
        }

        lines.Add("");
        lines.Add("[ 패턴 학습 ]");
        lines.Add(BuildRoundStartLearningSection(round));

        if (round >= 3)
        {
            lines.Add("");
            lines.Add("※ 라운드 3+ : 이동 속도 4 이상, 공격 간격 3~6초 제한");
        }

        return string.Join("\n", lines);
    }

    private static string FormatBaseLine(string label, string value)
    {
        return $"· {label} : {value}";
    }

    private static string FormatCompareLine(string label, string baseValue, string currentValue)
    {
        return $"· {label} : {baseValue}  →  {currentValue}";
    }

    private static string FormatHealthCurrent(int current, int baseHp)
    {
        if (current <= baseHp)
        {
            return current.ToString();
        }

        return $"{current} (+{current - baseHp})";
    }

    private static string FormatMoveSpeed(float speed)
    {
        return $"{speed:0.#}";
    }

    private static string FormatAttackInterval(float min, float max)
    {
        return $"{min:0.#}~{max:0.#}초";
    }

    private static string FormatPercent(float value)
    {
        return $"{value * 100f:0}%";
    }

    private static string BuildRoundStartLearningSection(int round)
    {
        var blended = GetBlendedLearningProfile();
        var primaryThreat = blended.GetPrimaryThreat();

        if (round <= 1 && BonusMaxHealth <= 0 && string.IsNullOrEmpty(LastCounterSummary) && primaryThreat == "관찰 중")
        {
            return "· 없음 (첫 전투 — 플레이 패턴을 수집합니다)";
        }

        var sectionLines = new List<string>
        {
            $"· 분석 중인 성향: {blended.GetDominantStyle()}",
            $"· 공격 거리: {blended.GetRangeStyleBreakdown()}",
            $"· 플레이 스타일: {blended.GetPostureStyle()}",
            $"· 위협 추정: {primaryThreat}"
        };

        if (!string.IsNullOrEmpty(LastCounterSummary))
        {
            sectionLines.Add($"· {LastCounterSummary}");
        }

        return string.Join("\n", sectionLines);
    }



    // 다음 라운드 전환 UI용: 라운드 간 보스 변화 요약 텍스트.
    public static string BuildNextRoundChangeSummary()

    {

        var nextRound = Mathf.Min(CurrentRound + 1, MaxRounds);

        var currentCounter = GetCounterStrengthForRound(CurrentRound);

        var nextCounter = GetCounterStrengthForRound(nextRound);

        var currentMoveSpeed = GetBossMoveSpeedForRound(CurrentRound);
        var nextMoveSpeed = GetBossMoveSpeedForRound(nextRound);

        const float defaultAttackMin = 3f;

        const float defaultAttackMax = 7f;

        var attackMin = GetAttackIntervalMinForRound(defaultAttackMin, nextRound);

        var attackMax = GetAttackIntervalMaxForRound(defaultAttackMax, nextRound);



        var lines = new List<string>

        {

            $"다음 라운드({nextRound}/{MaxRounds})에서 보스가 이렇게 바뀝니다:",

            string.Empty,

            "[ 패턴 학습 ]",

            "· 이번 전투의 플레이 데이터가 누적 학습에 저장되었습니다.",

            "· 거리별 이동(Q-learning)과 공격 선택 가중치가 업데이트됩니다."

        };



        if (!string.IsNullOrEmpty(LastCounterSummary))

        {

            lines.Add($"· {LastCounterSummary}");

        }



        if (nextCounter > currentCounter + 0.001f)

        {

            lines.Add($"· 대응 강도: {currentCounter * 100f:0}% → {nextCounter * 100f:0}%");

        }



        lines.Add(string.Empty);

        lines.Add("[ 스탯·템포 ]");



        if (BonusMaxHealth > 0)

        {

            lines.Add($"· 추가 최대 HP: +{BonusMaxHealth} (누적 보너스)");

        }

        else

        {

            lines.Add("· 추가 최대 HP: 없음 (승리 여유 HP가 많을수록 증가)");

        }



        if (Mathf.Abs(nextMoveSpeed - currentMoveSpeed) > 0.001f)
        {
            lines.Add($"· 이동 속도: {FormatMoveSpeed(currentMoveSpeed)} → {FormatMoveSpeed(nextMoveSpeed)}");
        }
        else
        {
            lines.Add($"· 이동 속도: {FormatMoveSpeed(nextMoveSpeed)}");
        }

        lines.Add($"· 공격 간격: {attackMin:0.#}~{attackMax:0.#}초");

        lines.Add(BuildLastRoundAttackAdaptationLine());



        if (nextRound >= 3 && CurrentRound < 3)

        {

            lines.Add(string.Empty);

            lines.Add("[ 라운드 3+ 규칙 적용 ]");

            lines.Add("· 이동 속도 최소 4");

            lines.Add("· 공격 간격 3~6초로 제한");

        }



        return string.Join("\n", lines);

    }



    // 누적 학습 프로필 + 현재 라운드 실시간 프로필을 섞어 1라운드부터 AI에 반영.
    public static PlayerBehaviorProfile GetBlendedLearningProfile(float learnedWeight = DefaultLearnedProfileWeight)

    {

        var profile = new PlayerBehaviorProfile();

        profile.BlendFrom(LearnedProfile, 1f);



        var current = PlayerBehaviorTracker.Active?.CurrentRoundProfile;

        if (current != null)

        {

            profile.BlendFrom(current, 1f - Mathf.Clamp01(learnedWeight));

        }



        return profile;

    }



    public static float GetRoundProfileWeight()

    {

        var momentumWeight = ProfileMomentum;

        var roundProgress = MaxRounds <= 1 ? 1f : (CurrentRound - 1f) / (MaxRounds - 1f);

        var recentRoundBoost = Mathf.Lerp(0.40f, 0.50f, Mathf.Clamp01(roundProgress));

        return Mathf.Min(momentumWeight, recentRoundBoost);

    }



    // 공격 피해는 이동 Q와 분리한다. 공격 성공 ≠ 올바른 이동이라 MoveToward 과대 학습을 유발함.
    public static void NotifyBossDamaged(int damage)

    {

    }



    public static void NotifyPlayerDamaged(int damage)

    {

    }



    public static void ResetRoundCombatTracking()

    {

        _slingshotDashAttackActive = false;

        _slingshotDashHitThisAttack = false;

        _slingshotDashUseCountThisRound = 0;

        _slingshotDashDodgeCountThisRound = 0;

        _jumpSlamAttackActive = false;

        _jumpSlamHitThisAttack = false;

        _jumpSlamUseCountThisRound = 0;

        _jumpSlamDodgeCountThisRound = 0;

        _crouchLaserAttackActive = false;

        _crouchLaserHitThisAttack = false;

        _crouchLaserUseCountThisRound = 0;

        _crouchLaserDodgeCountThisRound = 0;

        _repeatedJumpSlamAttackActive = false;

        _repeatedJumpSlamHitThisAttack = false;

        _repeatedJumpSlamUseCountThisRound = 0;

        _repeatedJumpSlamDodgeCountThisRound = 0;

        _meleeSlash5AttackActive = false;

        _meleeSlash5HitThisAttack = false;

        _meleeSlash5UseCountThisRound = 0;

        _meleeSlash5DodgeCountThisRound = 0;

        _meleeSlash6AttackActive = false;

        _meleeSlash6HitThisAttack = false;

        _meleeSlash6UseCountThisRound = 0;

        _meleeSlash6DodgeCountThisRound = 0;

    }



    public static void RecordBossBodyContactHit()

    {

        if (_slingshotDashAttackActive)

        {

            _slingshotDashHitThisAttack = true;

        }

        if (_repeatedJumpSlamAttackActive)

        {

            _repeatedJumpSlamHitThisAttack = true;

        }

    }



    public static void RecordJumpSlamHit()

    {

        if (_jumpSlamAttackActive)

        {

            _jumpSlamHitThisAttack = true;

        }

    }



    public static void RecordCrouchLaserHit()

    {

        if (_crouchLaserAttackActive)

        {

            _crouchLaserHitThisAttack = true;

        }

    }



    public static void RecordMeleeSlashHit(bool isAntiAirSlash)

    {

        if (isAntiAirSlash)

        {

            if (_meleeSlash6AttackActive)

            {

                _meleeSlash6HitThisAttack = true;

            }

            return;

        }

        if (_meleeSlash5AttackActive)

        {

            _meleeSlash5HitThisAttack = true;

        }

    }



    private static void FinalizeActiveAttacksForRoundComplete()

    {

        if (_slingshotDashAttackActive)

        {

            EndSlingshotDashAttack();

        }

        if (_crouchLaserAttackActive)

        {

            EndCrouchLaserAttack();

        }

        if (_jumpSlamAttackActive)

        {

            EndJumpSlamAttack();

        }

        if (_repeatedJumpSlamAttackActive)

        {

            EndRepeatedJumpSlamAttack();

        }

        if (_meleeSlash5AttackActive)

        {

            EndMeleeSlashAttack(false);

        }

        if (_meleeSlash6AttackActive)

        {

            EndMeleeSlashAttack(true);

        }

    }



    public static void BeginSlingshotDashAttack()

    {

        _slingshotDashAttackActive = true;

        _slingshotDashHitThisAttack = false;

        _slingshotDashUseCountThisRound++;

    }



    public static void EndSlingshotDashAttack()

    {

        if (_slingshotDashAttackActive && !_slingshotDashHitThisAttack)

        {

            _slingshotDashDodgeCountThisRound++;

        }

        _slingshotDashAttackActive = false;

        _slingshotDashHitThisAttack = false;

    }



    public static float GetSlingshotDashSpeedBonus()

    {

        return _slingshotDashSpeedBonus;

    }



    public static float GetSlingshotDashDurationBonus()

    {

        return _slingshotDashDurationBonus;

    }



    public static void BeginCrouchLaserAttack()

    {

        _crouchLaserAttackActive = true;

        _crouchLaserHitThisAttack = false;

        _crouchLaserUseCountThisRound++;

    }



    public static void EndCrouchLaserAttack()

    {

        if (_crouchLaserAttackActive && !_crouchLaserHitThisAttack)

        {

            _crouchLaserDodgeCountThisRound++;

        }

        _crouchLaserAttackActive = false;

        _crouchLaserHitThisAttack = false;

    }



    public static float GetCrouchLaserChargeDuration(float baseChargeDuration)

    {

        return Mathf.Max(MinCrouchLaserChargeDuration, baseChargeDuration - _crouchLaserChargeDurationReduction);

    }



    public static void BeginJumpSlamAttack()

    {

        _jumpSlamAttackActive = true;

        _jumpSlamHitThisAttack = false;

        _jumpSlamUseCountThisRound++;

    }



    public static void EndJumpSlamAttack()

    {

        if (_jumpSlamAttackActive && !_jumpSlamHitThisAttack)

        {

            _jumpSlamDodgeCountThisRound++;

        }

        _jumpSlamAttackActive = false;

        _jumpSlamHitThisAttack = false;

    }



    public static float GetJumpSlamFallSpeed(float baseFallSpeed)

    {

        return Mathf.Max(MinJumpSlamFallSpeed, baseFallSpeed + _jumpSlamFallSpeedBonus);

    }



    public static int GetJumpSlamSpikesPerSideBonus()

    {

        return _jumpSlamSpikesPerSideBonus;

    }



    public static void BeginRepeatedJumpSlamAttack()

    {

        _repeatedJumpSlamAttackActive = true;

        _repeatedJumpSlamHitThisAttack = false;

        _repeatedJumpSlamUseCountThisRound++;

    }



    public static void EndRepeatedJumpSlamAttack()

    {

        if (_repeatedJumpSlamAttackActive && !_repeatedJumpSlamHitThisAttack)

        {

            _repeatedJumpSlamDodgeCountThisRound++;

        }

        _repeatedJumpSlamAttackActive = false;

        _repeatedJumpSlamHitThisAttack = false;

    }



    public static float GetRepeatedJumpSlamLandingPauseDuration(float baseLandingPauseDuration)

    {

        return Mathf.Max(

            MinRepeatedJumpSlamLandingPauseDuration,

            baseLandingPauseDuration - _repeatedJumpSlamLandingPauseReduction);

    }



    public static int GetRepeatedJumpSlamJumpCountBonus()

    {

        return _repeatedJumpSlamJumpCountBonus;

    }



    public static void BeginMeleeSlashAttack(bool isAntiAirSlash)

    {

        if (isAntiAirSlash)

        {

            _meleeSlash6AttackActive = true;

            _meleeSlash6HitThisAttack = false;

            _meleeSlash6UseCountThisRound++;

            return;

        }

        _meleeSlash5AttackActive = true;

        _meleeSlash5HitThisAttack = false;

        _meleeSlash5UseCountThisRound++;

    }



    public static void EndMeleeSlashAttack(bool isAntiAirSlash)

    {

        if (isAntiAirSlash)

        {

            if (_meleeSlash6AttackActive && !_meleeSlash6HitThisAttack)

            {

                _meleeSlash6DodgeCountThisRound++;

            }

            _meleeSlash6AttackActive = false;

            _meleeSlash6HitThisAttack = false;

            return;

        }

        if (_meleeSlash5AttackActive && !_meleeSlash5HitThisAttack)

        {

            _meleeSlash5DodgeCountThisRound++;

        }

        _meleeSlash5AttackActive = false;

        _meleeSlash5HitThisAttack = false;

    }



    public static float GetMeleeSlashWarningDuration(float baseWarningDuration, bool isAntiAirSlash)

    {

        var reduction = isAntiAirSlash

            ? _meleeSlash6WarningDurationReduction

            : _meleeSlash5WarningDurationReduction;

        return Mathf.Max(MinMeleeSlashWarningDuration, baseWarningDuration - reduction);

    }



    private static void ApplyAttackAdaptationFromRound()

    {

        _lastRoundHadAttackAdaptation = false;

        FinalizeActiveAttacksForRoundComplete();

        TryApplySlingshotDashBonus();

        TryApplyCrouchLaserBonus();

        TryApplyJumpSlamBonus();

        TryApplyRepeatedJumpSlamBonus();

        TryApplyMeleeSlash5Bonus();

        TryApplyMeleeSlash6Bonus();

    }



    private static string BuildLastRoundAttackAdaptationLine()

    {

        if (!_lastRoundHadAttackAdaptation)

        {

            return "· 플레이어가 회피한 공격 강화: 없음";

        }

        return "· 플레이어가 회피한 공격들이 강화되었습니다.";

    }



    private static bool WasCommandRoundPerfect(int useCount, int dodgeCount)

    {

        return useCount > 0 && dodgeCount == useCount;

    }



    private static void TryApplySlingshotDashBonus()

    {

        if (!WasCommandRoundPerfect(_slingshotDashUseCountThisRound, _slingshotDashDodgeCountThisRound))

        {

            return;

        }

        _slingshotDashSpeedBonus += SlingshotDashSpeedBonusPerRound;

        _slingshotDashDurationBonus += SlingshotDashDurationBonusPerRound;

        _lastRoundHadAttackAdaptation = true;

    }



    private static void TryApplyCrouchLaserBonus()

    {

        if (!WasCommandRoundPerfect(_crouchLaserUseCountThisRound, _crouchLaserDodgeCountThisRound))

        {

            return;

        }

        _crouchLaserChargeDurationReduction += CrouchLaserChargeDurationReductionPerRound;

        _lastRoundHadAttackAdaptation = true;

    }



    private static void TryApplyJumpSlamBonus()

    {

        if (!WasCommandRoundPerfect(_jumpSlamUseCountThisRound, _jumpSlamDodgeCountThisRound))

        {

            return;

        }

        _jumpSlamFallSpeedBonus += JumpSlamFallSpeedBonusPerRound;

        _jumpSlamSpikesPerSideBonus += JumpSlamSpikesPerSideBonusPerRound;

        _lastRoundHadAttackAdaptation = true;

    }



    private static void TryApplyRepeatedJumpSlamBonus()

    {

        if (!WasCommandRoundPerfect(_repeatedJumpSlamUseCountThisRound, _repeatedJumpSlamDodgeCountThisRound))

        {

            return;

        }

        _repeatedJumpSlamLandingPauseReduction += RepeatedJumpSlamLandingPauseReductionPerRound;

        _repeatedJumpSlamPerfectRoundProgress++;

        while (_repeatedJumpSlamPerfectRoundProgress >= RepeatedJumpSlamPerfectRoundsPerJumpCountBonus)

        {

            _repeatedJumpSlamPerfectRoundProgress -= RepeatedJumpSlamPerfectRoundsPerJumpCountBonus;

            _repeatedJumpSlamJumpCountBonus++;

        }

        _lastRoundHadAttackAdaptation = true;

    }



    private static void TryApplyMeleeSlash5Bonus()

    {

        if (!WasCommandRoundPerfect(_meleeSlash5UseCountThisRound, _meleeSlash5DodgeCountThisRound))

        {

            return;

        }

        _meleeSlash5WarningDurationReduction += MeleeSlashWarningDurationReductionPerRound;

        _lastRoundHadAttackAdaptation = true;

    }



    private static void TryApplyMeleeSlash6Bonus()

    {

        if (!WasCommandRoundPerfect(_meleeSlash6UseCountThisRound, _meleeSlash6DodgeCountThisRound))

        {

            return;

        }

        _meleeSlash6WarningDurationReduction += MeleeSlashWarningDurationReductionPerRound;

        _lastRoundHadAttackAdaptation = true;

    }



    private static void ResetAttackAdaptationBonuses()

    {

        _slingshotDashSpeedBonus = 0f;

        _slingshotDashDurationBonus = 0f;

        _crouchLaserChargeDurationReduction = 0f;

        _jumpSlamFallSpeedBonus = 0f;

        _jumpSlamSpikesPerSideBonus = 0;

        _repeatedJumpSlamLandingPauseReduction = 0f;

        _repeatedJumpSlamJumpCountBonus = 0;

        _repeatedJumpSlamPerfectRoundProgress = 0;

        _meleeSlash5WarningDurationReduction = 0f;

        _meleeSlash6WarningDurationReduction = 0f;

        _lastRoundHadAttackAdaptation = false;

    }



    // NotifyPlayerDeath: 플레이어 사망 시 호출. 진행 중인 이동 보상 초기화·BonusMaxHealth -10.
    // 이번 라운드 프로필·Q-table 부분 병합은 BossRoundManager.SavePartialRoundLearning()에서 처리.
    public static void NotifyPlayerDeath()

    {

        PendingMovementReward = 0f;

        ApplyDefeatHealthPenalty();

    }



    public static float ConsumeMovementReward()

    {

        var reward = PendingMovementReward;

        PendingMovementReward = 0f;

        return reward;

    }



    private static void AddMovementReward(float reward)

    {

        PendingMovementReward += reward;

    }



    private static float GetQTableBlendWeight()

    {

        if (MaxRounds <= 1)

        {

            return QTableMomentumRound5;

        }



        var progress = (CurrentRound - 1f) / (MaxRounds - 1f);

        return Mathf.Lerp(QTableMomentumRound1, QTableMomentumRound5, Mathf.Clamp01(progress));

    }



    private static void BlendQTable(Dictionary<string, float> roundQTable, float blendWeight)

    {

        if (roundQTable == null)

        {

            return;

        }



        foreach (var pair in roundQTable)

        {

            LearnedQTable.TryGetValue(pair.Key, out var learnedValue);

            LearnedQTable[pair.Key] = learnedValue * (1f - blendWeight) + pair.Value * blendWeight;

        }

    }



    // 라운드 전환 시 이동 Q를 0 쪽으로 당겨 한 라운드 편향(Hold/Approach)이 다음 라운드에 고착되지 않게 한다.
    private static void DampenLearnedMovementQ(float retention)

    {

        if (LearnedQTable.Count == 0)

        {

            return;

        }

        var keys = new List<string>(LearnedQTable.Keys);

        for (int i = 0; i < keys.Count; i++)

        {

            LearnedQTable[keys[i]] *= retention;

        }

    }



    private static string BuildCounterSummary()

    {

        var profile = LearnedProfile;

        var style = profile.GetDominantStyle();

        var threat = profile.GetPrimaryThreat();



        switch (threat)

        {

            case "근접 러시":

                return $"{style} 플레이어 감지 → 돌진·근접 카운터 강화";

            case "원거리 견제":

                return $"{style} 플레이어 감지 → 접근·레이저 카운터 강화";

            case "공중 압박":

                return $"{style} 플레이어 감지 → 대공·연속 점프 카운터 강화";

            case "회피 후 반격":

                return $"{style} 플레이어 감지 → 유인·선제 공격 강화";

            case "피격 후 근접":

                return $"{style} 플레이어 감지 → 선제 타격·압박 강화";

            default:

                return "플레이어 패턴 관찰 중";

        }

    }

}


