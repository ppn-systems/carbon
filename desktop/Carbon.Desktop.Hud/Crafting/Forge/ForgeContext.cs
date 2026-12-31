// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>What a forge tab works from: the item rules, the window's picture of the bag, the chosen piece and the clock.</summary>
/// <param name="Rules">The item tables of the moment.</param>
/// <param name="Slots">What is carried, with the piece in work shown as it was.</param>
/// <param name="Slot">The chosen slot, or -1.</param>
/// <param name="Ox">Left of the window.</param>
/// <param name="Oy">Top of the window.</param>
/// <param name="Now">Seconds of the window.</param>
internal readonly record struct ForgeContext(ItemRules Rules, ItemSlot[] Slots, int Slot, float Ox, float Oy, double Now)
{
    public ItemSlot Item => this.Slot >= 0 && this.Slot < this.Slots.Length ? this.Slots[this.Slot] : ItemSlot.Empty;
}
