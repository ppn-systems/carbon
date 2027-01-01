// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World.Smelting;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Smelting;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Hud.Windows.Stations;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Smelting;
using Carbon.Maps.Building.Furnaces;
using FluentAssertions;
using Xunit;
using static Carbon.Desktop.Tests.Storage.SlotCase;

namespace Carbon.Desktop.Tests.Storage;

/// <summary>What a furnace slot takes and gives (ADR-053): the server's answer and the client's, case by case.</summary>
public sealed class FurnaceSlotTableTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly SmeltingTable s_table = s_rules.RecipeCatalog.Smelting;

    [Theory]
    [InlineData("empty slot", FurnaceSlot.Input, 0u, 0, CopperOre, 10, OpStatus.Ok, 10)]
    [InlineData("same item", FurnaceSlot.Input, CopperOre, 90, CopperOre, 20, OpStatus.Ok, 9)]
    [InlineData("other item", FurnaceSlot.Input, IronOre, 5, CopperOre, 5, OpStatus.Conflict, 0)]
    [InlineData("full stack", FurnaceSlot.Input, CopperOre, 99, CopperOre, 5, OpStatus.Conflict, 0)]
    [InlineData("not smeltable", FurnaceSlot.Input, 0u, 0, Coal, 5, OpStatus.Conflict, 0)]
    [InlineData("not fuel", FurnaceSlot.Fuel, 0u, 0, CopperOre, 5, OpStatus.Conflict, 0)]
    [InlineData("output takes nothing", FurnaceSlot.Output, 0u, 0, CopperOre, 5, OpStatus.Conflict, 0)]
    [InlineData("unknown item", FurnaceSlot.Input, 0u, 0, Unknown, 5, OpStatus.Conflict, 0)]
    [InlineData("quantity zero", FurnaceSlot.Input, 0u, 0, CopperOre, 0, OpStatus.Conflict, 0)]
    [InlineData("quantity too large", FurnaceSlot.Input, 0u, 0, CopperOre, 500, OpStatus.Ok, 99)]
    public void Put_BagStackIntoAFurnace(string name, FurnaceSlot slot, uint held, int heldCount, uint item, int count, OpStatus expected, int moved)
    {
        InventoryContainer bag = new(1);
        bag.SetSlot(0, Of(item, count));
        FurnaceState furnace = Furnace(slot, held, heldCount);

        FurnaceHand.PutFrom(bag, ref furnace, slot, new SlotTransfer(Take: false, BagSlot: 0, Quantity: 0, ExpectedItemId: 0), s_rules, s_table).Should().Be(expected, name);

        FurnaceSlotRules.Held(in furnace, slot).Count.Should().Be((ushort)(heldCount + moved), name);
        bag.GetSlot(0).Quantity.Should().Be(count - moved, name);
    }

    // The output holds (item, count); the bag holds (held, heldCount) and nothing else.
    [Theory]
    [InlineData("empty slot", 0u, 0, CopperIngot, 10, 0, OpStatus.Ok, 10, null)]
    [InlineData("same item", CopperIngot, 90, CopperIngot, 20, 0, OpStatus.Ok, 9, null)]
    [InlineData("other item", Stone, 10, CopperIngot, 5, 0, OpStatus.Conflict, 0, "refusal.bag_full")]
    [InlineData("full stack", CopperIngot, 99, CopperIngot, 5, 0, OpStatus.Conflict, 0, "refusal.bag_full")]
    [InlineData("unknown item", Unknown, 90, Unknown, 20, 0, OpStatus.Ok, 9, null)]
    [InlineData("quantity zero", 0u, 0, CopperIngot, 0, 0, OpStatus.Conflict, 0, null)]
    [InlineData("quantity too large", 0u, 0, CopperIngot, 10, 500, OpStatus.Ok, 10, null)]
    public void Take_FurnaceStackIntoTheBag(
        string name, uint held, int heldCount, uint item, int count, int asked, OpStatus expected, int moved, string? refusal)
    {
        InventoryContainer bag = new(1);
        bag.SetSlot(0, Of(held, heldCount));
        FurnaceState furnace = Furnace(FurnaceSlot.Output, item, count);

        FurnaceGestures.TakeRefusal(bag.Slots, (ushort)item, s_rules.GetMaxStackSize(item)).Should().Be(refusal, name);
        FurnaceHand.TakeInto(bag, ref furnace, FurnaceSlot.Output, (ushort)asked, 0, s_rules).Should().Be(expected, name);

        furnace.OutputCount.Should().Be((ushort)(count - moved), name);
        bag.GetSlot(0).Quantity.Should().Be((held == 0 ? 0 : heldCount) + moved, name);
    }

    [Theory]
    [InlineData("empty slot", 0u, 0, null)]
    [InlineData("same item", CopperOre, 90, null)]
    [InlineData("other item", IronOre, 5, "furnace.error.slot_taken")]
    [InlineData("full stack", CopperOre, 99, "furnace.error.slot_full")]
    public void PutRefusal_AsTheClientAsks(string name, uint held, int heldCount, string? refusal)
    {
        FurnaceView view = new(0, 0, (ushort)held, (ushort)heldCount, 0, 0, 0, 0, 0, 0, 0f, 0f, false, default);

        FurnaceGestures.PutRefusal(view, FurnaceSlot.Input, (ushort)CopperOre, s_rules.GetMaxStackSize(CopperOre))
            .Should().Be(refusal, name);
    }

    private static FurnaceState Furnace(FurnaceSlot slot, uint itemId, int count)
    {
        ushort id = count == 0 ? (ushort)0 : (ushort)itemId;
        ushort units = (ushort)count;
        return slot switch
        {
            FurnaceSlot.Input => new FurnaceState { InputItemId = id, InputCount = units },
            FurnaceSlot.Fuel => new FurnaceState { FuelItemId = id, FuelCount = units },
            FurnaceSlot.Output => new FurnaceState { OutputItemId = id, OutputCount = units },
            _ => default,
        };
    }
}
