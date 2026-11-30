// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Data.Registry;

namespace Carbon.Items.Progression;

/// <summary>
/// Central AOT registry of race-gated active skills indexed by open <see cref="ushort"/> identifier (ADR-048).
/// Human (<c>raceId = 1</c>) accesses all schools (Melee, Ranged, Magic, Survival) upon reaching <see cref="SkillDefinition.MinLevel"/>.
/// </summary>
public static class SkillCatalog
{
    private static readonly ushort[] s_humanAndAllRaces = [1];

    /// <summary>360-degree spinning cleave skill identifier.</summary>
    public const ushort WhirlwindId = 1;

    /// <summary>Long-range crystal shockwave cone skill identifier.</summary>
    public const ushort ArcaneNovaId = 2;

    /// <summary>Self restoration + stamina surge burst skill identifier.</summary>
    public const ushort VitalSurgeId = 3;

    /// <summary>Heavy ground-shatter leap slam causing stun.</summary>
    public const ushort EarthshatterId = 4;

    /// <summary>High-speed directional dash cleave causing bleeding.</summary>
    public const ushort ShadowDashId = 5;

    /// <summary>Multi-projectile poison/frost volley fan.</summary>
    public const ushort VenomVolleyId = 6;

    /// <summary>Targeted flame explosion leaving burning DoT.</summary>
    public const ushort FlameBurstId = 7;

    /// <summary>Targeted lightning bolt strike causing stun.</summary>
    public const ushort ThunderstrikeId = 8;

    /// <summary>Defensive fortitude &amp; war-haste aura buff.</summary>
    public const ushort IronAegisId = 9;

    /// <summary>Passive mastery boosting bare-hand unarmed damage and stun chance.</summary>
    public const ushort UnarmedMasteryId = 10;

    /// <summary>Passive mastery boosting melee sword damage and critical chance.</summary>
    public const ushort BladeMasteryId = 11;

    /// <summary>Passive mastery boosting magic staff spell damage and mana efficiency.</summary>
    public const ushort ArcaneFocusId = 12;

    /// <summary>Passive mastery boosting bow damage and arrow velocity.</summary>
    public const ushort BowMasteryId = 13;

    /// <summary>Passive mastery boosting woodcutting axe chop speed and combat damage.</summary>
    public const ushort AxeMasteryId = 14;

    /// <summary>Passive mastery boosting mining pickaxe harvest speed and combat damage.</summary>
    public const ushort PickaxeMasteryId = 15;

