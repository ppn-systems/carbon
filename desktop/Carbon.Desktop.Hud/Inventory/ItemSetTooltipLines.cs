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
using Carbon.Items.Sets;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// The set part of an item tooltip (ADR-087 D7): the set's name, how many pieces are worn and its thresholds, the reached
/// ones highlighted. For armor that is not worn it also lists the thresholds that swapping it in would gain or lose.
/// </summary>
internal static class ItemSetTooltipLines
{
    private const int ArmorSlotCount = PlayerInventoryLayout.FeetSlot - PlayerInventoryLayout.HeadSlot + 1;

    /// <summary>Appends the lines for the hovered item.</summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="itemId">Hovered item.</param>
    /// <param name="slotIndex">Inventory slot of the hovered item.</param>
    /// <param name="inventory">The local player's slots; empty when unknown.</param>
    /// <param name="output">Tooltip lines.</param>
    public static void Append(ItemRules rules, uint itemId, int slotIndex, ReadOnlySpan<ItemSlot> inventory, List<ItemTooltipLine> output)
    {
        Span<uint> worn = stackalloc uint[ArmorSlotCount];
        CopyWorn(inventory, worn);
        _ = rules.ItemSets.TryGetByItem(itemId, out ItemSetDefinition? set);
        if (set is not null)
        {
            int pieces = Count(set, worn);
            output.Add(new ItemTooltipLine(
                GameText.Format("item_set.header", new TextArg("name", SetName(set)), new TextArg("worn", pieces), new TextArg("total", set.ItemIds.Length)),
                UiPalette.TextWarm));
            foreach (ItemSetThreshold threshold in set.Thresholds)
            {
                output.Add(new ItemTooltipLine(
                    GameText.Format("item_set.threshold", new TextArg("pieces", threshold.Pieces), new TextArg("bonus", Describe(threshold))),
                    pieces >= threshold.Pieces ? UiPalette.SuccessText : UiPalette.TextMuted,
                    GameFontRole.Numeric));
            }
        }

        if (inventory.IsEmpty ||
            !rules.Items.TryGet(itemId, out ItemArchetype? def) ||
            def.EquipSlot is not (EquipmentSlotKind.Head or EquipmentSlotKind.Chest or EquipmentSlotKind.Legs or EquipmentSlotKind.Feet))
        {
            return;
        }

        int target = def.EquipSlot - EquipmentSlotKind.Head;
        uint replaced = worn[target];
        if (slotIndex == PlayerInventoryLayout.HeadSlot + target || replaced == itemId)
        {
            return;
        }

        Span<uint> after = stackalloc uint[ArmorSlotCount];
        worn.CopyTo(after);
        after[target] = itemId;
        _ = rules.ItemSets.TryGetByItem(replaced, out ItemSetDefinition? replacedSet);
        AppendChanges(set, worn, after, output);
        if (!ReferenceEquals(replacedSet, set))
        {
            AppendChanges(replacedSet, worn, after, output);
        }
    }

    /// <summary>Copies the item ids of the four armor slots (0 = empty) out of <paramref name="inventory"/>.</summary>
    /// <param name="inventory">The player's slots.</param>
    /// <param name="worn">Receives head, chest, legs and feet.</param>
    public static void CopyWorn(ReadOnlySpan<ItemSlot> inventory, Span<uint> worn)
    {
        for (int i = 0; i < ArmorSlotCount; i++)
        {
            int slot = PlayerInventoryLayout.HeadSlot + i;
            worn[i] = slot < inventory.Length && !inventory[slot].IsEmpty ? inventory[slot].ItemId : 0U;
        }
    }

    private static void AppendChanges(ItemSetDefinition? set, ReadOnlySpan<uint> worn, ReadOnlySpan<uint> after, List<ItemTooltipLine> output)
    {
        if (set is null)
        {
            return;
        }

        int now = Count(set, worn);
        int then = Count(set, after);
        foreach (ItemSetThreshold threshold in set.Thresholds)
        {
            bool had = now >= threshold.Pieces;
            bool has = then >= threshold.Pieces;
            if (had == has)
            {
                continue;
            }

            output.Add(new ItemTooltipLine(
                GameText.Format(
                    has ? "item_set.gain" : "item_set.lose",
                    new TextArg("set", SetName(set)),
                    new TextArg("pieces", threshold.Pieces),
                    new TextArg("bonus", Describe(threshold))),
                has ? UiPalette.SuccessText : UiPalette.DangerBorder));
        }
    }

    private static int Count(ItemSetDefinition set, ReadOnlySpan<uint> worn)
    {
        int count = 0;
        foreach (uint itemId in worn)
        {
            if (set.ItemIds.Contains(itemId))
            {
                count++;
            }
        }

        return count;
    }

    private static string SetName(ItemSetDefinition set)
    {
        string key = "item_set." + set.Id;
        string text = GameText.Get(key);
        return string.Equals(text, key, StringComparison.Ordinal) ? set.Name : text;
    }

    private static string Describe(ItemSetThreshold threshold)
    {
        string key = threshold.Stat switch
        {
            ItemSetStat.StaminaRegenPercent => "item_set.stat.stamina_regen",
            ItemSetStat.MoveSpeedPercent => "item_set.stat.move_speed",
            ItemSetStat.ArmorPercent => "item_set.stat.armor",
            ItemSetStat.MaxHealthPercent => "item_set.stat.max_health",
            ItemSetStat.MaxManaPercent => "item_set.stat.max_mana",
            ItemSetStat.CritChancePercent => "item_set.stat.crit_chance",
            ItemSetStat.ThornsPercent => "item_set.stat.thorns",
            ItemSetStat.DamagePercent => "item_set.stat.damage",
            ItemSetStat.AttackSpeedPercent => "item_set.stat.attack_speed",
            ItemSetStat.None or _ => "tooltip.category.item",
        };
        return GameText.Format(key, new TextArg("value", threshold.Value.ToString("0.#", CultureInfo.InvariantCulture)));
    }
}
