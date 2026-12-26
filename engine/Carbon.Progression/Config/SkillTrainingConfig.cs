// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Progression.Config;

/// <summary>
/// 7-rank timed skill training and multi-scroll fast-learn tuning from <c>progression.json</c> (ADR-080).
/// </summary>
public sealed class SkillTrainingConfig
{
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
