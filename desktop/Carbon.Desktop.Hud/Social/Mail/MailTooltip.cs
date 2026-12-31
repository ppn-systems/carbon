// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>The item card of a stack under the cursor, so both ends of a letter see its enchantments and gems.</summary>
internal sealed class MailTooltip
{
    private readonly IWorldInventoryView _inventory;

    internal MailTooltip(IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _inventory = inventory;
        _card = cards.Card();
    }

    private readonly ItemCardPopup _card;

    /// <summary>Draws the card of the hovered stack.</summary>
    public void Render(in HudWindowFrame frame, MailContents contents, MailViewState view)
    {
        if (frame.Mouse is not Vector2 at ||
            !TryGetHovered(contents, view, _inventory, frame.ViewportWidth, frame.ViewportHeight, at, out ItemSlot item, out int slot, out RectangleF rect))
        {
            _card.Hide();
            return;
        }

        _card.Render(frame.CardSurface, in item, in rect, slot);
    }

    /// <summary>
    /// The stack under <paramref name="mouse"/>: an attachment of the opened letter, or in Write a bag stack, whose slot
    /// <paramref name="bagSlot"/> then names, or an attached one.
    /// </summary>
    internal static bool TryGetHovered(
        MailContents contents, MailViewState view, IWorldInventoryView inventory, int viewportWidth, int viewportHeight, Vector2 mouse,
        out ItemSlot item, out int bagSlot, out RectangleF rect)
    {
        MailLayout layout = MailLayout.For(viewportWidth, viewportHeight);
        bagSlot = -1;
        item = ItemSlot.Empty;
        rect = default;
        if (view.Tab == MailTab.Inbox)
        {
            if (MailLabels.Opened(contents, view) is { } opened && !view.Moments.IsOpening(opened.Id) && layout.Attachments.TryHit(mouse, out int place) && place < opened.Items.Count)
            {
                item = opened.Items[place];
                rect = layout.Attachments.SlotRect(place);
            }

            return !item.IsEmpty;
        }

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
        if (layout.Bag.TryHit(mouse, out int slot))
        {
            item = bag[slot];
            bagSlot = slot;
            rect = layout.Bag.SlotRect(slot);
        }
        else if (layout.Attached.TryHit(mouse, out int place) && view.Attached[place] >= 0)
        {
            bagSlot = view.Attached[place];
            item = bag[bagSlot];
            rect = layout.Attached.SlotRect(place);
        }

        return !item.IsEmpty;
    }
}
