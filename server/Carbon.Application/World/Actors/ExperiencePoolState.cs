// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Progression.Config;

namespace Carbon.Application.World.Actors;

/// <summary>
/// Immutable per-monster base XP conservation state guaranteeing that proportional per-hit XP plus any final
/// killing blow never exceeds <see cref="TotalReward"/> in base points (DDD / zero-allocation value object).
/// </summary>
internal readonly record struct ExperiencePoolState(
    uint TotalReward,
    uint GrantedBase,
    float PendingFraction)
{
    /// <summary>Gets whether any ungranted base experience remains in the monster pool.</summary>
    internal bool HasRemaining => this.TotalReward > this.GrantedBase;

    /// <summary>Gets the ungranted base experience remaining in the pool.</summary>
    internal uint RemainingBase => this.TotalReward > this.GrantedBase ? this.TotalReward - this.GrantedBase : 0U;

    /// <summary>
    /// Allocates proportional experience for one damaging hit (or lethal blow) and returns the updated pool state.
    /// </summary>
    internal ExperiencePoolState GrantHit(
        ProgressionConfig config,
        float monsterMaxHealth,
        ushort monsterLevel,
        ushort attackerLevel,
        float effectiveDamage,
        bool isKilled,
        out uint scaledXp)
    {
        if (!this.HasRemaining)
        {
            scaledXp = 0U;
            return this;
        }

        uint granted = this.GrantedBase;
        float pending = this.PendingFraction;
        scaledXp = config.ComputeHitExperience(
            this.TotalReward,
            monsterMaxHealth,
            monsterLevel,
            attackerLevel,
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
        ushort attackerLevel,
        out uint scaledXp)
    {
        uint remaining = this.RemainingBase;
        if (remaining == 0U)
        {
            scaledXp = 0U;
            return this;
        }

        scaledXp = config.ScaleKillExperience(remaining, monsterLevel, attackerLevel);
        return new ExperiencePoolState(this.TotalReward, this.TotalReward, 0f);
    }
}
