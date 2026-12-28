// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Serialization;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Progression.Config;

/// <summary>
/// 7-rank timed skill training and multi-scroll fast-learn tuning from <c>progression.json</c> (ADR-080).
/// </summary>
public sealed class SkillTrainingConfig
{
    /// <summary>Maximum stage difference below the character for a monster kill to shorten training in singleplayer.</summary>
    public const int SingleplayerKillMaxStageGap = 5;

    /// <summary>Base rank entries for target ranks <c>1..7</c>.</summary>
    [JsonRequired, JsonInclude]
    public IReadOnlyList<SkillTrainingRankConfig> Ranks { get; internal set; } = [];

    /// <summary>Multipliers indexed by <c>trainingTier - 1</c> (<c>1.0, 2.5, 5.0</c>).</summary>
    [JsonRequired, JsonInclude]
    public IReadOnlyList<float> TierMultipliers { get; internal set; } = [1f, 2.5f, 5f];

    /// <summary>Maximum training duration in seconds after tier scaling (14 days).</summary>
    [JsonInclude]
    public int MaxDurationSeconds { get; internal set; } = 1_209_600;

    /// <summary>Maximum Diamond skip cost after tier scaling.</summary>
    [JsonInclude]
    public int MaxSkipDiamondsCap { get; internal set; } = 400;

    /// <summary>Seconds trimmed from active skill training per ordinary kill in singleplayer.</summary>
    [JsonRequired, JsonInclude]
    public int SingleplayerKillSeconds { get; internal set; } = 180;

    /// <summary>Multiplier applied to <see cref="SingleplayerKillSeconds"/> for elite or higher non-boss kills in singleplayer.</summary>
    [JsonRequired, JsonInclude]
    public int SingleplayerKillEliteFactor { get; internal set; } = 3;

    /// <summary>Multiplier applied to <see cref="SingleplayerKillSeconds"/> for boss kills in singleplayer.</summary>
    [JsonRequired, JsonInclude]
    public int SingleplayerKillBossFactor { get; internal set; } = 30;

    /// <summary>Multiplier applied to <see cref="SingleplayerKillSeconds"/> for world boss kills in singleplayer.</summary>
    [JsonRequired, JsonInclude]
    public int SingleplayerKillWorldBossFactor { get; internal set; } = 120;

    /// <summary>Validates singleplayer kill-training tuning.</summary>
    /// <exception cref="InvalidDataException">Thrown when a value is negative.</exception>
    public void Validate()
    {
        if (this.SingleplayerKillSeconds < 0)
        {
            throw new InvalidDataException("progression.json skillTraining.singleplayerKillSeconds must be >= 0.");
        }

        if (this.SingleplayerKillEliteFactor < 0)
        {
            throw new InvalidDataException("progression.json skillTraining.singleplayerKillEliteFactor must be >= 0.");
        }

        if (this.SingleplayerKillBossFactor < 0)
        {
            throw new InvalidDataException("progression.json skillTraining.singleplayerKillBossFactor must be >= 0.");
        }

        if (this.SingleplayerKillWorldBossFactor < 0)
        {
            throw new InvalidDataException("progression.json skillTraining.singleplayerKillWorldBossFactor must be >= 0.");
        }
    }

    /// <summary>
    /// Computes how many seconds a singleplayer monster kill shortens an active skill training, or <c>0</c> when the
    /// monster is more than five stages below the character.
    /// </summary>
    public long ComputeSingleplayerKillTrimSeconds(int characterStage, int monsterLevel, MonsterRank rank, bool isWorldBoss = false)
    {
        if (this.SingleplayerKillSeconds <= 0 || characterStage - monsterLevel > SingleplayerKillMaxStageGap)
        {
            return 0L;
        }

        int factor = isWorldBoss
            ? this.SingleplayerKillWorldBossFactor
            : rank == MonsterRank.Boss
                ? this.SingleplayerKillBossFactor
                : rank >= MonsterRank.Elite
                    ? this.SingleplayerKillEliteFactor
                    : 1;
        return factor <= 0 ? 0L : (long)this.SingleplayerKillSeconds * factor;
    }

    /// <summary>Resolves scaled training requirements for <paramref name="targetRank"/> and <paramref name="trainingTier"/>.</summary>
    public bool TryGetScaled(
        byte targetRank,
        byte trainingTier,
        out ulong requiredPower,
        out ulong potentialCost,
        out int durationSeconds,
        out int maxSkipDiamonds,
        out int scrollCount)
    {
        for (int i = 0; i < this.Ranks.Count; i++)
        {
            SkillTrainingRankConfig r = this.Ranks[i];
            if (r.TargetRank != targetRank)
            {
                continue;
            }

            float mult = this.GetTierMultiplier(trainingTier);
            requiredPower = ScaleUlong(r.RequiredPower, mult);
            potentialCost = ScaleUlong(r.PotentialCost, mult);
            durationSeconds = Math.Clamp((int)MathF.Round(r.DurationSeconds * mult), 1, Math.Max(1, this.MaxDurationSeconds));
            maxSkipDiamonds = Math.Clamp((int)MathF.Round(r.MaxSkipDiamonds * mult), 1, Math.Max(1, this.MaxSkipDiamondsCap));
            scrollCount = Math.Max(1, r.ScrollCount);
            return true;
        }

        requiredPower = 0UL;
        potentialCost = 0UL;
        durationSeconds = 0;
        maxSkipDiamonds = 0;
        scrollCount = 0;
        return false;
    }

    /// <summary>Computes the remaining Diamond cost to skip an active training.</summary>
    public int ComputeRemainingSkipDiamonds(byte targetRank, byte trainingTier, long remainingMs)
    {
        if (remainingMs <= 0L || !this.TryGetScaled(targetRank, trainingTier, out _, out _, out int durationSec, out int maxDiamonds, out _))
        {
            return 0;
        }

        double totalMs = Math.Max(1000.0, durationSec * 1000.0);
        double ratio = Math.Clamp(remainingMs / totalMs, 0.0, 1.0);
        return Math.Clamp((int)Math.Ceiling(maxDiamonds * ratio), 1, maxDiamonds);
    }

    private float GetTierMultiplier(byte trainingTier)
    {
        int idx = Math.Max(0, trainingTier - 1);
        return idx < this.TierMultipliers.Count ? MathF.Max(0.1f, this.TierMultipliers[idx]) : 1f;
    }

    private static ulong ScaleUlong(ulong value, float mult)
    {
        double scaled = value * (double)mult;
        return scaled >= ulong.MaxValue ? ulong.MaxValue : (ulong)Math.Round(scaled);
    }
}
