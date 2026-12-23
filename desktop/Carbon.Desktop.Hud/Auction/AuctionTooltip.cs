// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>
/// The item card of the listing or claim under the cursor, so a buyer sees its enchantments, sockets and gems (ADR-093)
/// before paying.
/// </summary>
internal sealed class AuctionTooltip
{
    private readonly ItemTooltipBuilder _tooltip = new();

    /// <summary>Draws the card of the hovered row, when that row holds an item.</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        GameFontSet fonts,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        AuctionContents contents,
        AuctionTab tab,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(contents);
        if (mouse is not Vector2 at || !TryGetHovered(contents, tab, viewportWidth, viewportHeight, at, out ItemSlot item, out int row, out RectangleF rect))
        {
            return;
        }

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(bag);
        _ = _tooltip.Update(world.Items, row, in item, ushort.MaxValue, world.Foods, bag);
        if (_tooltip.Lines.Count == 0)
        {
            return;
        }

        (float ox, float oy) = AuctionLayout.Origin(viewportWidth, viewportHeight);
        RectangleF tip = TooltipRenderer.Place(_tooltip.Lines, fonts, rect, AuctionLayout.Window(ox, oy), viewportWidth, viewportHeight);
        ItemRarity rarity = ItemRarityColors.GetRarity(world.Items.Rules, item.ItemId);
        geometryBatch.Begin(screenProj);
        TooltipRenderer.DrawPanel(geometryBatch, in tip, rarity == ItemRarity.Common ? UiPalette.BorderOuter : ItemRarityColors.GetBorder(rarity));
        geometryBatch.End();
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        TooltipRenderer.DrawLines(spriteBatch, fonts, _tooltip.Lines, in tip);
        spriteBatch.End();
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
