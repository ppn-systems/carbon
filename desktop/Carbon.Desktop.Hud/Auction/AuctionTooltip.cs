// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>
/// The item card of the listing or claim under the cursor, so a buyer sees its enchantments, sockets and gems (ADR-093)
/// before paying.
/// </summary>
internal sealed class AuctionTooltip
{
    private readonly ItemCardPopup _card = new();

    /// <summary>Draws the card of the hovered row, when that row holds an item.</summary>
    public void Render(
        in HudWindowFrame frame,
        AuctionContents contents,
        AuctionTab tab,
        Vector2? mouse)
    {
        ArgumentNullException.ThrowIfNull(contents);
        if (mouse is not Vector2 at || !TryGetHovered(contents, tab, frame.ViewportWidth, frame.ViewportHeight, at, out ItemSlot item, out _, out RectangleF rect))
        {
            _card.Hide();
            return;
        }

        _card.Render(in frame, in item, in rect);
    }

    /// <summary>Finds the item of the row under <paramref name="mouse"/>; a gold claim has none.</summary>
    internal static bool TryGetHovered(
        AuctionContents contents, AuctionTab tab, int viewportWidth, int viewportHeight, Vector2 mouse,
        out ItemSlot item, out int row, out RectangleF rect)
    {
        (float ox, float oy) = AuctionLayout.Origin(viewportWidth, viewportHeight);
        int count = tab switch
        {
            AuctionTab.Search => Math.Min(contents.Found.Count, Contracts.Items.AuctionLimits.PageSize),
            AuctionTab.Mine => Math.Min(contents.Mine.Count, AuctionLayout.MineRows),
            AuctionTab.Claims or _ => Math.Min(contents.Claims.Count, Contracts.Items.AuctionLimits.MaxClaimsShown),
        };
        for (row = 0; row < count; row++)
        {
            (AuctionEntry entry, rect) = tab switch
            {
                AuctionTab.Search => (contents.Found[row], AuctionLayout.FoundRow(ox, oy, row)),
                AuctionTab.Mine => (contents.Mine[row], AuctionLayout.MineRow(ox, oy, row)),
                AuctionTab.Claims or _ => (contents.Claims[row], AuctionLayout.ClaimRect(ox, oy, row)),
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