    /// <summary>Registered active skills ordered cleanly for UI &amp; server lookup.</summary>
    public static DefinitionRegistry<ushort, SkillDefinition> Skills { get; } = new(
    [
        new SkillDefinition(
            Id: WhirlwindId,
            Code: "whirlwind",
            DisplayName: "Whirlwind",
            DefaultKeyLabel: string.Empty,
            Summary: "360 Cleave Strike",
            AccentHex: "#38BDF8",
            RequiredClass: HeroArchetypeClass.Vanguard,
            EffectKind: SkillEffectKind.ArcStrike,
            ScalingMode: SkillScalingMode.PhysicalWeapon,
            AnimArchetype: SkillAnimArchetype.SpinSlash,
            MaxRank: 5,
            BaseManaCost: 12f,
            ManaPerRank: 1f,
            BaseStaminaCost: 14f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 18.0f,
            CooldownReductionPerRank: 1.50f,
            MinCooldownSeconds: 12.0f,
            Radius: 96f,
            HalfAngleRad: MathF.PI,
            BaseDamageMultiplier: 1.40f,
            DamageBonusRatioPerRank: 0.20f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 120f,
            School: SkillSchool.Melee,
            MinLevel: 3,
            AllowedRaceIds: s_humanAndAllRaces,
            RadiusPerTier: 16f,
            ProcEffectKey: "bleeding",
            ProcChance: 0.45f,
            ProcBaseLevel: 1,
            Tier1Vfx: VfxClipId.ImpactBlueSmall,
            Tier2Vfx: VfxClipId.ImpactBlueLarge,
            Tier3Vfx: VfxClipId.ImpactGoldLarge,
            AccentVfx: VfxClipId.LightBurstLarge,
            ManaCostPercent: 0.08f,
            StaminaCostPercent: 0.12f,
            UnlockScrollCode: "scroll_whirlwind",
            CastLockSeconds: 0.60f),
        new SkillDefinition(
            Id: ArcaneNovaId,
            Code: "arcane_nova",
            DisplayName: "Arcane Nova",
            DefaultKeyLabel: string.Empty,
            Summary: "Arcane Shockwave Cone",
            AccentHex: "#A855F7",
            RequiredClass: HeroArchetypeClass.Arcanist,
            EffectKind: SkillEffectKind.ArcStrike,
            ScalingMode: SkillScalingMode.ArcaneSpell,
            AnimArchetype: SkillAnimArchetype.ArcaneWave,
            MaxRank: 5,
            BaseManaCost: 18f,
            ManaPerRank: 2f,
            BaseStaminaCost: 6f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 24.0f,
            CooldownReductionPerRank: 2.00f,
            MinCooldownSeconds: 16.0f,
            Radius: 170f,
            HalfAngleRad: 0.72f,
            BaseDamageMultiplier: 1.75f,
            DamageBonusRatioPerRank: 0.20f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 105f,
            School: SkillSchool.Magic,
            MinLevel: 5,
            AllowedRaceIds: s_humanAndAllRaces,
            RadiusPerTier: 22f,
            ProcEffectKey: "slowed",
            ProcChance: 0.55f,
            ProcBaseLevel: 1,
            Tier1Vfx: VfxClipId.ChargeUpSmall,
            Tier2Vfx: VfxClipId.ExplosionVoidLarge,
            Tier3Vfx: VfxClipId.ExplosionVoidLarge,
            AccentVfx: VfxClipId.LightBurstLarge,
            ManaCostPercent: 0.12f,
            StaminaCostPercent: 0.04f,
            UnlockScrollCode: "scroll_arcane_nova",
            CastLockSeconds: 0.65f),
        new SkillDefinition(
            Id: VitalSurgeId,
            Code: "vital_surge",
            DisplayName: "Vital Surge",
            DefaultKeyLabel: string.Empty,
            Summary: "Restore HP & Stamina",
            AccentHex: "#34D399",
            RequiredClass: HeroArchetypeClass.Ranger,
            EffectKind: SkillEffectKind.SelfRestore,
            ScalingMode: SkillScalingMode.VitalMaxHealth,
            AnimArchetype: SkillAnimArchetype.SelfAura,
            MaxRank: 5,
            BaseManaCost: 20f,
            ManaPerRank: 2f,
            BaseStaminaCost: 0f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 45.0f,
            CooldownReductionPerRank: 3.75f,
            MinCooldownSeconds: 30.0f,
            Radius: 0f,
            HalfAngleRad: 0f,
            BaseDamageMultiplier: 0f,
            DamageBonusRatioPerRank: 0f,
            BaseSelfHealRatio: 0.25f,
            SelfHealRatioPerRank: 0.05f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 0f,
            School: SkillSchool.Survival,
            MinLevel: 4,
            AllowedRaceIds: s_humanAndAllRaces,
            Tier1Vfx: VfxClipId.SpellHealSmall,
            Tier2Vfx: VfxClipId.SpellHealLarge,
            Tier3Vfx: VfxClipId.SpellHealLarge,
            AccentVfx: VfxClipId.SparkleBurstSmall,
            ManaCostPercent: 0.15f,
            BaseStaminaRestoreRatio: 0.30f,
            StaminaRestoreRatioPerRank: 0.075f,
            UnlockScrollCode: "scroll_vital_surge",
            CastLockSeconds: 0.50f),
        new SkillDefinition(
            Id: EarthshatterId,
            Code: "earthshatter_slam",
            DisplayName: "Earthshatter Slam",
            DefaultKeyLabel: string.Empty,
            Summary: "Leap & Stun Shockwave",
            AccentHex: "#F97316",
            RequiredClass: HeroArchetypeClass.None,
            EffectKind: SkillEffectKind.DashStrike,
            ScalingMode: SkillScalingMode.PhysicalWeapon,
            AnimArchetype: SkillAnimArchetype.EarthSlam,
            MaxRank: 5,
            BaseManaCost: 16f,
            ManaPerRank: 2f,
            BaseStaminaCost: 18f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 35.0f,
            CooldownReductionPerRank: 2.75f,
            MinCooldownSeconds: 24.0f,
            Radius: 72f,
            HalfAngleRad: MathF.PI,
            BaseDamageMultiplier: 1.85f,
            DamageBonusRatioPerRank: 0.20f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 145f,
            School: SkillSchool.Melee,
            MinLevel: 20,
            AllowedRaceIds: s_humanAndAllRaces,
            CastRange: 56f,
            RadiusPerTier: 18f,
            ProcEffectKey: "stunned",
            ProcChance: 0.65f,
            ProcBaseLevel: 1,
            Tier1Vfx: VfxClipId.SmokeSlamLarge,
            Tier2Vfx: VfxClipId.ImpactHeavyLarge,
            Tier3Vfx: VfxClipId.ExplosionShockLarge,
            AccentVfx: VfxClipId.LightBurstLarge,
            ManaCostPercent: 0.11f,
            StaminaCostPercent: 0.15f,
            UnlockScrollCode: "scroll_earthshatter",
            CastLockSeconds: 0.95f),
        new SkillDefinition(
            Id: ShadowDashId,
            Code: "shadow_dash",
            DisplayName: "Shadow Lunge",
            DefaultKeyLabel: string.Empty,
            Summary: "Spectral Dash & Bleed",
            AccentHex: "#C084FC",
            RequiredClass: HeroArchetypeClass.None,
            EffectKind: SkillEffectKind.DashStrike,
            ScalingMode: SkillScalingMode.PhysicalWeapon,
            AnimArchetype: SkillAnimArchetype.ShadowDash,
            MaxRank: 5,
            BaseManaCost: 12f,
            ManaPerRank: 1f,
            BaseStaminaCost: 14f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 20.0f,
            CooldownReductionPerRank: 1.50f,
            MinCooldownSeconds: 14.0f,
            Radius: 56f,
            HalfAngleRad: MathF.PI,
            BaseDamageMultiplier: 1.40f,
            DamageBonusRatioPerRank: 0.20f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 80f,
            School: SkillSchool.Melee,
            MinLevel: 16,
            AllowedRaceIds: s_humanAndAllRaces,
            CastRange: 108f,
            RadiusPerTier: 12f,
            ProcEffectKey: "bleeding",
            ProcChance: 0.75f,
            ProcBaseLevel: 1,
            Tier1Vfx: VfxClipId.WarpDashLarge,
            Tier2Vfx: VfxClipId.ImpactVioletLarge,
            Tier3Vfx: VfxClipId.ExplosionVoidLarge,
            AccentVfx: VfxClipId.WarpDashLarge,
            ManaCostPercent: 0.08f,
            StaminaCostPercent: 0.12f,
            UnlockScrollCode: "scroll_shadow_dash",
            CastLockSeconds: 0.45f),
        new SkillDefinition(
            Id: VenomVolleyId,
            Code: "venom_volley",
            DisplayName: "Venom Volley",
            DefaultKeyLabel: string.Empty,
            Summary: "Multi-Arrow Poison Fan",
            AccentHex: "#84CC16",
            RequiredClass: HeroArchetypeClass.None,
            EffectKind: SkillEffectKind.ProjectileVolley,
            ScalingMode: SkillScalingMode.PhysicalWeapon,
            AnimArchetype: SkillAnimArchetype.VolleyShot,
            MaxRank: 5,
            BaseManaCost: 14f,
            ManaPerRank: 1f,
            BaseStaminaCost: 12f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 20.0f,
            CooldownReductionPerRank: 1.50f,
            MinCooldownSeconds: 14.0f,
            Radius: 24f,
            HalfAngleRad: 0.42f,
            BaseDamageMultiplier: 0.70f,
            DamageBonusRatioPerRank: 0.18f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 65f,
            School: SkillSchool.Ranged,
            MinLevel: 8,
            AllowedRaceIds: s_humanAndAllRaces,
            CastRange: 250f,
            BaseProjectileCount: 3,
            ProjectilesPerTier: 2,
            ProjectileSpeed: 410f,
            ProjectileVisual: 3,
            ProcEffectKey: "poisoned",
            ProcChance: 0.60f,
            ProcBaseLevel: 1,
            Tier1Vfx: VfxClipId.ImpactWhiteSmall,
            Tier2Vfx: VfxClipId.SpellPoisonLarge,
            Tier3Vfx: VfxClipId.ImpactYellowLarge,
            AccentVfx: VfxClipId.SpellPoisonLarge,
            ManaCostPercent: 0.09f,
            StaminaCostPercent: 0.10f,
            UnlockScrollCode: "scroll_venom_volley",
            CastLockSeconds: 0.55f),
        new SkillDefinition(
            Id: FlameBurstId,
            Code: "flame_burst",
            DisplayName: "Flame Burst",
            DefaultKeyLabel: string.Empty,
            Summary: "Explosive Fire Detonation",
            AccentHex: "#EF4444",
            RequiredClass: HeroArchetypeClass.None,
            EffectKind: SkillEffectKind.GroundNova,
            ScalingMode: SkillScalingMode.ArcaneSpell,
            AnimArchetype: SkillAnimArchetype.FlameBurst,
            MaxRank: 5,
            BaseManaCost: 24f,
            ManaPerRank: 2f,
            BaseStaminaCost: 0f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 32.0f,
            CooldownReductionPerRank: 2.50f,
            MinCooldownSeconds: 22.0f,
            Radius: 70f,
            HalfAngleRad: MathF.PI,
            BaseDamageMultiplier: 2.15f,
            DamageBonusRatioPerRank: 0.22f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 110f,
            School: SkillSchool.Magic,
            MinLevel: 25,
            AllowedRaceIds: s_humanAndAllRaces,
            CastRange: 205f,
            RadiusPerTier: 20f,
            ProcEffectKey: "burning",
            ProcChance: 0.70f,
            ProcBaseLevel: 1,
            Tier1Vfx: VfxClipId.ExplosionFlameSmall,
            Tier2Vfx: VfxClipId.ExplosionEpicLarge,
            Tier3Vfx: VfxClipId.ExplosionNovaLarge,
            AccentVfx: VfxClipId.FireInfernoLarge,
            ManaCostPercent: 0.16f,
            UnlockScrollCode: "scroll_flame_burst",
            CastLockSeconds: 0.85f),
        new SkillDefinition(
            Id: ThunderstrikeId,
            Code: "thunderstrike",
            DisplayName: "Thunderstrike",
            DefaultKeyLabel: string.Empty,
            Summary: "Sky Lightning & Stun",
            AccentHex: "#38BDF8",
            RequiredClass: HeroArchetypeClass.None,
            EffectKind: SkillEffectKind.GroundNova,
            ScalingMode: SkillScalingMode.ArcaneSpell,
            AnimArchetype: SkillAnimArchetype.LightningStrike,
            MaxRank: 5,
            BaseManaCost: 26f,
            ManaPerRank: 2f,
            BaseStaminaCost: 0f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 38.0f,
            CooldownReductionPerRank: 3.00f,
            MinCooldownSeconds: 26.0f,
            Radius: 68f,
            HalfAngleRad: MathF.PI,
            BaseDamageMultiplier: 2.45f,
            DamageBonusRatioPerRank: 0.23f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 90f,
            School: SkillSchool.Magic,
            MinLevel: 30,
            AllowedRaceIds: s_humanAndAllRaces,
            CastRange: 225f,
            RadiusPerTier: 22f,
            ProcEffectKey: "stunned",
            ProcChance: 0.80f,
            ProcBaseLevel: 1,
            Tier1Vfx: VfxClipId.LightningBurstSmall,
            Tier2Vfx: VfxClipId.LightningStrikeLarge,
            Tier3Vfx: VfxClipId.LightningStrikeLarge,
            AccentVfx: VfxClipId.LightningAuraLarge,
            ManaCostPercent: 0.18f,
            UnlockScrollCode: "scroll_thunderstrike",
            CastLockSeconds: 1.00f),
        new SkillDefinition(
            Id: IronAegisId,
            Code: "iron_aegis",
            DisplayName: "Iron Aegis",
            DefaultKeyLabel: string.Empty,
            Summary: "Fortitude & Haste Aura",
            AccentHex: "#FACC15",
            RequiredClass: HeroArchetypeClass.None,
            EffectKind: SkillEffectKind.SelfBuff,
            ScalingMode: SkillScalingMode.VitalMaxHealth,
            AnimArchetype: SkillAnimArchetype.GuardAegis,
            MaxRank: 5,
            BaseManaCost: 20f,
            ManaPerRank: 2f,
            BaseStaminaCost: 0f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 55.0f,
            CooldownReductionPerRank: 4.75f,
            MinCooldownSeconds: 36.0f,
            Radius: 0f,
            HalfAngleRad: 0f,
            BaseDamageMultiplier: 0f,
            DamageBonusRatioPerRank: 0f,
            BaseSelfHealRatio: 0.15f,
            SelfHealRatioPerRank: 0.0375f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 0f,
            School: SkillSchool.Survival,
            MinLevel: 12,
            AllowedRaceIds: s_humanAndAllRaces,
            ProcEffectKey: "iron_aegis",
            ProcChance: 1f,
            ProcBaseLevel: 1,
            Tier1Vfx: VfxClipId.SpellDefenseLarge,
            Tier2Vfx: VfxClipId.SpellDefenseLarge,
            Tier3Vfx: VfxClipId.SpellHasteLarge,
            AccentVfx: VfxClipId.SpellAttackLarge,
            ManaCostPercent: 0.15f,
            BaseStaminaRestoreRatio: 0.20f,
            StaminaRestoreRatioPerRank: 0.05f,
            UnlockScrollCode: "scroll_iron_aegis",
            CastLockSeconds: 0.50f),
        new SkillDefinition(
            Id: UnarmedMasteryId,
            Code: "unarmed_mastery",
            DisplayName: "Unarmed Mastery",
            DefaultKeyLabel: string.Empty,
            Summary: "Bare-Hand Damage & Stun",
            AccentHex: "#F59E0B",
            RequiredClass: HeroArchetypeClass.Vanguard,
            EffectKind: SkillEffectKind.PassiveMastery,
            ScalingMode: SkillScalingMode.PhysicalWeapon,
            AnimArchetype: SkillAnimArchetype.UnarmedFist,
            MaxRank: 5,
            BaseManaCost: 0f,
            ManaPerRank: 0f,
            BaseStaminaCost: 0f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 0f,
            CooldownReductionPerRank: 0f,
            MinCooldownSeconds: 0f,
            Radius: 0f,
            HalfAngleRad: 0f,
            BaseDamageMultiplier: 1.18f,
            DamageBonusRatioPerRank: 0.18f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 0f,
            School: SkillSchool.Melee,
            MinLevel: 1,
            AllowedRaceIds: s_humanAndAllRaces,
            UnlockScrollCode: string.Empty,
            CastLockSeconds: 0f),
        new SkillDefinition(
            Id: AxeMasteryId,
            Code: "axe_mastery",
            DisplayName: "Lumberjack Mastery",
            DefaultKeyLabel: string.Empty,
            Summary: "Axe Chopping & Combat",
            AccentHex: "#22C55E",
            RequiredClass: HeroArchetypeClass.Vanguard,
            EffectKind: SkillEffectKind.PassiveMastery,
            ScalingMode: SkillScalingMode.PhysicalWeapon,
            AnimArchetype: SkillAnimArchetype.AxeCleaver,
            MaxRank: 5,
            BaseManaCost: 0f,
            ManaPerRank: 0f,
            BaseStaminaCost: 0f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 0f,
            CooldownReductionPerRank: 0f,
            MinCooldownSeconds: 0f,
            Radius: 0f,
            HalfAngleRad: 0f,
            BaseDamageMultiplier: 1.20f,
            DamageBonusRatioPerRank: 0.20f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 0f,
            School: SkillSchool.Survival,
            MinLevel: 1,
            AllowedRaceIds: s_humanAndAllRaces,
            UnlockScrollCode: string.Empty,
            CastLockSeconds: 0f),
        new SkillDefinition(
            Id: BladeMasteryId,
            Code: "blade_mastery",
            DisplayName: "Blade Mastery",
            DefaultKeyLabel: string.Empty,
            Summary: "Sword Damage & Crit",
            AccentHex: "#EF4444",
            RequiredClass: HeroArchetypeClass.Vanguard,
            EffectKind: SkillEffectKind.PassiveMastery,
            ScalingMode: SkillScalingMode.PhysicalWeapon,
            AnimArchetype: SkillAnimArchetype.BladeEdge,
            MaxRank: 5,
            BaseManaCost: 0f,
            ManaPerRank: 0f,
            BaseStaminaCost: 0f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 0f,
            CooldownReductionPerRank: 0f,
            MinCooldownSeconds: 0f,
            Radius: 0f,
            HalfAngleRad: 0f,
            BaseDamageMultiplier: 1.12f,
            DamageBonusRatioPerRank: 0.12f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 0f,
            School: SkillSchool.Melee,
            MinLevel: 2,
            AllowedRaceIds: s_humanAndAllRaces,
            UnlockScrollCode: string.Empty,
            CastLockSeconds: 0f),
        new SkillDefinition(
            Id: PickaxeMasteryId,
            Code: "pickaxe_mastery",
            DisplayName: "Mining Mastery",
            DefaultKeyLabel: string.Empty,
            Summary: "Pickaxe Mining & Combat",
            AccentHex: "#64748B",
            RequiredClass: HeroArchetypeClass.Vanguard,
            EffectKind: SkillEffectKind.PassiveMastery,
            ScalingMode: SkillScalingMode.PhysicalWeapon,
            AnimArchetype: SkillAnimArchetype.PickaxeStrike,
            MaxRank: 5,
            BaseManaCost: 0f,
            ManaPerRank: 0f,
            BaseStaminaCost: 0f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 0f,
            CooldownReductionPerRank: 0f,
            MinCooldownSeconds: 0f,
            Radius: 0f,
            HalfAngleRad: 0f,
            BaseDamageMultiplier: 1.20f,
            DamageBonusRatioPerRank: 0.20f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 0f,
            School: SkillSchool.Survival,
            MinLevel: 2,
            AllowedRaceIds: s_humanAndAllRaces,
            UnlockScrollCode: string.Empty,
            CastLockSeconds: 0f),
        new SkillDefinition(
            Id: ArcaneFocusId,
            Code: "arcane_focus",
            DisplayName: "Arcane Focus",
            DefaultKeyLabel: string.Empty,
            Summary: "Staff Spell Power & MP",
            AccentHex: "#A855F7",
            RequiredClass: HeroArchetypeClass.Arcanist,
            EffectKind: SkillEffectKind.PassiveMastery,
            ScalingMode: SkillScalingMode.ArcaneSpell,
            AnimArchetype: SkillAnimArchetype.StaffFocus,
            MaxRank: 5,
            BaseManaCost: 0f,
            ManaPerRank: 0f,
            BaseStaminaCost: 0f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 0f,
            CooldownReductionPerRank: 0f,
            MinCooldownSeconds: 0f,
            Radius: 0f,
            HalfAngleRad: 0f,
            BaseDamageMultiplier: 1.14f,
            DamageBonusRatioPerRank: 0.14f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 0f,
            School: SkillSchool.Magic,
            MinLevel: 4,
            AllowedRaceIds: s_humanAndAllRaces,
            UnlockScrollCode: string.Empty,
            CastLockSeconds: 0f),
        new SkillDefinition(
            Id: BowMasteryId,
            Code: "bow_mastery",
            DisplayName: "Bow Mastery",
            DefaultKeyLabel: string.Empty,
            Summary: "Bow Damage & Speed",
            AccentHex: "#84CC16",
            RequiredClass: HeroArchetypeClass.Ranger,
            EffectKind: SkillEffectKind.PassiveMastery,
            ScalingMode: SkillScalingMode.PhysicalWeapon,
            AnimArchetype: SkillAnimArchetype.BowString,
            MaxRank: 5,
            BaseManaCost: 0f,
            ManaPerRank: 0f,
            BaseStaminaCost: 0f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 0f,
            CooldownReductionPerRank: 0f,
            MinCooldownSeconds: 0f,
            Radius: 0f,
            HalfAngleRad: 0f,
            BaseDamageMultiplier: 1.12f,
            DamageBonusRatioPerRank: 0.12f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 0f,
            School: SkillSchool.Ranged,
            MinLevel: 4,
            AllowedRaceIds: s_humanAndAllRaces,
            UnlockScrollCode: string.Empty,
            CastLockSeconds: 0f),
    ]);

