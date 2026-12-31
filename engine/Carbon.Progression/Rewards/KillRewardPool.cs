// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Progression.Config;

namespace Carbon.Progression.Rewards;

/// <summary>
/// Immutable per-monster base SM/TN reward conservation state guaranteeing that proportional per-hit rewards plus any
/// final killing blow never exceed <see cref="TotalReward"/> in base points (ADR-080). A value: each step returns the next pool.
/// </summary>
/// <param name="TotalReward">Base points the monster pays in all.</param>
/// <param name="GrantedBase">Base points already granted.</param>
/// <param name="PendingFraction">Part of a point that hits have earned and not yet been paid.</param>
public readonly record struct KillRewardPool(
    ulong TotalReward,
    ulong GrantedBase,
    float PendingFraction)
{
    /// <summary>Gets whether any ungranted base reward remains in the monster pool.</summary>
    public bool HasRemaining => this.TotalReward > this.GrantedBase;

    /// <summary>Gets the ungranted base reward remaining in the pool.</summary>
    public ulong RemainingBase => this.TotalReward > this.GrantedBase ? this.TotalReward - this.GrantedBase : 0UL;

    /// <summary>
    /// Allocates proportional SM/TN reward for one damaging hit (or lethal blow) and returns the updated pool state.
    /// </summary>
    public KillRewardPool GrantHit(
        ProgressionConfig config,
        float monsterMaxHealth,
        ushort monsterLevel,
        ulong attackerPower,
        float effectiveDamage,
        bool isKilled,
        out ulong scaledReward)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (!this.HasRemaining)
        {
            scaledReward = 0UL;
            return this;
        }

        ulong granted = this.GrantedBase;
        float pending = this.PendingFraction;
        int attackerStage = config.StagePower.GetEquivalentStage(attackerPower);
        scaledReward = config.KillReward.ComputeHitReward(
            this.TotalReward,
            monsterMaxHealth,
            monsterLevel,
            attackerStage,
            new LandedHit(effectiveDamage, isKilled),
            ref granted,
            ref pending);
        return new KillRewardPool(this.TotalReward, granted, pending);
    }

    /// <summary>
    /// Takes the unscaled reward one hit earns from the pool, for a party to split (ADR-101 D4): proportional to the
    /// damage, and all that is left on the lethal blow.
    /// </summary>
    public KillRewardPool AccrueBase(float monsterMaxHealth, float effectiveDamage, bool isKilled, out ulong basePoints)
    {
        if (isKilled)
        {
            basePoints = this.RemainingBase;
            return new KillRewardPool(this.TotalReward, this.TotalReward, 0f);
        }

        basePoints = 0UL;
        if (!this.HasRemaining || effectiveDamage <= 0f || monsterMaxHealth <= 0f)
        {
            return this;
        }

        double accrued = (this.TotalReward * Math.Clamp(effectiveDamage / (double)monsterMaxHealth, 0.0, 1.0)) + this.PendingFraction;
        basePoints = Math.Min((ulong)Math.Floor(accrued), this.RemainingBase);
        return new KillRewardPool(this.TotalReward, this.GrantedBase + basePoints, (float)(accrued - basePoints));
    }

    /// <summary>
    /// Drains any ungranted remainder on death and returns the exhausted pool state.
    /// </summary>
    public KillRewardPool DrainRemaining(
        ProgressionConfig config,
        ushort monsterLevel,
        ulong attackerPower,
        out ulong scaledReward)
    {
        ArgumentNullException.ThrowIfNull(config);
        ulong remaining = this.RemainingBase;
        if (remaining == 0UL)
        {
            scaledReward = 0UL;
            return this;
        }

        int attackerStage = config.StagePower.GetEquivalentStage(attackerPower);
        scaledReward = config.KillReward.ScaleKillReward(remaining, monsterLevel, attackerStage);
        return new KillRewardPool(this.TotalReward, this.TotalReward, 0f);
    }
}
