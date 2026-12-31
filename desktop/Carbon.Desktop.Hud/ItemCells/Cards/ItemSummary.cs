// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Survival.Food;

namespace Carbon.Desktop.Hud.ItemCells.Cards;

/// <summary>One line saying what an item does, for a page with no room for its card.</summary>
internal static class ItemSummary
{
    /// <summary>
    /// Gets the stats or restore values of <paramref name="itemId"/>, else its food value, else its hint. Empty when it
    /// has none.
    /// </summary>
    public static string Of(SyncedItemCatalog items, uint itemId, SyncedFoodCatalog? foods)
    {
        ArgumentNullException.ThrowIfNull(items);
        ItemRules rules = items.Rules;
        _ = rules.Items.TryGet(itemId, out ItemArchetype? def);
        string? stats = def is null ? null : Stats(def);
        if (stats is not null)
        {
            return stats;
        }

        if (foods is not null && foods.TryGet(items, itemId, out FoodDefinition? food))
        {
            return SyncedFoodCatalog.FormatTooltip(food, 0f);
        }

        return def is null || !rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry)
            ? string.Empty
            : GameText.ItemHint(entry.Code, def.ActionHint);
    }

    private static string? Stats(ItemArchetype def) => def.Category switch
    {
        ItemCategory.Weapon => GameText.Format("tooltip.weapon", Num("damage", def.BaseDamage), Num("range", def.AttackRange)) +
            (def.BonusMana > 0f ? "  " + GameText.Format("tooltip.bonus_mp", Num("value", def.BonusMana)) : string.Empty),
        ItemCategory.Armor => GameText.Format("tooltip.armor", Num("defense", def.ArmorDefense)) + Bonuses(def),
        ItemCategory.Tool => GameText.Format("tooltip.tool", new TextArg("tier", def.HarvestTier), Num("damage", def.BaseDamage)),
        ItemCategory.Consumable when def.UnlocksSkillId > 0 => GameText.Get("tooltip.skill_scroll"),
        ItemCategory.Consumable when def.ResetsAttributes => GameText.Get("tooltip.respec_consumable"),
        ItemCategory.Consumable when def.HealHealth > 0f || def.RestoreMana > 0f || def.RestoreStamina > 0f =>
            GameText.Format("tooltip.restores", Num("hp", def.HealHealth), Num("mp", def.RestoreMana), Num("st", def.RestoreStamina)),
        ItemCategory.Accessory => Accessory(def),
        ItemCategory.None or ItemCategory.Resource or ItemCategory.Consumable or ItemCategory.Placeable or ItemCategory.Quest or _ => null,
    };

    // The stats CharacterStatCalculator applies from an accessory slot; a piece with none says which slot it takes.
    private static string Accessory(ItemArchetype def)
    {
        string line = (def.ArmorDefense > 0f ? GameText.Format("tooltip.armor", Num("defense", def.ArmorDefense)) : string.Empty) + Bonuses(def);
        return line.Length > 0 ? line.TrimStart() : GameText.Get("tooltip.accessory");
    }

    private static string Bonuses(ItemArchetype def) =>
        (def.BonusHealth > 0f ? "  " + GameText.Format("tooltip.bonus_hp", Num("value", def.BonusHealth)) : string.Empty) +
        (def.BonusMana > 0f ? "  " + GameText.Format("tooltip.bonus_mp", Num("value", def.BonusMana)) : string.Empty);

    private static TextArg Num(string name, float value) => new(name, (long)MathF.Round(value));
}
