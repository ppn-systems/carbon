// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Identity;
using Carbon.Data.Abstractions;

namespace Carbon.Items.Progression;

/// <summary>
/// Declarative data-driven skill definition supporting open class-gated skill registration without hardcoding IDs.
/// </summary>
public sealed record SkillDefinition(
    ushort Id,
    string Code,
    string DisplayName,
    string DefaultKeyLabel,
    string Summary,
    string AccentHex,
    HeroArchetypeClass RequiredClass,
    SkillEffectKind EffectKind,
    SkillScalingMode ScalingMode,
    SkillAnimArchetype AnimArchetype,
    byte MaxRank,
    float BaseManaCost,
    float ManaPerRank,
    float BaseStaminaCost,
    float StaminaCostPerRank,
    float BaseCooldownSeconds,
    float CooldownReductionPerRank,
    float MinCooldownSeconds,
    float Radius,
    float HalfAngleRad,
    float BaseDamageMultiplier,
    float DamageBonusRatioPerRank,
    float BaseSelfHealRatio,
    float SelfHealRatioPerRank,
    float BaseStaminaRestore,
    float StaminaRestorePerRank,
    float KnockbackSpeed) : IDataDefinition<ushort>
{
    /// <summary>Evaluates rank-scaled combat &amp; resource costs for <paramref name="rank"/> (<c>1..MaxRank</c>).</summary>
    public SkillSpec EvaluateRank(byte rank)
    {
        byte effRank = Math.Clamp(rank, (byte)1, this.MaxRank);
        int bonusLevels = effRank - 1;
        return new SkillSpec(
            this.Id,
            $"{this.DisplayName} [{this.DefaultKeyLabel}]",
            ManaCost: this.BaseManaCost + (bonusLevels * this.ManaPerRank),
            StaminaCost: this.BaseStaminaCost + (bonusLevels * this.StaminaCostPerRank),
            CooldownSeconds: MathF.Max(this.MinCooldownSeconds, this.BaseCooldownSeconds - (bonusLevels * this.CooldownReductionPerRank)),
            Radius: this.Radius,
            HalfAngleRad: this.HalfAngleRad,
            DamageMultiplier: this.BaseDamageMultiplier > 0f
                ? this.BaseDamageMultiplier * (1f + (bonusLevels * this.DamageBonusRatioPerRank))
                : 0f,
            SelfHealRatio: this.BaseSelfHealRatio > 0f
                ? this.BaseSelfHealRatio + (bonusLevels * this.SelfHealRatioPerRank)
                : 0f,
            StaminaRestore: this.BaseStaminaRestore > 0f
                ? this.BaseStaminaRestore + (bonusLevels * this.StaminaRestorePerRank)
                : 0f);
    }
}
