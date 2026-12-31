// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Inventory.Bags;

/// <summary>
/// What the bag asks of the server that may need a question first (ADR-020): dropping, destroying and clearing ask before
/// they lose a favourite or anything rare, and a quick stack leaves the favourites where they are (ADR-123).
/// </summary>
internal sealed class BagRequests(InventoryDialogState question, CharacterMarks marks, ToastFeedWidget toasts)
{
    /// <summary>
    /// Destroys the whole stack in <paramref name="slotIndex"/> (creative), asking first when it is a favourite.
    /// </summary>
    public void Destroy(IWorldInventoryView inventory, IBagRequests bag, int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        if (!slots[slotIndex].IsEmpty && marks.IsFavorite(slots[slotIndex].ItemId))
        {
            question.OpenConfirmDestroy(slotIndex, in slots[slotIndex]);
            return;
        }

        _ = bag.TryDestroyInventoryItem((ushort)slotIndex, 0);
    }

    /// <summary>Asks to quick stack the bag into nearby chests, leaving favourites where they are.</summary>
    public void QuickStack(IWorldInventoryView inventory, IChestSession storage)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        ulong favorites = 0UL;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (!slots[i].IsEmpty && marks.IsFavorite(slots[i].ItemId))
            {
                favorites |= 1UL << i;
            }
        }

        _ = storage.TryQuickStack(favorites);
    }

    /// <summary>Destroys everything in the hotbar and backpack (creative), asking first when a favourite is among it.</summary>
    public void Clear(IWorldInventoryView inventory, IBagRequests bag)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (!slots[i].IsEmpty && marks.IsFavorite(slots[i].ItemId))
            {
                question.OpenConfirmClearBag(i, in slots[i]);
                return;
            }
        }

        _ = this.SendClear(bag);
    }

    /// <summary>Clears the bag without asking: the question has been answered.</summary>
    public bool SendClear(IBagRequests bag)
    {
        bool sent = bag.TryCreativeClear();
        toasts.Push(GameText.Get("creative.bag_cleared"), NoticeTone.Info);
        return sent;
    }

    /// <summary>
    /// Drops <paramref name="quantity"/> of <paramref name="slotIndex"/>, or opens the confirmation first for rare,
    /// enhanced equipped or favourite items. Returns <see langword="true"/> when the confirmation opened.
    /// </summary>
    public bool Drop(IWorldInventoryView inventory, IBagRequests bag, int slotIndex, int quantity)
    {
        if (slotIndex < 0 || slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        ItemSlot item = slots[slotIndex];
        if (InventoryActionPolicy.RequiresDropConfirmation(inventory.Items.Rules, in item, slotIndex, marks.IsFavorite(item.ItemId)))
        {
            question.OpenConfirmDrop(slotIndex, in item, quantity);
            return true;
        }

        _ = bag.TryDropInventoryItem((ushort)slotIndex, quantity);
        return false;
    }
}
