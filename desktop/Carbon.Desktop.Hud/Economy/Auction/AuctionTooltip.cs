// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Auctions;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Auction;

/// <summary>
/// The item card of the listing, claim or bag stack under the cursor, so a buyer sees its enchantments, sockets and gems
/// (ADR-093) before paying.
/// </summary>
internal sealed class AuctionTooltip
{
    private readonly IWorldInventoryView _inventory;

    internal AuctionTooltip(IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _inventory = inventory;
        _card = cards.Card();
    }

    private readonly ItemCardPopup _card;

    /// <summary>Draws the card of the hovered row or bag stack, when it holds an item.</summary>
    public void Render(in HudWindowFrame frame, AuctionContents contents, AuctionViewState view)
    {
        ArgumentNullException.ThrowIfNull(contents);
        if (frame.Mouse is not Vector2 at ||
            !TryGetHovered(contents, view, _inventory, frame.ViewportWidth, frame.ViewportHeight, at, out ItemSlot item, out int slot, out RectangleF rect))
        {
            _card.Hide();
            return;
        }

        _card.Render(frame.CardSurface, in item, in rect, slot);
    }

    /// <summary>
    /// Finds the item under <paramref name="mouse"/>: that of a row, where a gold claim has none, or a bag stack of the sale
    /// panel, whose slot <paramref name="bagSlot"/> then names.
    /// </summary>
    internal static bool TryGetHovered(
        AuctionContents contents, AuctionViewState view, IWorldInventoryView inventory, int viewportWidth, int viewportHeight, Vector2 mouse,
        out ItemSlot item, out int bagSlot, out RectangleF rect)
    {
        AuctionLayout layout = AuctionLayout.For(viewportWidth, viewportHeight);
        AuctionTab tab = view.Tab;
        int first = view.ClaimRows.First * 2;
        bagSlot = -1;
        if (tab == AuctionTab.Mine && layout.Bag.TryHit(mouse, out int slot))
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            inventory.CopyInventorySlots(bag);
            item = bag[slot];
            bagSlot = slot;
            rect = layout.Bag.SlotRect(slot);
            return !item.IsEmpty;
        }

        int count = tab switch
        {
            AuctionTab.Search => Math.Min(contents.Found.Count, AuctionLimits.PageSize),
            AuctionTab.Mine => Math.Min(contents.Mine.Count, AuctionLayout.MineRows),
            AuctionTab.Claims or _ => Math.Clamp(contents.Claims.Count - first, 0, AuctionLayout.ClaimsInView),
        };
        for (int row = 0; row < count; row++)
        {
            (AuctionEntry entry, rect) = tab switch
            {
                AuctionTab.Search => (contents.Found[row], layout.Found(row)),
                AuctionTab.Mine => (contents.Mine[row], layout.Mine(row)),
                AuctionTab.Claims or _ => (contents.Claims[first + row], layout.Claim(row)),
            };
            if (rect.Contains(mouse))
            {
                item = entry.Item;
                return !item.IsEmpty;
            }
        }

        item = ItemSlot.Empty;
        rect = default;
        return false;
    }
}
