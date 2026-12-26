// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Progression.Config;

namespace Carbon.Progression.Rewards;

/// <summary>What the death of a monster, or one hit on it, pays in SM/TN (ADR-080). Evaluation allocates nothing.</summary>
public sealed class KillReward
{
    private readonly KillExperienceConfig _kill;

    /// <summary>Initializes the rule over the validated kill numbers of <c>progression.json</c>.</summary>
    public KillReward(KillExperienceConfig kill) => _kill = kill ?? throw new ArgumentNullException(nameof(kill));

    /// <summary>Computes the ranked SM/TN reward a monster pays, before the stage-difference multiplier (ADR-080).</summary>
    public ulong ComputeRankedKillReward(float monsterMaxHealth, int monsterLevel, float rankExperienceMultiplier, bool isNight)
    {
        ulong baseReward = this.ComputeBaseKillReward(monsterMaxHealth, monsterLevel, isNight);
        double scaled = baseReward * (double)rankExperienceMultiplier;
        return scaled >= ulong.MaxValue ? ulong.MaxValue : (ulong)Math.Round(scaled);
    }

    /// <summary>Scales <paramref name="baseReward"/> by the stage difference between monster and player.</summary>
    public ulong ScaleKillReward(ulong baseReward, int monsterLevel, int playerStage)
    {
        if (baseReward == 0UL)
        {
            return 0UL;
        }

        double scaled = baseReward * (double)this.GetLevelDifferenceMultiplier(monsterLevel, playerStage);
        if (scaled >= ulong.MaxValue)
        {
            return ulong.MaxValue;
        }

        return Math.Max(1UL, (ulong)Math.Round(scaled));
    }

    /// <summary>
    /// Computes incremental SM/TN reward granted by a single damaging hit (or killing blow) from a finite per-monster pool (ADR-080).
    /// </summary>
    public ulong ComputeHitReward(
        ulong totalBaseReward,
        float monsterMaxHealth,
        int monsterLevel,
        int playerStage,
        float effectiveDamage,
        bool isKilled,
        ref ulong grantedBaseReward,
        ref float pendingBaseFraction)
    {
        if (totalBaseReward == 0UL || grantedBaseReward >= totalBaseReward)
        {
            return 0UL;
        }

        ulong remainingBase = totalBaseReward - grantedBaseReward;
        if (isKilled)
        {
            grantedBaseReward = totalBaseReward;
            pendingBaseFraction = 0f;
            return this.ScaleKillReward(remainingBase, monsterLevel, playerStage);
        }

        if (effectiveDamage <= 0f || monsterMaxHealth <= 0f)
        {
            return 0UL;
        }

        float mult = this.GetLevelDifferenceMultiplier(monsterLevel, playerStage);
        if (mult <= 0f)
        {
            return 0UL;
        }

        double fraction = Math.Clamp(effectiveDamage / (double)monsterMaxHealth, 0.0, 1.0);
        double accrued = (totalBaseReward * fraction) + pendingBaseFraction;
        ulong wholeBase = (ulong)Math.Floor(accrued);
        if (wholeBase > remainingBase)
        {
            wholeBase = remainingBase;
        }

        if (wholeBase == 0UL)
        {
            pendingBaseFraction = (float)accrued;
            return 0UL;
        }

        ulong minBaseForOne = (ulong)Math.Ceiling(1.0 / mult);
        double scaledD = wholeBase * (double)mult;
        ulong scaled = scaledD >= ulong.MaxValue ? ulong.MaxValue : (ulong)Math.Round(scaledD);
        if (scaled == 0UL)
        {
            if (wholeBase < minBaseForOne)
            {
                pendingBaseFraction = (float)accrued;
                return 0UL;
            }

            scaled = 1UL;
            wholeBase = minBaseForOne;
        }

        grantedBaseReward += wholeBase;
        pendingBaseFraction = (float)Math.Max(0.0, accrued - wholeBase);
        return scaled;
    }

    /// <summary>
    /// Gets the kill experience multiplier for a <paramref name="monsterLevel"/> kill by a <paramref name="playerLevel"/> player:
    /// the stage difference, times the growth of the far stages.
    /// </summary>
    /// <param name="monsterLevel">Monster level.</param>
    /// <param name="playerLevel">Player level.</param>
    /// <returns>The multiplier.</returns>
    public float GetLevelDifferenceMultiplier(int monsterLevel, int playerLevel)
    {
        LevelDifferenceConfig diff = _kill.LevelDifference;
        int delta = monsterLevel - playerLevel;
        float difference;
        if (delta >= 0)
        {
            difference = MathF.Min(diff.MaxMultiplier, 1f + (delta * diff.BonusPerLevel));
        }
        else
        {
            int below = -delta - diff.GraceLevels;
            difference = below <= 0 ? 1f : MathF.Max(diff.MinMultiplier, 1f - (below * diff.PenaltyPerLevel));
        }

        return difference * this.FarStageGrowth(Math.Min(monsterLevel, playerLevel));
    }

    private float FarStageGrowth(int stage)
    {
        FarStagesConfig far = _kill.FarStages;
        return stage <= far.FromStage ? 1f : MathF.Pow(1f + far.GrowthPerStage, stage - far.FromStage);
    }

    /// <summary>Computes the base SM/TN reward a monster pays, before the stage-difference multiplier (uncapped when MaxXp == 0, ADR-080).</summary>
    private ulong ComputeBaseKillReward(float monsterMaxHealth, int monsterLevel, bool isNight)
    {
        KillExperienceConfig kill = _kill;
        double raw = (Math.Max(0.0, monsterMaxHealth) * kill.MaxHealthFactor) + (Math.Max(1, monsterLevel) * (double)kill.LevelFactor);
        double xp = Math.Max(kill.MinXp, raw);
        if (kill.MaxXp > 0f)
        {
            xp = Math.Min(xp, kill.MaxXp);
        }

        xp *= isNight ? kill.NightMultiplier : 1.0;
        return xp >= ulong.MaxValue ? ulong.MaxValue : (ulong)Math.Round(xp);
    }
}
