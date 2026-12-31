// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>What a forge tab works from: the world, the window's picture of the bag, the chosen piece and the clock.</summary>
/// <param name="World">The world as the client knows it.</param>
/// <param name="Slots">What is carried, with the piece in work shown as it was.</param>
/// <param name="Slot">The chosen slot, or -1.</param>
/// <param name="Ox">Left of the window.</param>
/// <param name="Oy">Top of the window.</param>
/// <param name="Now">Seconds of the window.</param>
internal readonly record struct ForgeContext(IWorldReadModel World, ItemSlot[] Slots, int Slot, float Ox, float Oy, double Now)
{
    public ItemSlot Item => this.Slot >= 0 && this.Slot < this.Slots.Length ? this.Slots[this.Slot] : ItemSlot.Empty;

    public ItemRules Rules => this.World.Items.Rules;
}
