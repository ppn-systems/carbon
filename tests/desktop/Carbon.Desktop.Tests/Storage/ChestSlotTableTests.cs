// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Storage;
using Carbon.Maps.Building.Storage;
using FluentAssertions;
using Xunit;
using static Carbon.Desktop.Tests.Storage.SlotCase;

namespace Carbon.Desktop.Tests.Storage;

/// <summary>What a chest slot and a bag slot take from each other (ADR-072): the server's answer, case by case.</summary>
public sealed class ChestSlotTableTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    // The bag slot holds (item, count) at an upgrade level; the chest slot holds (held, heldCount).
    [Theory]
    [InlineData("empty slot", 0u, 0, Wood, 10, 0, OpStatus.Ok, 10)]
    [InlineData("same item", Wood, 90, Wood, 5, 0, OpStatus.Ok, 5)]
    [InlineData("other item", Stone, 10, Wood, 5, 0, OpStatus.Conflict, 0)]
    [InlineData("full stack", Wood, 99, Wood, 5, 0, OpStatus.Conflict, 0)]
    [InlineData("item that does not stack", Sword, 1, Sword, 1, 0, OpStatus.Conflict, 0)]
    [InlineData("upgraded onto plain", Wood, 10, Wood, 5, 1, OpStatus.Conflict, 0)]
    [InlineData("upgraded, empty slot: one unit", 0u, 0, Wood, 5, 1, OpStatus.Ok, 1)]
    [InlineData("unknown item", Unknown, 90, Unknown, 20, 0, OpStatus.Ok, 9)]
    [InlineData("quantity zero", 0u, 0, Wood, 0, 0, OpStatus.Conflict, 0)]
    [InlineData("quantity too large", 0u, 0, Wood, 500, 0, OpStatus.Ok, 99)]
    public void Put_BagStackIntoAChest(string name, uint held, int heldCount, uint item, int count, byte upgrade, OpStatus expected, int moved)
    {
        foreach (byte chestSlot in (byte[])[0, byte.MaxValue])
        {
            InventoryContainer bag = new(1);
            bag.SetSlot(0, Of(item, count, upgrade));
            ChestState chest = Chest(held, heldCount, 0);

            ChestSlotRules.PutFrom(bag, new ChestRow(chest, null, 1), chestSlot, 0, 0, 0, s_rules).Should().Be(expected, name);

            chest.GetSlot(0).Quantity.Should().Be((held == 0 ? 0 : heldCount) + moved, name);
            bag.GetSlot(0).Quantity.Should().Be(count - moved, name);
        }
    }

    // The chest slot holds (item, count) at an upgrade level; the bag holds (held, heldCount) and nothing else.
    // anywhere: "wherever it fits"; chosen: the one bag slot by name.
    [Theory]
    [InlineData("empty slot", 0u, 0, Wood, 10, 0, OpStatus.Ok, 10, OpStatus.Ok, 10)]
    [InlineData("same item", Wood, 90, Wood, 5, 0, OpStatus.Ok, 5, OpStatus.Ok, 5)]
    [InlineData("other item", Stone, 10, Wood, 5, 0, OpStatus.InventoryFull, 0, OpStatus.Conflict, 0)]
    [InlineData("full stack", Wood, 99, Wood, 5, 0, OpStatus.InventoryFull, 0, OpStatus.Conflict, 0)]
    [InlineData("item that does not stack", Sword, 1, Sword, 1, 0, OpStatus.InventoryFull, 0, OpStatus.Conflict, 0)]
    [InlineData("upgraded onto plain", Wood, 10, Wood, 5, 1, OpStatus.InventoryFull, 0, OpStatus.Conflict, 0)]
    [InlineData("upgraded, empty slot", 0u, 0, Wood, 5, 1, OpStatus.Ok, 1, OpStatus.Ok, 5)]
    [InlineData("unknown item", Unknown, 90, Unknown, 20, 0, OpStatus.Ok, 9, OpStatus.Ok, 9)]
    [InlineData("quantity zero", 0u, 0, Wood, 0, 0, OpStatus.Conflict, 0, OpStatus.Conflict, 0)]
    [InlineData("quantity too large", 0u, 0, Wood, 500, 0, OpStatus.Ok, 99, OpStatus.Ok, 99)]
    public void Take_ChestStackIntoTheBag(
        string name, uint held, int heldCount, uint item, int count, byte upgrade, OpStatus anywhere, int movedAnywhere, OpStatus chosen, int movedChosen)
    {
        foreach ((ushort bagSlot, OpStatus expected, int moved) in ((ushort, OpStatus, int)[])[(ushort.MaxValue, anywhere, movedAnywhere), (0, chosen, movedChosen)])
        {
            InventoryContainer bag = new(1);
            bag.SetSlot(0, Of(held, heldCount));
            ChestState chest = Chest(item, count, upgrade);

            ChestSlotRules.TakeInto(bag, new ChestRow(chest, null, 1), 0, bagSlot, 0, 0, s_rules).Should().Be(expected, name);

            bag.GetSlot(0).Quantity.Should().Be((held == 0 ? 0 : heldCount) + moved, name);
            chest.GetSlot(0).Quantity.Should().Be(count - moved, name);
        }
    }

    private static ChestState Chest(uint itemId, int quantity, byte upgradeLevel)
    {
        ChestState chest = new();
        if (itemId != 0)
        {
            chest.SetSlot(0, new StoredItemSlot((ushort)itemId, quantity, UpgradeLevel: upgradeLevel));
        }

        return chest;
    }
}
