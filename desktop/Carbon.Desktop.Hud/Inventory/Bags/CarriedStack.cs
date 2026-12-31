// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Inventory.Catalog;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Inventory.Bags;

/// <summary>The stack under the pointer while it is carried: one from a slot of the bag, or one taken from the catalog.</summary>
internal sealed class CarriedStack(CreativeCatalogState catalog)
{
    public void DrawIcon(
        GeometryBatch batch,
        IVectorArtLibrary? art,
        IWorldInventoryView inventory,
        in InventoryPage page,
        int carriedSlot,
        Vector2 pointer,
        float time,
        GraphicsQuality quality)
    {
        if (carriedSlot >= 0)
        {
            Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            inventory.CopyInventorySlots(slots);
            if (carriedSlot < slots.Length)
            {
                ItemCellState carried = ItemCellState.Of(inventory.Items.Rules, in slots[carriedSlot]);
                DragGhost.DrawIcon(batch, art, in carried, pointer, time, quality);
            }
        }
        else if (page.Creative && catalog.CarriedItemId != 0)
        {
            ItemCellState carried = ItemCellState.OfStack(inventory.Items.Rules, catalog.CarriedItemId);
            DragGhost.DrawIcon(batch, art, in carried, pointer, time, quality);
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch, GameFontSet fonts, IWorldInventoryView inventory, in InventoryPage page, int carriedSlot, Vector2 pointer)
    {
        if (carriedSlot >= 0)
        {
            Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            inventory.CopyInventorySlots(slots);
            if (carriedSlot < slots.Length)
            {
                DragGhost.DrawText(spriteBatch, fonts.Numeric, slots[carriedSlot].Quantity, pointer);
            }
        }
        else if (page.Creative && catalog.CarriedItemId != 0)
        {
            DragGhost.DrawText(spriteBatch, fonts.Numeric, catalog.CarriedQuantity, pointer);
        }
    }
}
