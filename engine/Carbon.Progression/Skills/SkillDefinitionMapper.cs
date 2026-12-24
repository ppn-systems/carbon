// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Contracts.Entities;

namespace Carbon.Progression.Skills;

/// <summary>
/// Validates deserialized <see cref="SkillDefinitionDto"/> records and maps them into immutable
/// <see cref="SkillDefinition"/> domain objects (ADR-069).
/// </summary>
internal static class SkillDefinitionMapper
{
    public static SkillDefinition MapAndValidate(SkillDefinitionDto dto, int index)
    {
        ArgumentNullException.ThrowIfNull(dto);

        if (dto.Id == 0 || string.IsNullOrWhiteSpace(dto.Code))
        {
            throw new InvalidDataException($"Skill entry #{index} must specify positive id and non-empty code.");
        }

        if (string.IsNullOrWhiteSpace(dto.DisplayName))
        {
            throw new InvalidDataException($"Skill '{dto.Code}' (#{dto.Id}) must declare a non-empty displayName.");
        }

        if (dto.MaxRank < 1)
        {
            throw new InvalidDataException($"Skill '{dto.Code}' maxRank must be at least 1.");
        }

        if (!Enum.IsDefined(dto.RequiredClass) ||
            !Enum.IsDefined(dto.EffectKind) ||
            !Enum.IsDefined(dto.ScalingMode) ||
            !Enum.IsDefined(dto.AnimArchetype) ||
            !Enum.IsDefined(dto.School) ||
            !Enum.IsDefined(dto.Tier1Vfx) ||
            !Enum.IsDefined(dto.Tier2Vfx) ||
            !Enum.IsDefined(dto.Tier3Vfx) ||
            !Enum.IsDefined(dto.AccentVfx))
        {
            throw new InvalidDataException($"Skill '{dto.Code}' references an undefined enum value.");
        }

        if (dto.EffectKind != SkillEffectKind.PassiveMastery && AbilityInputEncoding.EncodeSkill(dto.Id) == 0)
        {
            throw new InvalidDataException(
                $"Skill '{dto.Code}' (#{dto.Id}) is active, so its id must be at most 109: a higher id cannot be sent.");
        }

        RequireNonNegative(dto.BaseManaCost, dto.Code, nameof(dto.BaseManaCost));
        RequireNonNegative(dto.ManaPerRank, dto.Code, nameof(dto.ManaPerRank));
        RequireNonNegative(dto.BaseStaminaCost, dto.Code, nameof(dto.BaseStaminaCost));
        RequireNonNegative(dto.StaminaCostPerRank, dto.Code, nameof(dto.StaminaCostPerRank));
        RequireNonNegative(dto.BaseCooldownSeconds, dto.Code, nameof(dto.BaseCooldownSeconds));
        RequireNonNegative(dto.CooldownReductionPerRank, dto.Code, nameof(dto.CooldownReductionPerRank));
        RequireNonNegative(dto.MinCooldownSeconds, dto.Code, nameof(dto.MinCooldownSeconds));
        RequireNonNegative(dto.Radius, dto.Code, nameof(dto.Radius));
        RequireNonNegative(dto.HalfAngleRad, dto.Code, nameof(dto.HalfAngleRad));
        RequireNonNegative(dto.BaseDamageMultiplier, dto.Code, nameof(dto.BaseDamageMultiplier));
        RequireNonNegative(dto.DamageBonusRatioPerRank, dto.Code, nameof(dto.DamageBonusRatioPerRank));
        RequireNonNegative(dto.BaseSelfHealRatio, dto.Code, nameof(dto.BaseSelfHealRatio));
        RequireNonNegative(dto.SelfHealRatioPerRank, dto.Code, nameof(dto.SelfHealRatioPerRank));
        RequireNonNegative(dto.BaseStaminaRestore, dto.Code, nameof(dto.BaseStaminaRestore));
        RequireNonNegative(dto.StaminaRestorePerRank, dto.Code, nameof(dto.StaminaRestorePerRank));
        RequireNonNegative(dto.KnockbackSpeed, dto.Code, nameof(dto.KnockbackSpeed));
        RequireNonNegative(dto.CastRange, dto.Code, nameof(dto.CastRange));
        RequireNonNegative(dto.RadiusPerTier, dto.Code, nameof(dto.RadiusPerTier));
        RequireNonNegative(dto.ProjectileSpeed, dto.Code, nameof(dto.ProjectileSpeed));
        RequireNonNegative(dto.CastLockSeconds, dto.Code, nameof(dto.CastLockSeconds));
        RequireNonNegative(dto.BaseStaminaRestoreRatio, dto.Code, nameof(dto.BaseStaminaRestoreRatio));
        RequireNonNegative(dto.StaminaRestoreRatioPerRank, dto.Code, nameof(dto.StaminaRestoreRatioPerRank));

        RequireUnitInterval(dto.ProcChance, dto.Code, nameof(dto.ProcChance));
        RequireUnitInterval(dto.ManaCostPercent, dto.Code, nameof(dto.ManaCostPercent));
        RequireUnitInterval(dto.StaminaCostPercent, dto.Code, nameof(dto.StaminaCostPercent));

        ushort[]? allowedRacesCopy = dto.AllowedRaceIds is { Length: > 0 } races ? [.. races] : null;
        string[]? cleanseEffectsCopy = dto.Tier2CleanseEffects is { Length: > 0 } effects ? [.. effects] : null;

        return new SkillDefinition(
            Id: dto.Id,
            Code: dto.Code,
            DisplayName: dto.DisplayName,
            DefaultKeyLabel: dto.DefaultKeyLabel,
            Summary: dto.Summary,
            AccentHex: dto.AccentHex,
            RequiredClass: dto.RequiredClass,
            EffectKind: dto.EffectKind,
            ScalingMode: dto.ScalingMode,
            AnimArchetype: dto.AnimArchetype,
            MaxRank: dto.MaxRank,
            BaseManaCost: dto.BaseManaCost,
            ManaPerRank: dto.ManaPerRank,
            BaseStaminaCost: dto.BaseStaminaCost,
            StaminaCostPerRank: dto.StaminaCostPerRank,
            BaseCooldownSeconds: dto.BaseCooldownSeconds,
            CooldownReductionPerRank: dto.CooldownReductionPerRank,
            MinCooldownSeconds: dto.MinCooldownSeconds,
            Radius: dto.Radius,
            HalfAngleRad: dto.HalfAngleRad,
            BaseDamageMultiplier: dto.BaseDamageMultiplier,
            DamageBonusRatioPerRank: dto.DamageBonusRatioPerRank,
            BaseSelfHealRatio: dto.BaseSelfHealRatio,
            SelfHealRatioPerRank: dto.SelfHealRatioPerRank,
            BaseStaminaRestore: dto.BaseStaminaRestore,
            StaminaRestorePerRank: dto.StaminaRestorePerRank,
            KnockbackSpeed: dto.KnockbackSpeed,
            School: dto.School,
            MinLevel: dto.MinLevel,
            AllowedRaceIds: allowedRacesCopy,
            CastRange: dto.CastRange,
            RadiusPerTier: dto.RadiusPerTier,
            BaseProjectileCount: dto.BaseProjectileCount,
            ProjectilesPerTier: dto.ProjectilesPerTier,
            ProjectileSpeed: dto.ProjectileSpeed,
            ProjectileVisual: dto.ProjectileVisual,
            ProcEffectKey: dto.ProcEffectKey,
            ProcChance: dto.ProcChance,
            ProcBaseLevel: dto.ProcBaseLevel,
            Tier1Vfx: dto.Tier1Vfx,
            Tier2Vfx: dto.Tier2Vfx,
            Tier3Vfx: dto.Tier3Vfx,
            AccentVfx: dto.AccentVfx,
            ManaCostPercent: dto.ManaCostPercent,
            StaminaCostPercent: dto.StaminaCostPercent,
            BaseStaminaRestoreRatio: dto.BaseStaminaRestoreRatio,
            StaminaRestoreRatioPerRank: dto.StaminaRestoreRatioPerRank,
            UnlockScrollCode: dto.UnlockScrollCode,
            CastLockSeconds: dto.CastLockSeconds,
            Tier2CleanseEffects: cleanseEffectsCopy,
            Tier3BonusEffectKey: dto.Tier3BonusEffectKey,
            Tier3BonusEffectLevel: Math.Max((byte)1, dto.Tier3BonusEffectLevel),
            TrainingTier: Math.Clamp(dto.TrainingTier, (byte)1, (byte)3));
    }

    private static void RequireNonNegative(float value, string skillCode, string propertyName)
    {
        if (!float.IsFinite(value) || value < 0f)
        {
            throw new InvalidDataException($"Skill '{skillCode}' property '{propertyName}' must be finite and non-negative (got {value}).");
        }
    }

    private static void RequireUnitInterval(float value, string skillCode, string propertyName)
    {
        if (!float.IsFinite(value) || value is < 0f or > 1f)
        {
            throw new InvalidDataException($"Skill '{skillCode}' property '{propertyName}' must be within [0, 1] (got {value}).");
        }
    }
}
