// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// The comparison part of a gear tooltip: the signed difference, stat by stat, between the hovered piece and the one it
/// would replace, both at their forge level.
/// </summary>
internal static class ItemComparison
{
    /// <summary>
    /// Returns the worn piece that equipping <paramref name="slot"/> would replace: the armor or accessory slot quick-equip
    /// would use, or the held weapon. Empty when the hovered piece is worn itself or nothing would be replaced.
    /// </summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="slot">Hovered item.</param>
    /// <param name="slotIndex">Inventory slot of the hovered item, or negative for an item that is not in the inventory.</param>
    /// <param name="inventory">The player's slots; empty when unknown.</param>
    /// <param name="heldSlot">The selected hotbar slot, or negative when unknown.</param>
    public static ItemSlot FindWorn(ItemRules rules, in ItemSlot slot, int slotIndex, ReadOnlySpan<ItemSlot> inventory, int heldSlot)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (slot.IsEmpty || inventory.IsEmpty || slotIndex >= PlayerInventoryLayout.BagLimit ||
            !rules.Items.TryGet(slot.ItemId, out ItemArchetype? def))
        {
            return ItemSlot.Empty;
        }

        int target = def.Category switch
        {
            ItemCategory.Weapon => heldSlot,
            ItemCategory.Armor or ItemCategory.Accessory => PlayerInventoryLayout.GetQuickEquipSlotIndex(inventory, def.EquipSlot),
            ItemCategory.None or ItemCategory.Resource or ItemCategory.Consumable or ItemCategory.Tool
                or ItemCategory.Placeable or ItemCategory.Quest or _ => -1,
        };
        if (target < 0 || target >= inventory.Length || target == slotIndex || inventory[target].IsEmpty)
        {
            return ItemSlot.Empty;
        }

        return rules.Items.TryGet(inventory[target].ItemId, out ItemArchetype? worn) && worn.Category == def.Category
            ? inventory[target]
            : ItemSlot.Empty;
    }

    /// <summary>Appends the difference lines of <paramref name="slot"/> against <paramref name="worn"/>.</summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="slot">Hovered item.</param>
    /// <param name="worn">The piece it would replace; empty appends nothing.</param>
    /// <param name="output">Tooltip lines.</param>
    public static void Append(ItemRules rules, in ItemSlot slot, in ItemSlot worn, List<ItemTooltipLine> output)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(output);
        if (worn.IsEmpty ||
            !rules.Items.TryGet(slot.ItemId, out ItemArchetype? def) ||
            !rules.Items.TryGet(worn.ItemId, out ItemArchetype? wornDef))
        {
            return;
        }

        float mult = ItemEnhancementPolicy.GetStatMultiplier(rules, ItemEnhancementPolicy.GetUpgradeLevel(in slot));
        float wornMult = ItemEnhancementPolicy.GetStatMultiplier(rules, ItemEnhancementPolicy.GetUpgradeLevel(in worn));
        _ = rules.ItemCatalog.TryGet(worn.ItemId, out ItemCatalogEntry? entry);
        string name = entry is null ? wornDef.DisplayName : GameText.ItemName(entry.Code, wornDef.DisplayName);
        output.Add(new ItemTooltipLine(GameText.Format("tooltip.compare.header", new TextArg("name", name)), UiPalette.TextWarm));

        int before = output.Count;
        if (def.Category == ItemCategory.Weapon)
        {
            Difference("tooltip.compare.damage", def.BaseDamage * mult, wornDef.BaseDamage * wornMult, output);
            Difference("tooltip.compare.range", def.AttackRange, wornDef.AttackRange, output);
            Difference("tooltip.compare.crit", def.CritChance * 100f, wornDef.CritChance * 100f, output);
        }

        Difference("tooltip.compare.defense", def.ArmorDefense * mult, wornDef.ArmorDefense * wornMult, output);
        Difference("tooltip.compare.hp", def.BonusHealth * mult, wornDef.BonusHealth * wornMult, output);
        Difference("tooltip.compare.mp", def.BonusMana * mult, wornDef.BonusMana * wornMult, output);
        if (output.Count == before)
        {
            output.Add(new ItemTooltipLine(GameText.Get("tooltip.compare.same"), UiPalette.TextMuted));
        }
    }

    // Both sides are rounded first, so the difference matches the two numbers the tooltips show.
    private static void Difference(string key, float hovered, float worn, List<ItemTooltipLine> output)
    {
        long delta = (long)MathF.Round(hovered) - (long)MathF.Round(worn);
        if (delta == 0)
        {
            return;
        }

        output.Add(new ItemTooltipLine(
            GameText.Format(key, new TextArg("delta", delta.ToString("+0;-0", CultureInfo.InvariantCulture))),
            delta > 0 ? UiPalette.SuccessText : UiPalette.DangerText,
            GameFontRole.Numeric));
    }
}
