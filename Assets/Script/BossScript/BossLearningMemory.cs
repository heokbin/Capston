using System.Collections.Generic;
using UnityEngine;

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
    MoveToward,
    Hold,
    MoveAway,
    KeepMiddleRange,
    BaitApproach
}

public class PlayerBehaviorProfile
{
    public float CloseMeleeRate;
    public float FarShootRate;
    public float AirAttackSuccessRate;
    public float DashAfterHitRate;
    public float JumpAfterHitRate;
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
        AirAttackSuccessRate = AirAttackSuccessRate * currentWeight + other.AirAttackSuccessRate * otherWeight;
        DashAfterHitRate = DashAfterHitRate * currentWeight + other.DashAfterHitRate * otherWeight;
        JumpAfterHitRate = JumpAfterHitRate * currentWeight + other.JumpAfterHitRate * otherWeight;
        CrouchRate = CrouchRate * currentWeight + other.CrouchRate * otherWeight;
        AggressiveScore = AggressiveScore * currentWeight + other.AggressiveScore * otherWeight;
        DefensiveScore = DefensiveScore * currentWeight + other.DefensiveScore * otherWeight;
        GroundScore = GroundScore * currentWeight + other.GroundScore * otherWeight;
        AerialScore = AerialScore * currentWeight + other.AerialScore * otherWeight;
    }

    public string GetDominantStyle()
    {
        var attackText = AggressiveScore >= DefensiveScore ? "공격형" : "방어형";
        var heightText = AerialScore >= GroundScore ? "공중" : "지상";
        return $"{heightText}-{attackText}";
    }
}

public static class BossLearningMemory
{
    public const int MaxRounds = 5;

    private const float ProfileRoundWeight = 0.35f;
    private const float QTableRoundWeight = 0.25f;

    private static readonly Dictionary<string, float> LearnedQTable = new Dictionary<string, float>();

    public static int CurrentRound { get; private set; } = 1;
    public static PlayerBehaviorProfile LearnedProfile { get; } = new PlayerBehaviorProfile();
    public static float PendingMovementReward { get; private set; }

    public static void ResetRun()
    {
        CurrentRound = 1;
        PendingMovementReward = 0f;
        LearnedQTable.Clear();
        LearnedProfile.BlendFrom(new PlayerBehaviorProfile(), 1f);
    }

    public static void AdvanceRound()
    {
        CurrentRound = Mathf.Clamp(CurrentRound + 1, 1, MaxRounds);
        PendingMovementReward = 0f;
    }

    public static void CompleteRound(PlayerBehaviorProfile roundProfile, Dictionary<string, float> roundQTable)
    {
        LearnedProfile.BlendFrom(roundProfile, ProfileRoundWeight);
        BlendQTable(roundQTable);
        PendingMovementReward = 0f;
    }

    public static float GetLearnedQ(BossMoveLearningState state, BossMoveLearningAction action)
    {
        var key = GetQKey(state, action);
        return LearnedQTable.TryGetValue(key, out var value) ? value : 0f;
    }

    public static string GetQKey(BossMoveLearningState state, BossMoveLearningAction action)
    {
        return $"{state}:{action}";
    }

    public static void NotifyBossDamaged(int damage)
    {
        AddMovementReward(-1.5f * Mathf.Max(1, damage));
    }

    public static void NotifyPlayerDamaged(int damage)
    {
        AddMovementReward(2f * Mathf.Max(1, damage));
    }

    public static void NotifyPlayerDeath()
    {
        ResetRun();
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

    private static void BlendQTable(Dictionary<string, float> roundQTable)
    {
        if (roundQTable == null)
        {
            return;
        }

        foreach (var pair in roundQTable)
        {
            LearnedQTable.TryGetValue(pair.Key, out var learnedValue);
            LearnedQTable[pair.Key] = learnedValue * (1f - QTableRoundWeight) + pair.Value * QTableRoundWeight;
        }
    }
}