    /// <summary>Total learnable mastery ranks summed across all registered skills.</summary>
    public static int TotalLearnableRanks { get; } = ComputeTotalLearnableRanks();

    /// <summary>Total cumulative skill points required to upgrade every registered skill from Rank 1 to MaxRank.</summary>
    public static int TotalUpgradeCost { get; } = ComputeTotalUpgradeCost();

    /// <summary>
    /// Legacy class-gate helper preserved for compatibility; forwards to race access with default human race (<c>1</c>) at Lv 1.
    /// </summary>
    public static bool CanCharacterAccessSkill(
        SkillDefinition skill,
        HeroArchetypeClass heroClass,
        CharacterTraits traits,
        CharacterSkillMask unlockedMask) =>
        CanRaceAccessSkill(skill, raceId: 1, level: 99, heroClass, traits, unlockedMask);

    /// <summary>
    /// Returns <see langword="true"/> when a character of <paramref name="raceId"/> at <paramref name="level"/>
    /// (or with legacy class traits / unlocked mask) may learn and cast <paramref name="skill"/> (ADR-048).
    /// </summary>
    public static bool CanRaceAccessSkill(
        SkillDefinition skill,
        ushort raceId,
        ushort level,
        HeroArchetypeClass heroClass,
        CharacterTraits traits,
        CharacterSkillMask unlockedMask)
    {
        ArgumentNullException.ThrowIfNull(skill);
        if (CharacterSkillMasks.HasSkill(unlockedMask, skill.Id))
        {
            return true;
        }

        if (skill.IsAllowedForRace(raceId) && level >= skill.MinLevel)
        {
            return true;
        }

        return (traits & CharacterTraits.ClassAdvanced) != 0 && skill.RequiredClass == heroClass;
    }

