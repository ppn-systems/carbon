// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Inventory.Catalog;

/// <summary>The grid of catalog items: which entry sits in which cell at the scroll, its scrollbar and the hint under it.</summary>
internal sealed class CatalogGrid(CreativeCatalogState catalog)
{
    /// <summary>Gets the entry in <paramref name="cell"/>, if the list reaches that far at this scroll.</summary>
    public bool TryGetEntry(ItemCatalog items, int cell, out ItemCatalogEntry? entry)
    {
        IReadOnlyList<ItemCatalogEntry> shown = catalog.GetFilteredItems(items);
        int index = (catalog.ScrollRow * CreativeCatalogState.GridColumns) + cell;
        entry = index < shown.Count ? shown[index] : null;
        return entry is not null;
    }

    public bool TryHit(Vector2 mouse, in PlayerModalLayout layout, ItemCatalog items, out ItemCatalogEntry? entry, out RectangleF rect)
    {
        entry = null;
        rect = default;
        if (catalog.IsSurvivalTab)
        {
            return false;
        }

        for (int cell = 0; cell < CreativeCatalogState.VisibleSlots; cell++)
        {
            RectangleF at = CreativeCatalogLayout.GetGridSlotRect(in layout, cell);
            if (at.Contains(mouse) && this.TryGetEntry(items, cell, out entry))
            {
                rect = at;
                return true;
            }
        }

        return false;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldInventoryView inventory, in PlayerModalLayout layout, Vector2? mouse)
    {
        for (int cell = 0; cell < CreativeCatalogState.VisibleSlots; cell++)
        {
            RectangleF rect = CreativeCatalogLayout.GetGridSlotRect(in layout, cell);
            bool has = this.TryGetEntry(inventory.Items.Rules.ItemCatalog, cell, out ItemCatalogEntry? entry);
            ItemCellState state = has ? ItemCellState.OfStack(inventory.Items.Rules, entry!.Id) : new ItemCellState { Empty = true };
            ItemCell.Draw(spriteBatch, skin, in rect, state with { Hover = has && mouse is { } point && rect.Contains(point) });
        }

        RectangleF divider = CreativeCatalogLayout.GetHotbarDividerRect(in layout);
        skin.DrawEdge(spriteBatch, in divider, UiSide.Top, 1f, UiPalette.Hairline);
        RectangleF track = CreativeCatalogLayout.GetScrollbarTrackRect(in layout);
        catalog.ScrollBar.Draw(spriteBatch, skin, in track, catalog.Rows, mouse);
    }

    public void DrawIcons(
        GeometryBatch batch, IWorldInventoryView inventory, IVectorArtLibrary? art, in PlayerModalLayout layout, float animTime, GraphicsQuality quality)
    {
        for (int cell = 0; cell < CreativeCatalogState.VisibleSlots; cell++)
        {
            if (!this.TryGetEntry(inventory.Items.Rules.ItemCatalog, cell, out ItemCatalogEntry? entry))
            {
                break;
            }

            RectangleF rect = CreativeCatalogLayout.GetGridSlotRect(in layout, cell);
            ItemCellState state = ItemCellState.OfStack(inventory.Items.Rules, entry!.Id);
            ItemCell.DrawIcon(batch, art, in rect, in state, animTime, quality);
        }
    }

    public static void DrawHint(SpriteBatch spriteBatch, BitmapFont captionFont, in PlayerModalLayout layout)
    {
        RectangleF footer = CreativeCatalogLayout.GetFooterHintRect(in layout);
        string hint = UiText.TruncateToWidth(captionFont, GameText.Get("creative.footer_hint"), footer.Width, UiMetrics.CaptionScale);
        UiText.DrawCenteredText(
            spriteBatch, captionFont, hint, in footer, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
    }
}
