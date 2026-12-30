// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Smelting;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Maps.Building.Furnaces;

namespace Carbon.Items.Smelting;

/// <summary>
/// What may go into which slot of a furnace, and how stacks go in and come out (ADR-053). Ore goes on top, fuel below and
/// nothing is put into the output. Pure and allocation-free; the server applies it and the client asks it.
/// </summary>
public static class FurnaceSlotRules
{
    /// <summary>Gets the slot an item belongs in: a smeltable one in the input, else a fuel in the fuel slot.</summary>
    /// <param name="itemId">The item id.</param>
    /// <param name="table">The furnace recipes and fuels.</param>
    /// <returns>The slot, or <see langword="null"/> when a furnace has no use for the item.</returns>
    public static FurnaceSlot? SlotFor(uint itemId, SmeltingTable table) =>
        Accepts(FurnaceSlot.Input, itemId, table) ? FurnaceSlot.Input
        : Accepts(FurnaceSlot.Fuel, itemId, table) ? FurnaceSlot.Fuel
        : null;

    /// <summary>Gets whether an item of this kind may be put into the slot at all.</summary>
    /// <param name="slot">The furnace slot.</param>
    /// <param name="itemId">The item id.</param>
    /// <param name="table">The furnace recipes and fuels.</param>
    /// <returns><see langword="true"/> for a smeltable item in the input and a fuel in the fuel slot.</returns>
    public static bool Accepts(FurnaceSlot slot, uint itemId, SmeltingTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return slot switch
        {
            FurnaceSlot.Input => table.TryGetByInput(itemId, out _),
            FurnaceSlot.Fuel => table.AcceptsAsFuel(itemId),
            FurnaceSlot.Output => false,
            _ => false,
        };
    }

    /// <summary>Gets what a slot holds: (0, 0) when it is empty or no slot.</summary>
    /// <param name="furnace">The furnace contents.</param>
    /// <param name="slot">The furnace slot.</param>
    /// <returns>The item id and the quantity.</returns>
    public static (ushort ItemId, ushort Count) Held(in FurnaceState furnace, FurnaceSlot slot) => slot switch
    {
        FurnaceSlot.Input => (furnace.InputItemId, furnace.InputCount),
        FurnaceSlot.Fuel => (furnace.FuelItemId, furnace.FuelCount),
        FurnaceSlot.Output => (furnace.OutputItemId, furnace.OutputCount),
        _ => (0, 0),
    };

    /// <summary>Gets whether a slot that holds <paramref name="heldCount"/> of <paramref name="heldId"/> has room for the item.</summary>
    /// <param name="heldId">The item in the slot.</param>
    /// <param name="heldCount">How many are in the slot.</param>
    /// <param name="itemId">The item offered.</param>
    /// <param name="maxStack">The stack size of the item offered.</param>
    /// <returns><see cref="FurnaceSlotCheck.Ok"/>, <see cref="FurnaceSlotCheck.OtherItem"/> or <see cref="FurnaceSlotCheck.Full"/>.</returns>
    public static FurnaceSlotCheck Room(ushort heldId, ushort heldCount, ushort itemId, int maxStack) =>
        heldCount != 0 && heldId != itemId ? FurnaceSlotCheck.OtherItem
        : Units(heldId, heldCount, itemId, maxStack) == 0 ? FurnaceSlotCheck.Full
        : FurnaceSlotCheck.Ok;

    /// <summary>
    /// Puts as many of the offered units into the slot as it takes. What goes into an empty input starts its own smelt: any
    /// smelt under way ends, and the burned charge stays.
    /// </summary>
    /// <param name="furnace">The furnace contents, updated in place.</param>
    /// <param name="slot">The furnace slot.</param>
    /// <param name="itemId">The item offered.</param>
    /// <param name="offered">How many are offered.</param>
    /// <param name="maxStack">The stack size of the item.</param>
    /// <param name="table">The furnace recipes and fuels.</param>
    /// <param name="moved">How many went in; 0 when the slot does not take them, and then nothing changed.</param>
    /// <returns>Whether the slot took them, and if not why.</returns>
    public static FurnaceSlotCheck Put(
        ref FurnaceState furnace, FurnaceSlot slot, ushort itemId, int offered, int maxStack, SmeltingTable table, out int moved)
    {
        moved = 0;
        if (!Accepts(slot, itemId, table))
        {
            return slot switch
            {
                FurnaceSlot.Input => FurnaceSlotCheck.NotSmeltable,
                FurnaceSlot.Fuel => FurnaceSlotCheck.NotFuel,
                FurnaceSlot.Output => FurnaceSlotCheck.OutputOnly,
                _ => FurnaceSlotCheck.OutputOnly,
            };
        }

        (ushort heldId, ushort heldCount) = Held(in furnace, slot);
        FurnaceSlotCheck check = Room(heldId, heldCount, itemId, maxStack);
        if (check != FurnaceSlotCheck.Ok)
        {
            return check;
        }

        moved = Math.Max(0, Math.Min(offered, Units(heldId, heldCount, itemId, maxStack)));
        if (moved == 0)
        {
            return FurnaceSlotCheck.Ok;
        }

        Set(ref furnace, slot, itemId, (ushort)(heldCount + moved));
        if (slot == FurnaceSlot.Input && heldCount == 0)
        {
            furnace.IsSmelting = false;
            furnace.ProgressTicks = 0;
        }

        return FurnaceSlotCheck.Ok;
    }

