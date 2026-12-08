// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Catalog.Tools;
using Carbon.Progression.Characters;

namespace Carbon.Progression.Skills;

/// <summary>
/// Domain policy resolving always-on passive weapon/tool mastery bonuses from
/// <see cref="CharacterProgressionState"/> and the equipped <see cref="ItemSlot"/>.
/// </summary>
public static class SkillMasteryPolicy
{
    private const float BladeDamagePerRank = 0.12f;
    private const float BladeCritPerRank = 0.025f;
    private const float ToolCombatDamagePerRank = 0.10f;
    private const float UnarmedDamagePerRank = 0.18f;
    private const float UnarmedCritPerRank = 0.025f;
    private const float ArcaneDamagePerRank = 0.14f;
    private const float ArcaneManaReductionPerRank = 0.06f;
    private const float ArcaneMinManaCostRatio = 0.50f;
    private const float BowDamagePerRank = 0.12f;
    private const float BowProjectileSpeedPerRank = 0.06f;
    private const float ToolHarvestBonusPerRank = 0.12f;
    private const float UnarmedHarvestBonusPerRank = 0.10f;

    /// <summary>Evaluates melee or bare-hand combat mastery bonuses for <paramref name="activeSlot"/>.</summary>
    public static MeleeMasteryBonus EvaluateMelee(
        ItemRules rules,
        in ItemSlot activeSlot,
        CharacterProgressionState progression)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(progression);

        if (!activeSlot.IsEmpty && rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? def) && def is not null)
        {
            if ((def.Capabilities & ToolCapabilities.MeleeWeapon) != 0)
            {
                byte bladeRank = progression.GetSkillRank(SkillCatalog.BladeMasteryId);
                return new MeleeMasteryBonus(1f + (bladeRank * BladeDamagePerRank), bladeRank * BladeCritPerRank);
            }

            if ((def.Capabilities & ToolCapabilities.ChopFlora) != 0)
            {
                byte axeRank = progression.GetSkillRank(SkillCatalog.AxeMasteryId);
                return new MeleeMasteryBonus(1f + (axeRank * ToolCombatDamagePerRank), 0f);
            }

            if ((def.Capabilities & ToolCapabilities.MineMineral) != 0)
            {
                byte pickRank = progression.GetSkillRank(SkillCatalog.PickaxeMasteryId);
                return new MeleeMasteryBonus(1f + (pickRank * ToolCombatDamagePerRank), 0f);
            }

            if (def.Category is ItemCategory.Weapon or ItemCategory.Tool)
            {
                return new MeleeMasteryBonus(1f, 0f);
            }
        }

        byte unarmedRank = progression.GetSkillRank(SkillCatalog.UnarmedMasteryId);
        return new MeleeMasteryBonus(1f + (unarmedRank * UnarmedDamagePerRank), unarmedRank * UnarmedCritPerRank);
    }

    /// <summary>Evaluates ranged staff (<see cref="SkillCatalog.ArcaneFocusId"/>) or bow (<see cref="SkillCatalog.BowMasteryId"/>) mastery bonuses.</summary>
    public static RangedMasteryBonus EvaluateRanged(
        ItemArchetype rangedDef,
        CharacterProgressionState progression)
    {
        ArgumentNullException.ThrowIfNull(rangedDef);
        ArgumentNullException.ThrowIfNull(progression);

        bool usesSpellPower = (rangedDef.Capabilities & ToolCapabilities.MagicFocus) != 0;
        if (usesSpellPower)
        {
            byte focusRank = progression.GetSkillRank(SkillCatalog.ArcaneFocusId);
            return new RangedMasteryBonus(
                DamageMultiplier: 1f + (focusRank * ArcaneDamagePerRank),
                ManaCostMultiplier: MathF.Max(ArcaneMinManaCostRatio, 1f - (focusRank * ArcaneManaReductionPerRank)),
                ProjectileSpeedMultiplier: 1f,
                UsesSpellPower: true);
        }

        byte bowRank = progression.GetSkillRank(SkillCatalog.BowMasteryId);
        return new RangedMasteryBonus(
            DamageMultiplier: 1f + (bowRank * BowDamagePerRank),
            ManaCostMultiplier: 1f,
            ProjectileSpeedMultiplier: 1f + (bowRank * BowProjectileSpeedPerRank),
            UsesSpellPower: false);
    }

    /// <summary>Evaluates prop-harvesting speed multiplier from Axe, Pickaxe, or Unarmed mastery.</summary>
    public static float EvaluateHarvestMultiplier(
        ItemRules rules,
        in ItemSlot activeSlot,
        CharacterProgressionState progression,
        ToolTargetKind targetKind)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(progression);

        if (activeSlot.IsEmpty)
        {
            return targetKind == ToolTargetKind.Flora
                ? 1f + (progression.GetSkillRank(SkillCatalog.UnarmedMasteryId) * UnarmedHarvestBonusPerRank)
                : 1f;
        }

        if (!rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? def) || def is null)
        {
            return 1f;
        }

        if (targetKind == ToolTargetKind.Flora && (def.Capabilities & ToolCapabilities.ChopFlora) != 0)
        {
            return 1f + (progression.GetSkillRank(SkillCatalog.AxeMasteryId) * ToolHarvestBonusPerRank);
        }

        if (targetKind == ToolTargetKind.Mineral && (def.Capabilities & ToolCapabilities.MineMineral) != 0)
        {
            return 1f + (progression.GetSkillRank(SkillCatalog.PickaxeMasteryId) * ToolHarvestBonusPerRank);
        }

        return 1f;
    }

    /// <summary>Evaluates damage and effective tool tier when swinging <paramref name="activeSlot"/> at a placed structure.</summary>
    public static float EvaluateStructureDamage(
        ItemRules rules,
        in ItemSlot activeSlot,
        CharacterProgressionState progression,
        bool isWoodStructure,
        out byte toolTier)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(progression);

        toolTier = 1;
        if (activeSlot.IsEmpty || !rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? toolDef) || toolDef is null)
        {
            return 20f;
        }

        toolTier = Math.Max((byte)1, toolDef.HarvestTier);
        if (isWoodStructure && (toolDef.Capabilities & ToolCapabilities.ChopFlora) != 0)
        {
            return MathF.Max(40f, toolDef.FloraHarvestDamage) *
                   (1f + (progression.GetSkillRank(SkillCatalog.AxeMasteryId) * ToolHarvestBonusPerRank));
        }

        if (!isWoodStructure && (toolDef.Capabilities & ToolCapabilities.MineMineral) != 0)
        {
            return MathF.Max(45f, toolDef.MineralHarvestDamage) *
                   (1f + (progression.GetSkillRank(SkillCatalog.PickaxeMasteryId) * ToolHarvestBonusPerRank));
        }

        return MathF.Max(15f, toolDef.BaseDamage * 0.7f);
    }
}