    /// <summary>
    /// Collects every skill visible in the character's race skill book (sorted by <see cref="SkillDefinition.MinLevel"/>, then <see cref="SkillDefinition.Id"/>).
    /// </summary>
    public static void CollectCharacterSkills(
        HeroArchetypeClass heroClass,
        CharacterTraits traits,
        CharacterSkillMask unlockedMask,
        List<SkillDefinition> destination,
        ushort raceId = 1)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear();

        ReadOnlySpan<SkillDefinition> all = Skills.All;
        for (int i = 0; i < all.Length; i++)
        {
            SkillDefinition skill = all[i];
            if (skill.IsAllowedForRace(raceId) ||
                CharacterSkillMasks.HasSkill(unlockedMask, skill.Id) ||
                ((traits & CharacterTraits.ClassAdvanced) != 0 && skill.RequiredClass == heroClass))
            {
                destination.Add(skill);
            }
        }

        destination.Sort(static (a, b) =>
        {
            int cmp = a.MinLevel.CompareTo(b.MinLevel);
            return cmp != 0 ? cmp : a.Id.CompareTo(b.Id);
        });
    }

    private static int ComputeTotalLearnableRanks()
    {
        int sum = 0;
        ReadOnlySpan<SkillDefinition> all = Skills.All;
        for (int i = 0; i < all.Length; i++)
        {
            sum += all[i].MaxRank;
        }

        return sum;
    }

    private static int ComputeTotalUpgradeCost()
    {
        int sum = 0;
        ReadOnlySpan<SkillDefinition> all = Skills.All;
        for (int i = 0; i < all.Length; i++)
        {
            sum += CharacterProgressionPolicy.GetCumulativeUpgradeCost(all[i].MaxRank, all[i].IsPassive);
        }

        return sum;
    }
}