    /// <summary>Moves a slot's stack into the bag, as much of it as fits.</summary>
    /// <param name="furnace">The furnace contents, updated in place.</param>
    /// <param name="slot">The furnace slot.</param>
    /// <param name="bag">The bag, changed in place.</param>
    /// <param name="quantity">Units to take; 0 takes the whole stack.</param>
    /// <param name="maxStack">The stack size of the item in the slot.</param>
    /// <returns><see cref="FurnaceSlotCheck.BagFull"/> when nothing fits, and then nothing changed.</returns>
    public static FurnaceSlotCheck TakeIntoBag(
        ref FurnaceState furnace, FurnaceSlot slot, InventoryContainer bag, int quantity, int maxStack)
    {
        (ushort itemId, ushort count) = Held(in furnace, slot);
        int wanted = quantity == 0 ? count : Math.Min(quantity, count);
        ItemSlot incoming = new(itemId, wanted);
        int moved = wanted - PlayerInventoryLayout.TryAddBagItem(bag, in incoming, maxStack);
        if (moved <= 0)
        {
            return FurnaceSlotCheck.BagFull;
        }

        Take(ref furnace, slot, moved);
        return FurnaceSlotCheck.Ok;
    }

    /// <summary>Removes units from a slot; a slot left with none forgets its item.</summary>
    /// <param name="furnace">The furnace contents, updated in place.</param>
    /// <param name="slot">The furnace slot.</param>
    /// <param name="units">How many, at most what the slot holds.</param>
    public static void Take(ref FurnaceState furnace, FurnaceSlot slot, int units)
    {
        (ushort itemId, ushort count) = Held(in furnace, slot);
        ushort left = (ushort)Math.Max(0, count - units);
        Set(ref furnace, slot, left > 0 ? itemId : (ushort)0, left);
    }

    /// <summary>Takes everything out: the stacks come back and the furnace is as new, with no charge and no smelt.</summary>
    /// <param name="furnace">The furnace contents, emptied in place.</param>
    /// <returns>The stacks that were in it.</returns>
    public static FurnaceContents EmptyOut(ref FurnaceState furnace)
    {
        FurnaceContents contents = new(Stack(in furnace, FurnaceSlot.Input), Stack(in furnace, FurnaceSlot.Fuel), Stack(in furnace, FurnaceSlot.Output));
        furnace = default;
        return contents;
    }

    // A furnace slot holds plain units, and no more than its counter counts.
    private static int Units(ushort heldId, ushort heldCount, ushort itemId, int maxStack) =>
        StackTransfer.Room(new ItemSlot(heldId, heldCount), new ItemSlot(itemId, 1), Math.Min(maxStack, ushort.MaxValue));

    private static ItemSlot Stack(in FurnaceState furnace, FurnaceSlot slot)
    {
        (ushort itemId, ushort count) = Held(in furnace, slot);
        return count > 0 && itemId != 0 ? new ItemSlot(itemId, count) : ItemSlot.Empty;
    }

    private static void Set(ref FurnaceState furnace, FurnaceSlot slot, ushort itemId, ushort count)
    {
        switch (slot)
        {
            case FurnaceSlot.Input:
                furnace.InputItemId = itemId;
                furnace.InputCount = count;
                break;
            case FurnaceSlot.Fuel:
                furnace.FuelItemId = itemId;
                furnace.FuelCount = count;
                break;
            case FurnaceSlot.Output:
            default:
                furnace.OutputItemId = itemId;
                furnace.OutputCount = count;
                break;
        }
    }
}
