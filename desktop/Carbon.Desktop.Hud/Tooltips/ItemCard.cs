// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Tooltips;

/// <summary>
/// The card of the item under the cursor, in every window that shows one: what its lines say, what the item is compared
/// with and how it is framed. One per window: the lines are rebuilt only when the card would change.
/// </summary>
/// <param name="showValue">
/// <see langword="false"/> beside a trader's prices, where the catalog value would read as a second price.
/// </param>
/// <param name="comparesHeld">
/// <see langword="false"/> for a preview of an item nobody owns yet (creative catalog, lucky wheel), which compares armor
/// only.
/// </param>
internal sealed class ItemCard(bool showValue = true, bool comparesHeld = true)
{
    private readonly ItemTooltipBuilder _tooltip = new();

    /// <summary>Gets the lines of the card filled last.</summary>
    public IReadOnlyList<ItemTooltipLine> Lines => _tooltip.Lines;

    /// <summary>Fills the card of <paramref name="item"/>.</summary>
    /// <param name="world">The player's slots, the selected hotbar slot and the item tables.</param>
    /// <param name="item">Hovered item.</param>
    /// <param name="slot">
    /// Inventory slot the item sits in, which it is then not compared with; -1 for an item that is not in the inventory.
    /// </param>
    /// <param name="favorite">Whether the item is a favourite, on the bag's own card; else <see langword="null"/>.</param>
    public IReadOnlyList<ItemTooltipLine> Fill(IWorldReadModel world, in ItemSlot item, int slot = -1, bool? favorite = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        Span<ItemSlot> inventory = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(inventory);
        _ = _tooltip.Update(
            world.Items, slot, in item, ushort.MaxValue, world.Foods, inventory, comparesHeld ? world.SelectedHotbarSlot : -1, showValue, favorite);
        return _tooltip.Lines;
    }

    /// <summary>Draws the panel of the card of <paramref name="itemId"/>, framed by its rarity, into an open batch.</summary>
    public static void DrawPanel(GeometryBatch batch, IWorldReadModel world, uint itemId, in RectangleF tip, float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(world);
        ItemRarity rarity = ItemRarityColors.GetRarity(world.Items.Rules, itemId);
        TooltipRenderer.DrawPanel(batch, in tip, rarity == ItemRarity.Common ? UiPalette.BorderOuter : ItemRarityColors.GetBorder(rarity), scale);
    }

    /// <summary>Fills and draws the card of <paramref name="item"/> beside <paramref name="anchor"/>.</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        GameFontSet fonts,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        in ItemSlot item,
        in RectangleF anchor,
        in RectangleF window,
        int viewportWidth,
        int viewportHeight,
        int slot = -1,
        in RectangleF keepClear = default)
    {
        IReadOnlyList<ItemTooltipLine> lines = this.Fill(world, in item, slot);
        if (lines.Count == 0)
        {
            return;
        }

        RectangleF tip = TooltipRenderer.Place(lines, fonts, in anchor, in window, viewportWidth, viewportHeight, keepClear: in keepClear);
        geometryBatch.Begin(screenProj);
        DrawPanel(geometryBatch, world, item.ItemId, in tip);
        geometryBatch.End();
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        TooltipRenderer.DrawLines(spriteBatch, fonts, lines, in tip);
        spriteBatch.End();
    }
}
