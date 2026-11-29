// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Data.Registry;

namespace Carbon.Items.Progression;

/// <summary>
/// Central AOT registry of active class-gated skills indexed by open <see cref="ushort"/> identifier.
/// </summary>
public static class SkillCatalog
{
    /// <summary>360-degree spinning cleave skill identifier (<see cref="HeroArchetypeClass.Vanguard"/>).</summary>
    public const ushort WhirlwindId = 1;

    /// <summary>Long-range crystal shockwave cone skill identifier (<see cref="HeroArchetypeClass.Arcanist"/>).</summary>
    public const ushort ArcaneNovaId = 2;

    /// <summary>Self restoration + stamina surge burst skill identifier (<see cref="HeroArchetypeClass.Ranger"/>).</summary>
    public const ushort VitalSurgeId = 3;

    /// <summary>Registered active skills ordered cleanly for UI &amp; server lookup.</summary>
    public static DefinitionRegistry<ushort, SkillDefinition> Skills { get; } = new(
    [
        new SkillDefinition(
            Id: WhirlwindId,
            Code: "whirlwind",
            DisplayName: "Whirlwind",
            DefaultKeyLabel: "Q",
            Summary: "360 Cleave Strike",
            AccentHex: "#D4BA82",
            RequiredClass: HeroArchetypeClass.Vanguard,
            EffectKind: SkillEffectKind.ArcStrike,
            ScalingMode: SkillScalingMode.PhysicalWeapon,
            AnimArchetype: SkillAnimArchetype.SpinSlash,
            MaxRank: 5,
            BaseManaCost: 18f,
            ManaPerRank: 3f,
            BaseStaminaCost: 22f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 3.5f,
            CooldownReductionPerRank: 0.35f,
            MinCooldownSeconds: 2.0f,
            Radius: 96f,
            HalfAngleRad: MathF.PI,
            BaseDamageMultiplier: 1.55f,
            DamageBonusRatioPerRank: 0.16f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 120f),
        new SkillDefinition(
            Id: ArcaneNovaId,
            Code: "arcane_nova",
            DisplayName: "Arcane Nova",
            DefaultKeyLabel: "R",
            Summary: "Arcane Shockwave Cone",
            AccentHex: "#6E9ED8",
            RequiredClass: HeroArchetypeClass.Arcanist,
            EffectKind: SkillEffectKind.ArcStrike,
            ScalingMode: SkillScalingMode.ArcaneSpell,
            AnimArchetype: SkillAnimArchetype.ArcaneWave,
            MaxRank: 5,
            BaseManaCost: 30f,
            ManaPerRank: 3f,
            BaseStaminaCost: 10f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 5.0f,
            CooldownReductionPerRank: 0.40f,
            MinCooldownSeconds: 2.4f,
            Radius: 175f,
            HalfAngleRad: 0.72f,
            BaseDamageMultiplier: 2.10f,
            DamageBonusRatioPerRank: 0.16f,
            BaseSelfHealRatio: 0f,
            SelfHealRatioPerRank: 0f,
            BaseStaminaRestore: 0f,
            StaminaRestorePerRank: 0f,
            KnockbackSpeed: 105f),
        new SkillDefinition(
            Id: VitalSurgeId,
            Code: "vital_surge",
            DisplayName: "Vital Surge",
            DefaultKeyLabel: "V",
            Summary: "Restore HP & Stamina",
            AccentHex: "#66B58B",
            RequiredClass: HeroArchetypeClass.Ranger,
            EffectKind: SkillEffectKind.SelfRestore,
            ScalingMode: SkillScalingMode.VitalMaxHealth,
            AnimArchetype: SkillAnimArchetype.SelfAura,
            MaxRank: 5,
            BaseManaCost: 35f,
            ManaPerRank: 3f,
            BaseStaminaCost: 0f,
            StaminaCostPerRank: 0f,
            BaseCooldownSeconds: 8.0f,
            CooldownReductionPerRank: 0.55f,
            MinCooldownSeconds: 3.5f,
            Radius: 0f,
            HalfAngleRad: 0f,
            BaseDamageMultiplier: 0f,
            DamageBonusRatioPerRank: 0f,
            BaseSelfHealRatio: 0.40f,
            SelfHealRatioPerRank: 0.05f,
            BaseStaminaRestore: 45f,
            StaminaRestorePerRank: 7f,
            KnockbackSpeed: 0f),
    ]);

    /// <summary>Total learnable mastery ranks summed across all registered skills.</summary>
    public static int TotalLearnableRanks { get; } = ComputeTotalLearnableRanks();

    /// <summary>
    /// Returns <see langword="true"/> when a character of <paramref name="heroClass"/> with <paramref name="traits"/>
    /// and <paramref name="unlockedMask"/> is permitted to view, learn, and cast <paramref name="skill"/>.
    /// </summary>
    public static bool CanCharacterAccessSkill(
        SkillDefinition skill,
        HeroArchetypeClass heroClass,
        CharacterTraits traits,
        CharacterSkillMask unlockedMask)
    {
        ArgumentNullException.ThrowIfNull(skill);
        if (CharacterSkillMasks.HasSkill(unlockedMask, skill.Id))
        {
            return true;
        }

        return (traits & CharacterTraits.ClassAdvanced) != 0 && skill.RequiredClass == heroClass;
    }

    /// <summary>
    /// Collects every skill accessible to the given character sorted by <see cref="SkillDefinition.Id"/>.
    /// Returns an empty list for starter characters prior to job/class advancement.
    /// </summary>
    public static void CollectCharacterSkills(
        HeroArchetypeClass heroClass,
        CharacterTraits traits,
        CharacterSkillMask unlockedMask,
        List<SkillDefinition> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear();

        ReadOnlySpan<SkillDefinition> all = Skills.All;
        for (int i = 0; i < all.Length; i++)
        {
            if (CanCharacterAccessSkill(all[i], heroClass, traits, unlockedMask))
            {
                destination.Add(all[i]);
            }
        }

        destination.Sort(static (a, b) => a.Id.CompareTo(b.Id));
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
}
