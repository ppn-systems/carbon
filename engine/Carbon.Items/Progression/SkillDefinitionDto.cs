// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;

namespace Carbon.Items.Progression;

/// <summary>AOT-safe JSON DTO for one entry in <c>skills.json</c>.</summary>
public sealed class SkillDefinitionDto
{
    /// <summary>Skill ID.</summary>
    public ushort Id { get; set; }

    /// <summary>Stable code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Display name.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Default keybind label.</summary>
    public string DefaultKeyLabel { get; set; } = string.Empty;

    /// <summary>Short summary text.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>UI accent color hex.</summary>
    public string AccentHex { get; set; } = "#FFFFFF";

    /// <summary>Legacy archetype class gate.</summary>
    public HeroArchetypeClass RequiredClass { get; set; }

    /// <summary>Skill execution category.</summary>
    public SkillEffectKind EffectKind { get; set; }

    /// <summary>Damage/healing scaling mode.</summary>
    public SkillScalingMode ScalingMode { get; set; }

    /// <summary>Animation clip archetype.</summary>
    public SkillAnimArchetype AnimArchetype { get; set; }

    /// <summary>Maximum skill rank.</summary>
    public byte MaxRank { get; set; } = 5;

    /// <summary>Mana cost at rank 1.</summary>
    public float BaseManaCost { get; set; }

    /// <summary>Additional mana cost per rank above 1.</summary>
    public float ManaPerRank { get; set; }

    /// <summary>Stamina cost at rank 1.</summary>
    public float BaseStaminaCost { get; set; }

    /// <summary>Additional stamina cost per rank above 1.</summary>
    public float StaminaCostPerRank { get; set; }

    /// <summary>Cooldown seconds at rank 1.</summary>
    public float BaseCooldownSeconds { get; set; }

    /// <summary>Cooldown reduction per rank.</summary>
    public float CooldownReductionPerRank { get; set; }

    /// <summary>Cooldown floor in seconds.</summary>
    public float MinCooldownSeconds { get; set; }

    /// <summary>Effect radius at rank 1.</summary>
    public float Radius { get; set; }

    /// <summary>Half cone angle in radians.</summary>
    public float HalfAngleRad { get; set; }

    /// <summary>Damage multiplier at rank 1.</summary>
    public float BaseDamageMultiplier { get; set; }

    /// <summary>Damage bonus ratio per rank.</summary>
    public float DamageBonusRatioPerRank { get; set; }

    /// <summary>Self-heal fraction at rank 1.</summary>
    public float BaseSelfHealRatio { get; set; }

    /// <summary>Additional self-heal fraction per rank.</summary>
    public float SelfHealRatioPerRank { get; set; }

    /// <summary>Flat stamina restore at rank 1.</summary>
    public float BaseStaminaRestore { get; set; }

    /// <summary>Additional flat stamina restore per rank.</summary>
    public float StaminaRestorePerRank { get; set; }

    /// <summary>Knockback impulse.</summary>
    public float KnockbackSpeed { get; set; }

    /// <summary>Combat school.</summary>
    public SkillSchool School { get; set; } = SkillSchool.Melee;

    /// <summary>Minimum level required to learn.</summary>
    public ushort MinLevel { get; set; } = 1;

    /// <summary>Allowed race IDs (null/empty = all).</summary>
    public ushort[]? AllowedRaceIds { get; set; }

    /// <summary>Cast distance/dash range.</summary>
    public float CastRange { get; set; }

    /// <summary>Radius expansion per visual tier.</summary>
    public float RadiusPerTier { get; set; }

    /// <summary>Projectile count at rank 1.</summary>
    public byte BaseProjectileCount { get; set; }

    /// <summary>Extra projectiles per visual tier.</summary>
    public byte ProjectilesPerTier { get; set; }

    /// <summary>Projectile speed.</summary>
    public float ProjectileSpeed { get; set; }

    /// <summary>Projectile visual ID.</summary>
    public byte ProjectileVisual { get; set; }

    /// <summary>Primary status effect key.</summary>
    public string? ProcEffectKey { get; set; }

    /// <summary>Base proc chance.</summary>
    public float ProcChance { get; set; }

    /// <summary>Base proc level.</summary>
    public byte ProcBaseLevel { get; set; } = 1;

    /// <summary>Tier 1 VFX clip.</summary>
    public VfxClipId Tier1Vfx { get; set; }

    /// <summary>Tier 2 VFX clip.</summary>
    public VfxClipId Tier2Vfx { get; set; }

