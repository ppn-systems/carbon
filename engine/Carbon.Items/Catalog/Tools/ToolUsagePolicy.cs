// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;

namespace Carbon.Items.Catalog.Tools;

/// <summary>
/// Central domain policy governing tool durability wear and wrong-tool misuse penalties. An item never strikes at 0
/// durability: it is destroyed by the wear step that empties it (ADR-035, <see cref="DurabilityWear"/>).
/// </summary>
public static class ToolUsagePolicy
{

    /// <summary>
    /// Returns the item a player of <paramref name="playerLevel"/> can actually wield from <paramref name="slot"/>:
    /// the slot itself, or <see cref="ItemSlot.Empty"/> (bare hands) when it holds an equippable item (weapon or tool)
    /// whose required level is not met, so an under-levelled item gives no damage and no harvest tier.
    /// </summary>
    public static ItemSlot GetWieldable(ItemRules rules, in ItemSlot slot, ushort playerLevel)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return !slot.IsEmpty &&
            rules.Items.TryGet(slot.ItemId, out ItemArchetype? def) &&
            def.EquipSlot != EquipmentSlotKind.None &&
            playerLevel < def.RequiredLevel
            ? ItemSlot.Empty
            : slot;
    }

    /// <summary>Highest flora tier an empty hand can punch down (oak, birch, willow, palm and acacia trees).</summary>
    public const byte BareHandFloraTier = 1;

    /// <summary>Damage of a bare-hand punch on a tree the hand can fell: slow, so the first axe is the obvious goal.</summary>
    public const float BareHandTreeDamage = 8f;

    /// <summary>
    /// Evaluates melee combat damage and durability wear for <paramref name="slot"/>.
    /// </summary>
    public static CombatStrikeEvaluation EvaluateCombatStrike(ItemRules rules, in ItemSlot slot)
    {
        ArgumentNullException.ThrowIfNull(rules);
        float upgradeMult = ItemEnhancementPolicy.GetStatMultiplier(rules, ItemEnhancementPolicy.GetUpgradeLevel(in slot));
        float enchantMult = 1f + (rules.Enchantments.SumEffect(in slot, EnchantEffect.WeaponDamagePercent) * 0.01f);
        float baseDamage = rules.GetWeaponBaseDamage(slot.ItemId) * upgradeMult * enchantMult;
        if (slot.IsEmpty || !rules.Items.TryGet(slot.ItemId, out ItemArchetype? def) || def.MaxDurability <= 0f)
        {
            return new CombatStrikeEvaluation(baseDamage, 0f, ToolStrikeOutcome.Optimal);
        }

        float loss = def.Category == ItemCategory.Weapon ? 1.5f : 2.2f;
        return new CombatStrikeEvaluation(baseDamage, loss, ToolStrikeOutcome.Optimal);
    }

    /// <summary>
    /// Evaluates harvest potency, effective tier, blade wear, and misuse warnings for striking a world prop.
    /// </summary>
    public static PropStrikeEvaluation EvaluatePropStrike(
        ItemRules rules,
        in ItemSlot slot,
        ToolTargetKind targetKind,
        byte propRequiredTier)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (targetKind == ToolTargetKind.Combat)
        {
            CombatStrikeEvaluation combat = EvaluateCombatStrike(rules, in slot);
            return new PropStrikeEvaluation(combat.Damage, 0, combat.DurabilityLoss, combat.Outcome);
        }

        ItemArchetype? def = null;
        bool hasDef = !slot.IsEmpty && rules.Items.TryGet(slot.ItemId, out def);
        bool isDurabilityTool = hasDef && def is not null && def.MaxDurability > 0f;
        float upgradeMult = ItemEnhancementPolicy.GetStatMultiplier(rules, ItemEnhancementPolicy.GetUpgradeLevel(in slot));

        // Bare hands: anything up to tier 1 flora comes down, trees only slowly (a fresh character starts with nothing).
        if (slot.IsEmpty && targetKind == ToolTargetKind.Flora && propRequiredTier > 0 && propRequiredTier <= BareHandFloraTier)
        {
            return new PropStrikeEvaluation(BareHandTreeDamage, BareHandFloraTier, 0f, ToolStrikeOutcome.Optimal);
        }

        if (def is { Category: ItemCategory.Weapon })
        {
            if (targetKind == ToolTargetKind.Mineral)
            {
                return new PropStrikeEvaluation(0f, 0, 6.0f, ToolStrikeOutcome.BladeBluntOnStone);
            }

            return new PropStrikeEvaluation(12f * upgradeMult, 1, 4.5f, ToolStrikeOutcome.SwordMisuseOnWood);
        }

        if (def is { Category: ItemCategory.Tool } && targetKind == ToolTargetKind.Mineral && (def.Capabilities & ToolCapabilities.MineMineral) == 0)
        {
            return new PropStrikeEvaluation(0f, 0, 4.0f, ToolStrikeOutcome.BladeBluntOnStone);
        }

        if (def is { Category: ItemCategory.Tool } && targetKind == ToolTargetKind.Flora && (def.Capabilities & ToolCapabilities.MineMineral) != 0 && (def.Capabilities & ToolCapabilities.ChopFlora) == 0)
        {
            float pickOnWoodDmg = def.FloraHarvestDamage * 0.72f * upgradeMult * GetHarvestEnchantMultiplier(rules, in slot, targetKind);
            if (def.HarvestTier < propRequiredTier)
            {
                return new PropStrikeEvaluation(0f, def.HarvestTier, 1.5f, ToolStrikeOutcome.InsufficientTier);
            }

            return new PropStrikeEvaluation(pickOnWoodDmg, def.HarvestTier, 2.0f, ToolStrikeOutcome.Optimal);
        }

        float dmg = (targetKind == ToolTargetKind.Mineral
            ? rules.GetMineralHarvestDamage(slot.ItemId)
            : rules.GetFloraHarvestDamage(slot.ItemId)) * upgradeMult * GetHarvestEnchantMultiplier(rules, in slot, targetKind);
        byte tier = def?.HarvestTier ?? 0;

        if (tier < propRequiredTier)
        {
            return new PropStrikeEvaluation(0f, tier, isDurabilityTool ? 1.5f : 0f, ToolStrikeOutcome.InsufficientTier);
        }

        return new PropStrikeEvaluation(dmg, tier, isDurabilityTool ? 1.0f : 0f, ToolStrikeOutcome.Optimal);
    }

    /// <summary>
    /// Evaluates a strike that digs up a tree stump (ADR-040 D1): a pickaxe digs at its full mineral damage, an axe at
    /// <paramref name="axeEfficiency"/> of its wood damage, and bare hands (or anything else) at
    /// <paramref name="bareHandDamage"/>, slowly but never blocked. A stump needs no tool tier. Tools wear as usual and a
    /// blade dulls, as on wood.
    /// </summary>
    /// <param name="rules">Item tables.</param>
    /// <param name="slot">The held item (empty: bare hands).</param>
    /// <param name="bareHandDamage">Damage of a strike without a digging tool (<c>props.json</c> <c>trees.dig</c>).</param>
    /// <param name="axeEfficiency">Share of an axe's wood damage dealt to a stump.</param>
    /// <returns>The evaluation.</returns>
    public static PropStrikeEvaluation EvaluateStumpDig(ItemRules rules, in ItemSlot slot, float bareHandDamage, float axeEfficiency)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (slot.IsEmpty || !rules.Items.TryGet(slot.ItemId, out ItemArchetype? def))
        {
            return new PropStrikeEvaluation(bareHandDamage, 0, 0f, ToolStrikeOutcome.Optimal);
        }

        float upgradeMult = ItemEnhancementPolicy.GetStatMultiplier(rules, ItemEnhancementPolicy.GetUpgradeLevel(in slot));
        float wear = def.MaxDurability > 0f ? 1.0f : 0f;
        if (def.Category == ItemCategory.Weapon)
        {
            return new PropStrikeEvaluation(bareHandDamage, 0, 4.5f, ToolStrikeOutcome.SwordMisuseOnWood);
        }

        if ((def.Capabilities & ToolCapabilities.MineMineral) != 0)
        {
            return new PropStrikeEvaluation(MathF.Max(bareHandDamage, rules.GetMineralHarvestDamage(slot.ItemId) * upgradeMult * GetHarvestEnchantMultiplier(rules, in slot, ToolTargetKind.Mineral)), def.HarvestTier, wear, ToolStrikeOutcome.Optimal);
        }

        if ((def.Capabilities & ToolCapabilities.ChopFlora) != 0)
        {
            return new PropStrikeEvaluation(MathF.Max(bareHandDamage, rules.GetFloraHarvestDamage(slot.ItemId) * axeEfficiency * upgradeMult * GetHarvestEnchantMultiplier(rules, in slot, ToolTargetKind.Flora)), def.HarvestTier, wear, ToolStrikeOutcome.Optimal);
        }

        return new PropStrikeEvaluation(bareHandDamage, 0, wear, ToolStrikeOutcome.Optimal);
    }

    /// <summary>
    /// Gets the harvest damage multiplier of the enchant lines on <paramref name="slot"/> (ADR-052): Efficiency on every
    /// prop, plus Lumberjack on flora or Prospector on minerals.
    /// </summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="slot">Held tool.</param>
    /// <param name="targetKind">What is struck.</param>
    /// <returns><c>1</c> plus the summed percent.</returns>
    public static float GetHarvestEnchantMultiplier(ItemRules rules, in ItemSlot slot, ToolTargetKind targetKind)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (slot.Enchantments.PackedLines == 0UL)
        {
            return 1f;
        }

        EnchantmentCatalog enchants = rules.Enchantments;
        float percent = enchants.SumEffect(in slot, EnchantEffect.HarvestDamagePercent) + targetKind switch
        {
            ToolTargetKind.Flora => enchants.SumEffect(in slot, EnchantEffect.FloraHarvestPercent),
            ToolTargetKind.Mineral => enchants.SumEffect(in slot, EnchantEffect.MineralHarvestPercent),
            ToolTargetKind.Combat => 0f,
            _ => 0f,
        };
        return 1f + (percent * 0.01f);
    }
}
