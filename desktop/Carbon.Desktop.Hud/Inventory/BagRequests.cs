// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Creative;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// What the bag asks of the server that may need a question first (ADR-020): dropping, destroying and clearing ask before
/// they lose a favourite or anything rare, and a quick stack leaves the favourites where they are (ADR-123).
/// </summary>
internal sealed class BagRequests(InventoryDialogState question, CharacterMarks marks, ToastFeedWidget toasts)
{
    /// <summary>
    /// Destroys the whole stack in <paramref name="slotIndex"/> (creative), asking first when it is a favourite.
    /// </summary>
    public void Destroy(IWorldSession session, int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(slots);
        if (!slots[slotIndex].IsEmpty && marks.IsFavorite(slots[slotIndex].ItemId))
        {
            question.OpenConfirmDestroy(slotIndex, in slots[slotIndex]);
            return;
        }

        _ = session.Bag.TryDestroyInventoryItem((ushort)slotIndex, 0);
    }

    /// <summary>Asks to quick stack the bag into nearby chests, leaving favourites where they are.</summary>
    public void QuickStack(IWorldSession session)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(slots);
        ulong favorites = 0UL;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (!slots[i].IsEmpty && marks.IsFavorite(slots[i].ItemId))
            {
                favorites |= 1UL << i;
            }
        }

        _ = session.Storage.TryQuickStack(favorites);
    }

    /// <summary>Destroys everything in the hotbar and backpack (creative), asking first when a favourite is among it.</summary>
    public void Clear(IWorldSession session)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(slots);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (!slots[i].IsEmpty && marks.IsFavorite(slots[i].ItemId))
            {
                question.OpenConfirmClearBag(i, in slots[i]);
                return;
            }
        }

        _ = this.SendClear(session);
    }

    /// <summary>Clears the bag without asking: the question has been answered.</summary>
    public bool SendClear(IWorldSession session)
    {
        bool sent = session.Bag.TryCreativeSpawnItem(0, 0, 0, CreativeInventoryOp.ClearBackpack);
        toasts.Push(GameText.Get("creative.bag_cleared"), NoticeTone.Info);
        return sent;
    }

    /// <summary>
    /// Drops <paramref name="quantity"/> of <paramref name="slotIndex"/>, or opens the confirmation first for rare,
    /// enhanced equipped or favourite items. Returns <see langword="true"/> when the confirmation opened.
    /// </summary>
    public bool Drop(IWorldSession session, int slotIndex, int quantity)
    {
        if (slotIndex < 0 || slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(slots);
        ItemSlot item = slots[slotIndex];
        if (InventoryActionPolicy.RequiresDropConfirmation(session.Items.Rules, in item, slotIndex, marks.IsFavorite(item.ItemId)))
        {
            question.OpenConfirmDrop(slotIndex, in item, quantity);
            return true;
        }

        _ = session.Bag.TryDropInventoryItem((ushort)slotIndex, quantity);
        return false;
    }
}