    /// <summary>Tier 3 VFX clip.</summary>
    public VfxClipId Tier3Vfx { get; set; }

    /// <summary>Tier 3 accent VFX clip.</summary>
    public VfxClipId AccentVfx { get; set; }

    /// <summary>Percent max-mana cost.</summary>
    public float ManaCostPercent { get; set; }

    /// <summary>Percent max-stamina cost.</summary>
    public float StaminaCostPercent { get; set; }

    /// <summary>Percent max-stamina restore at rank 1.</summary>
    public float BaseStaminaRestoreRatio { get; set; }

    /// <summary>Additional percent stamina restore per rank.</summary>
    public float StaminaRestoreRatioPerRank { get; set; }

    /// <summary>Item code that unlocks this skill.</summary>
    public string UnlockScrollCode { get; set; } = string.Empty;

    /// <summary>Animation lock seconds.</summary>
    public float CastLockSeconds { get; set; } = 0.50f;

    /// <summary>Optional status keys cleansed at visual tier 2+.</summary>
    public string[]? Tier2CleanseEffects { get; set; }

    /// <summary>Optional bonus self status key applied at visual tier 3+.</summary>
    public string? Tier3BonusEffectKey { get; set; }

    /// <summary>Level of <see cref="Tier3BonusEffectKey"/>.</summary>
    public byte Tier3BonusEffectLevel { get; set; } = 1;

    /// <summary>Materializes an immutable <see cref="SkillDefinition"/>.</summary>
    public SkillDefinition ToDefinition() =>
        new(
            Id: this.Id,
            Code: this.Code,
            DisplayName: this.DisplayName,
            DefaultKeyLabel: this.DefaultKeyLabel,
            Summary: this.Summary,
            AccentHex: this.AccentHex,
            RequiredClass: this.RequiredClass,
            EffectKind: this.EffectKind,
            ScalingMode: this.ScalingMode,
            AnimArchetype: this.AnimArchetype,
            MaxRank: Math.Max((byte)1, this.MaxRank),
            BaseManaCost: this.BaseManaCost,
            ManaPerRank: this.ManaPerRank,
            BaseStaminaCost: this.BaseStaminaCost,
            StaminaCostPerRank: this.StaminaCostPerRank,
            BaseCooldownSeconds: this.BaseCooldownSeconds,
            CooldownReductionPerRank: this.CooldownReductionPerRank,
            MinCooldownSeconds: this.MinCooldownSeconds,
            Radius: this.Radius,
            HalfAngleRad: this.HalfAngleRad,
            BaseDamageMultiplier: this.BaseDamageMultiplier,
            DamageBonusRatioPerRank: this.DamageBonusRatioPerRank,
            BaseSelfHealRatio: this.BaseSelfHealRatio,
            SelfHealRatioPerRank: this.SelfHealRatioPerRank,
            BaseStaminaRestore: this.BaseStaminaRestore,
            StaminaRestorePerRank: this.StaminaRestorePerRank,
            KnockbackSpeed: this.KnockbackSpeed,
            School: this.School,
            MinLevel: this.MinLevel,
            AllowedRaceIds: this.AllowedRaceIds,
            CastRange: this.CastRange,
            RadiusPerTier: this.RadiusPerTier,
            BaseProjectileCount: this.BaseProjectileCount,
            ProjectilesPerTier: this.ProjectilesPerTier,
            ProjectileSpeed: this.ProjectileSpeed,
            ProjectileVisual: this.ProjectileVisual,
            ProcEffectKey: this.ProcEffectKey,
            ProcChance: this.ProcChance,
            ProcBaseLevel: this.ProcBaseLevel,
            Tier1Vfx: this.Tier1Vfx,
            Tier2Vfx: this.Tier2Vfx,
            Tier3Vfx: this.Tier3Vfx,
            AccentVfx: this.AccentVfx,
            ManaCostPercent: this.ManaCostPercent,
            StaminaCostPercent: this.StaminaCostPercent,
            BaseStaminaRestoreRatio: this.BaseStaminaRestoreRatio,
            StaminaRestoreRatioPerRank: this.StaminaRestoreRatioPerRank,
            UnlockScrollCode: this.UnlockScrollCode,
            CastLockSeconds: this.CastLockSeconds,
            Tier2CleanseEffects: this.Tier2CleanseEffects,
            Tier3BonusEffectKey: this.Tier3BonusEffectKey,
            Tier3BonusEffectLevel: Math.Max((byte)1, this.Tier3BonusEffectLevel));
}
