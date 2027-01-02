// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Reveal;
using Carbon.Items.Containers;

namespace Carbon.App.Hud.Elements;

/// <summary>
/// The inventory as it is drawn while a reveal runs: what was won is left out until it has landed in its cell, so the
/// hotbar and the open bag give nothing away. Only for drawing: requests and hit tests read <see cref="Real"/>.
/// </summary>
internal sealed class RevealVeil(IWorldInventoryView real, HudReveal reveal) : IDrawnInventory
{
    // The slots as they were before the latest opening, and how much each rose with it: what arrived is hidden first.
    private readonly ItemSlot[] _before = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private readonly int[] _rose = new int[PlayerInventoryLayout.TotalCapacity];

    public IWorldInventoryView Real => real;

    public SyncedItemCatalog Items => real.Items;

    public SyncedFoodCatalog Foods => real.Foods;

    public byte SelectedHotbarSlot => real.SelectedHotbarSlot;

    public int StorageRevision => real.StorageRevision;

    public bool IsInventoryLoaded => real.IsInventoryLoaded;

    public int CountInStorage(uint itemId) => real.CountInStorage(itemId);

    /// <summary>Keeps the slots as they are, to tell later what an opening added.</summary>
    public void Remember() => real.CopyInventorySlots(_before);

    /// <summary>Marks what has arrived since <see cref="Remember"/>.</summary>
    public void MarkArrivals()
    {
        Span<ItemSlot> now = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        real.CopyInventorySlots(now);
        for (int i = 0; i < now.Length; i++)
        {
            int had = now[i].ItemId == _before[i].ItemId ? _before[i].Quantity : 0;
            _rose[i] = Math.Max(0, now[i].Quantity - had);
        }
    }

    // With nothing of the item held back the real view answers, which spares a copy of every slot for each one asked.
    public ItemSlot GetInventorySlot(int slotIndex)
    {
        ItemSlot slot = real.GetInventorySlot(slotIndex);
        if (slot.IsEmpty || reveal.StillHidden((ushort)slot.ItemId) == 0)
        {
            return slot;
        }

        Span<ItemSlot> all = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        this.CopyInventorySlots(all);
        return all[slotIndex];
    }

    public void CopyInventorySlots(Span<ItemSlot> destination)
    {
        real.CopyInventorySlots(destination);
        if (!reveal.IsOpen)
        {
            return;
        }

        // Which items were met is read from the slots as they are: the veil empties slots as it goes.
        Span<ItemSlot> held = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        real.CopyInventorySlots(held);
        int slots = Math.Min(destination.Length, PlayerInventoryLayout.BagLimit);
        for (int first = 0; first < slots; first++)
        {
            uint itemId = held[first].ItemId;
            if (held[first].IsEmpty || Seen(held[..first], itemId))
            {
                continue;
            }

            int left = reveal.StillHidden((ushort)itemId);
            for (int i = first; left > 0 && i < slots; i++)
            {
                left -= Take(destination, i, itemId, Math.Min(left, _rose[i]));
            }

            // What is not found among the arrivals comes off the end, where a new stack most often is.
            for (int i = slots - 1; left > 0 && i >= first; i--)
            {
                left -= Take(destination, i, itemId, left);
            }
        }
    }

    private static bool Seen(ReadOnlySpan<ItemSlot> earlier, uint itemId)
    {
        foreach (ItemSlot slot in earlier)
        {
            if (slot.ItemId == itemId)
            {
                return true;
            }
        }

        return false;
    }

    private static int Take(Span<ItemSlot> slots, int index, uint itemId, int most)
    {
        ItemSlot slot = slots[index];
        if (most <= 0 || slot.IsEmpty || slot.ItemId != itemId)
        {
            return 0;
        }

        int taken = Math.Min(most, slot.Quantity);
        slots[index] = taken == slot.Quantity ? ItemSlot.Empty : slot with { Quantity = slot.Quantity - taken };
        return taken;
    }
}
