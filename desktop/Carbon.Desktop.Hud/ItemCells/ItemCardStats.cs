// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Data.Registry;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.ItemCells;

/// <summary>
/// The stat rows of a card: one row per stat that is not zero, the value at the piece's forge level, and beside the piece
/// it would replace the signed difference.
/// </summary>
internal static class ItemCardStats
{
    private const string None = "–";

    /// <summary>Appends the rows of <paramref name="item"/>, compared with <paramref name="worn"/> when that is not empty.</summary>
    public static void Append(
        ItemRules rules, ItemArchetype def, ItemCatalogEntry? entry, in ItemSlot item, in ItemSlot worn,
        DefinitionRegistry<ushort, SkillDefinition>? skills, ItemCardContent content)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(def);
        ArgumentNullException.ThrowIfNull(content);
        float mult = ItemEnhancementPolicy.GetStatMultiplier(rules, ItemEnhancementPolicy.GetUpgradeLevel(in item));
        float wornMult = 1f;
        ItemArchetype? other = null;
        if (!worn.IsEmpty && rules.Items.TryGet(worn.ItemId, out other))
        {
            wornMult = ItemEnhancementPolicy.GetStatMultiplier(rules, ItemEnhancementPolicy.GetUpgradeLevel(in worn));
        }

        content.Group();
        if (other is not null)
        {
            content.Compares = true;
            content.Note(CompareLine(rules, def, other, mult, wornMult, in worn), UiPalette.TextMuted);
        }

        if (def.Category is ItemCategory.Weapon or ItemCategory.Tool)
        {
            Row(content, "tooltip.stat.damage", def.BaseDamage * mult, other is null ? null : other.BaseDamage * wornMult);
        }

        if (def.Category == ItemCategory.Weapon)
        {
            Row(content, "tooltip.stat.range", def.AttackRange, other?.AttackRange);
            Row(content, "tooltip.stat.crit", def.CritChance * 100f, other is null ? null : other.CritChance * 100f, "%");
            Row(content, "tooltip.stat.mana_cost", def.AttackManaCost, other?.AttackManaCost, lowerIsBetter: true);
            Row(content, "tooltip.stat.attack_speed", def.AttackSpeedBonus * 100f, other is null ? null : other.AttackSpeedBonus * 100f, "%", sign: true);
        }

        // Shown only when it says something the tier in the head does not.
        if (def.Category == ItemCategory.Tool && def.HarvestTier != (entry?.Tier ?? 0))
        {
            Row(content, "tooltip.stat.harvest_tier", def.HarvestTier, null);
        }

        if (def.Category is ItemCategory.Armor or ItemCategory.Accessory)
        {
            Row(content, "tooltip.stat.defense", def.ArmorDefense * mult, other is null ? null : other.ArmorDefense * wornMult);
        }

        if (def.Category is ItemCategory.Armor or ItemCategory.Accessory or ItemCategory.Weapon)
        {
            Row(content, "tooltip.stat.health", def.BonusHealth * mult, other is null ? null : other.BonusHealth * wornMult, sign: true);
            Row(content, "tooltip.stat.mana", def.BonusMana * mult, other is null ? null : other.BonusMana * wornMult, sign: true);
        }

        if (def.Category == ItemCategory.Consumable && def.UnlocksSkillId == 0 && !def.ResetsAttributes)
        {
            Row(content, "tooltip.stat.heal", def.HealHealth, null, sign: true);
            Row(content, "tooltip.stat.restore_mana", def.RestoreMana, null, sign: true);
            Row(content, "tooltip.stat.restore_stamina", def.RestoreStamina, null, sign: true);
        }

        Row(content, "tooltip.stat.ward", def.BlindnessWard * 100f, other is null ? null : other.BlindnessWard * 100f, "%");
        Row(content, "tooltip.stat.fuel", rules.RecipeCatalog.Smelting.FuelSmeltsOf(item.ItemId), null);
        Row(content, "tooltip.stat.max_gear_tier", rules.Enchantments.GetMaxItemTier(item.ItemId), null);
        AppendProtection(rules, item.ItemId, content);
        if (def.UnlocksSkillId != 0 && skills is not null && skills.TryGet(def.UnlocksSkillId, out SkillDefinition? skill))
        {
            Row(content, "tooltip.stat.max_rank", skill.MaxRank, null);
        }
    }

    // The forge level from which a protection scroll is spent on an attempt.
    private static void AppendProtection(ItemRules rules, uint itemId, ItemCardContent content)
    {
        foreach (EnhancementProtection protection in rules.Enhancement.Protections)
        {
            if (protection.ItemId == itemId)
            {
                string level = "+" + rules.Enhancement.DowngradeMinLevel.ToString(CultureInfo.InvariantCulture);
                content.Stat(GameText.Get("tooltip.stat.protects_from"), level, UiPalette.TextPrimary);
                return;
            }
        }
    }

    // "Iron Sword +4", or "Same stats" when no row below carries a difference.
    private static string CompareLine(ItemRules rules, ItemArchetype def, ItemArchetype other, float mult, float wornMult, in ItemSlot worn)
    {
        string name = rules.ItemCatalog.TryGet(worn.ItemId, out ItemCatalogEntry? entry) ? GameText.ItemName(entry.Code, other.DisplayName) : other.DisplayName;
        byte level = ItemEnhancementPolicy.GetUpgradeLevel(in worn);
        if (level > 0)
        {
            name = GameText.Format("inventory.enhanced_name", new TextArg("name", name), new TextArg("level", level));
        }

        bool same = Round(def.BaseDamage * mult) == Round(other.BaseDamage * wornMult) &&
            Round(def.AttackRange) == Round(other.AttackRange) &&
            Round(def.CritChance * 100f) == Round(other.CritChance * 100f) &&
            Round(def.AttackManaCost) == Round(other.AttackManaCost) &&
            Round(def.AttackSpeedBonus * 100f) == Round(other.AttackSpeedBonus * 100f) &&
            Round(def.ArmorDefense * mult) == Round(other.ArmorDefense * wornMult) &&
            Round(def.BonusHealth * mult) == Round(other.BonusHealth * wornMult) &&
            Round(def.BonusMana * mult) == Round(other.BonusMana * wornMult) &&
            Round(def.BlindnessWard * 100f) == Round(other.BlindnessWard * 100f);
        return GameText.Format(same ? "tooltip.compare.same" : "tooltip.compare.header", new TextArg("name", name));
    }

    private static long Round(float value) => (long)MathF.Round(value);

    // Both sides are rounded first, so the difference matches the two numbers the two cards show.
    private static void Row(
        ItemCardContent content, string key, float value, float? worn, string unit = "", bool sign = false, bool lowerIsBetter = false)
    {
        long own = Round(value);
        long other = worn is { } w ? Round(w) : own;
        if (own == 0 && other == 0)
        {
            return;
        }

        string text = own == 0
            ? None
            : (sign && own > 0 ? "+" : string.Empty) + own.ToString(CultureInfo.InvariantCulture) + unit;
        long delta = own - other;
        content.Stat(
            GameText.Get(key),
            text,
            UiPalette.TextPrimary,
            delta == 0 ? string.Empty : Math.Abs(delta).ToString(CultureInfo.InvariantCulture),
            Math.Sign(delta),
            (delta > 0) != lowerIsBetter);
    }
}
