// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Data.Abstractions;

namespace Carbon.Progression.Skills;

/// <summary>
/// Declarative data-driven skill definition supporting race-gated learning, level thresholds, and 3 visual evolution
/// tiers across ranks <c>1..MaxRank</c> (ADR-048).
/// </summary>
public sealed record SkillDefinition(
    ushort Id,
    string Code,
    string DisplayName,
    string DefaultKeyLabel,
    string Summary,
    string AccentHex,
    SkillEffectKind EffectKind,
    SkillScalingMode ScalingMode,
    SkillAnimationArchetype AnimArchetype,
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
    float KnockbackSpeed,
    SkillSchool School = SkillSchool.Melee,
    ushort MinLevel = 1,
    ushort[]? AllowedRaceIds = null,
    float CastRange = 0f,
    float RadiusPerTier = 0f,
    byte BaseProjectileCount = 0,
    byte ProjectilesPerTier = 0,
    float ProjectileSpeed = 0f,
    byte ProjectileVisual = 0,
    string? ProcEffectKey = null,
    float ProcChance = 0f,
    byte ProcBaseLevel = 1,
    VfxClipId Tier1Vfx = VfxClipId.None,
    VfxClipId Tier2Vfx = VfxClipId.None,
    VfxClipId Tier3Vfx = VfxClipId.None,
    VfxClipId AccentVfx = VfxClipId.None,
    float ManaCostPercent = 0f,
    float StaminaCostPercent = 0f,
    float BaseStaminaRestoreRatio = 0f,
    float StaminaRestoreRatioPerRank = 0f,
    string UnlockScrollCode = "",
    float CastLockSeconds = 0.50f,
    string[]? Tier2CleanseEffects = null,
    string? Tier3BonusEffectKey = null,
    byte Tier3BonusEffectLevel = 1,
    byte TrainingTier = 1) : IDataDefinition<ushort>
{
    /// <summary>Gets whether this skill is an always-on passive mastery (never assigned to the active hotbar).</summary>
    public bool IsPassive => this.EffectKind == SkillEffectKind.PassiveMastery;

    /// <summary>Gets whether casting this skill moves the caster's body.</summary>
    public bool MovesCaster => this.EffectKind == SkillEffectKind.DashStrike;

    /// <summary>Returns whether <paramref name="raceId"/> is permitted to learn this skill (<c>null</c>/empty = all races).</summary>
    public bool IsAllowedForRace(ushort raceId)
    {
        if (this.AllowedRaceIds is null || this.AllowedRaceIds.Length == 0)
        {
            return true;
        }

        ushort target = raceId == 0 ? (ushort)1 : raceId;
        for (int i = 0; i < this.AllowedRaceIds.Length; i++)
        {
            if (this.AllowedRaceIds[i] == target)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Maps learned rank (<c>1..7</c>) to visual/mechanical evolution tier (<c>1</c>: Lv 1–2, <c>2</c>: Lv 3–5, <c>3</c>: Lv 6–7).</summary>
    public static byte ResolveTier(byte rank) =>
        rank >= 6 ? (byte)3 : (rank >= 3 ? (byte)2 : (byte)1);

    /// <summary>The chance this skill's effect lands at <paramref name="spec"/>: each visual tier above the first adds 0.15.</summary>
    public float ProcChanceAt(in SkillSpec spec) =>
        this.ProcChance > 0f ? Math.Clamp(this.ProcChance + ((spec.VisualTier - 1) * 0.15f), 0f, 1f) : 0f;

    /// <summary>Evaluates rank-scaled combat, resource, projectile, and visual tier specs for <paramref name="rank"/>.</summary>
    public SkillSpec EvaluateRank(byte rank)
    {
        byte effRank = Math.Clamp(rank, (byte)1, this.MaxRank);
        int bonusLevels = effRank - 1;
        byte tier = ResolveTier(effRank);
        int tierStep = tier - 1;

        VfxClipId primaryVfx = tier switch
        {
            3 when this.Tier3Vfx != VfxClipId.None => this.Tier3Vfx,
            >= 2 when this.Tier2Vfx != VfxClipId.None => this.Tier2Vfx,
            _ => this.Tier1Vfx,
        };

        return new SkillSpec(
            this.Id,
            this.DisplayName,
            ManaCost: this.BaseManaCost + (bonusLevels * this.ManaPerRank),
            StaminaCost: this.BaseStaminaCost + (bonusLevels * this.StaminaCostPerRank),
            CooldownSeconds: MathF.Max(this.MinCooldownSeconds, this.BaseCooldownSeconds - (bonusLevels * this.CooldownReductionPerRank)),
            Radius: this.Radius > 0f ? this.Radius + (tierStep * this.RadiusPerTier) : 0f,
            HalfAngleRad: this.HalfAngleRad,
            DamageMultiplier: this.BaseDamageMultiplier > 0f
                ? this.BaseDamageMultiplier * (1f + (bonusLevels * this.DamageBonusRatioPerRank))
                : 0f,
            SelfHealRatio: this.BaseSelfHealRatio > 0f
                ? this.BaseSelfHealRatio + (bonusLevels * this.SelfHealRatioPerRank)
                : 0f,
            StaminaRestore: this.BaseStaminaRestore > 0f
                ? this.BaseStaminaRestore + (bonusLevels * this.StaminaRestorePerRank)
                : 0f,
            VisualTier: tier,
            ProjectileCount: (byte)(this.BaseProjectileCount + (tierStep * this.ProjectilesPerTier)),
            CastRange: this.CastRange > 0f ? this.CastRange + (tierStep * 15f) : 0f,
            ProcLevel: (byte)Math.Clamp(this.ProcBaseLevel + tierStep, 1, 5),
            PrimaryVfx: primaryVfx,
            AccentVfx: tier >= 3 ? this.AccentVfx : VfxClipId.None,
            ManaCostPercent: this.ManaCostPercent,
            StaminaCostPercent: this.StaminaCostPercent,
            StaminaRestoreRatio: this.BaseStaminaRestoreRatio > 0f
                ? this.BaseStaminaRestoreRatio + (bonusLevels * this.StaminaRestoreRatioPerRank)
                : 0f,
            CastLockSeconds: this.CastLockSeconds);
    }
}
