// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Items.Sockets;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>Which carried items a forge tab can work on, in the order the list shows them.</summary>
internal static class ForgeEligibility
{
    /// <summary>
    /// Fills <paramref name="eligible"/> with the slots <paramref name="tab"/> works on: worn armor (accessories too when
    /// enchanting), then the hotbar and bag; the gem tab also lists what can be cut or combined, after the gear.
    /// </summary>
    public static void Collect(ItemRules rules, ReadOnlySpan<ItemSlot> slots, ForgeTab tab, List<ushort> eligible)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(eligible);
        eligible.Clear();
        int lastWorn = tab == ForgeTab.Enchant ? PlayerInventoryLayout.Accessory2Slot : PlayerInventoryLayout.FeetSlot;
        for (int s = PlayerInventoryLayout.HeadSlot; s <= lastWorn && s < slots.Length; s++)
        {
            if (IsGear(rules, in slots[s], tab))
            {
                eligible.Add((ushort)s);
            }
        }

        for (int s = 0; s < PlayerInventoryLayout.BagLimit && s < slots.Length; s++)
        {
            if (IsGear(rules, in slots[s], tab))
            {
                eligible.Add((ushort)s);
            }
        }

        for (int s = 0; tab == ForgeTab.Gems && s < PlayerInventoryLayout.BagLimit && s < slots.Length; s++)
        {
            Gem gem = rules.Gems.GemOf(slots[s].ItemId);
            if (!slots[s].IsEmpty && (slots[s].ItemId == rules.Gems.RoughGemItemId || (gem.IsValid && gem.Level < Gem.Levels)))
            {
                eligible.Add((ushort)s);
            }
        }
    }

    private static bool IsGear(ItemRules rules, in ItemSlot slot, ForgeTab tab) => !slot.IsEmpty && tab switch
    {
        ForgeTab.Gems => rules.Gems.GetSocketCount(slot.ItemId) > 0,
        ForgeTab.Enchant => rules.Items.TryGet(slot.ItemId, out ItemArchetype? item) && EnchantmentCatalog.GetTargetKind(item) != EnchantTargets.None,
        ForgeTab.Enhance => ItemEnhancementPolicy.IsEnhanceable(rules, slot.ItemId),
        _ => false,
    };
}
