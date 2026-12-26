// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Tests.Storage;

/// <summary>The stacks the slot rule tables are written in: a name says what a slot holds or what is offered to it.</summary>
internal static class SlotCase
{
    public const uint Wood = StarterGameCatalog.WoodLog;
    public const uint Stone = 5;
    public const uint Sword = StarterGameCatalog.IronSword;
    public const uint CopperOre = 102;
    public const uint CopperIngot = 103;
    public const uint IronOre = 6;
    public const uint Coal = 105;

    /// <summary>An id no catalog holds.</summary>
    public const uint Unknown = 60_000;

    public static ItemSlot Of(uint itemId, int quantity, byte upgradeLevel = 0) =>
        itemId == 0 ? ItemSlot.Empty : new ItemSlot(itemId, quantity, UpgradeLevel: upgradeLevel);
}
