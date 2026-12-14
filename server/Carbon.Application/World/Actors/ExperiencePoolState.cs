// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Config;

namespace Carbon.Application.World.Actors;

/// <summary>
/// Immutable per-monster base SM/TN reward conservation state guaranteeing that proportional per-hit rewards plus any
/// final killing blow never exceed <see cref="TotalReward"/> in base points (DDD / zero-allocation value object, ADR-080).
/// </summary>
internal readonly record struct ExperiencePoolState(
    ulong TotalReward,
    ulong GrantedBase,
    float PendingFraction)
{
    /// <summary>Gets whether any ungranted base reward remains in the monster pool.</summary>
    internal bool HasRemaining => this.TotalReward > this.GrantedBase;

    /// <summary>Gets the ungranted base reward remaining in the pool.</summary>
    internal ulong RemainingBase => this.TotalReward > this.GrantedBase ? this.TotalReward - this.GrantedBase : 0UL;

    /// <summary>
    /// Allocates proportional SM/TN reward for one damaging hit (or lethal blow) and returns the updated pool state.
    /// </summary>
    internal ExperiencePoolState GrantHit(
        ProgressionConfig config,
        float monsterMaxHealth,
        ushort monsterLevel,
        ulong attackerPower,
        float effectiveDamage,
        bool isKilled,
        out ulong scaledReward)
    {
        if (!this.HasRemaining)
        {
            scaledReward = 0UL;
            return this;
        }

        ulong granted = this.GrantedBase;
        float pending = this.PendingFraction;
        int attackerStage = config.GetEquivalentStage(attackerPower);
        scaledReward = config.ComputeHitReward(
            this.TotalReward,
            monsterMaxHealth,
            monsterLevel,
            attackerStage,
            effectiveDamage,
            isKilled,
            ref granted,
            ref pending);
        return new ExperiencePoolState(this.TotalReward, granted, pending);
    }

    /// <summary>
    /// Drains any ungranted remainder on death and returns the exhausted pool state.
    /// </summary>
    internal ExperiencePoolState DrainRemaining(
        ProgressionConfig config,
        ushort monsterLevel,
        ulong attackerPower,
        out ulong scaledReward)
    {
        ulong remaining = this.RemainingBase;
        if (remaining == 0UL)
        {
            scaledReward = 0UL;
            return this;
        }

        int attackerStage = config.GetEquivalentStage(attackerPower);
        scaledReward = config.ScaleKillReward(remaining, monsterLevel, attackerStage);
        return new ExperiencePoolState(this.TotalReward, this.TotalReward, 0f);
    }
}
