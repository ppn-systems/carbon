// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Inventory.Bags;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// The slots of the bag the page shows: where each is, how it looks under the pointer, carried or marked a favourite, the
/// outline of an empty worn slot and how much of the bag is used.
/// </summary>
internal sealed class InventoryCells(CharacterMarks marks)
{
    public static bool TryHit(in InventoryPage page, Vector2 mouse, out int slot)
    {
        PlayerModalLayout layout = page.Layout;
        for (int i = 0; i < page.SlotCount; i++)
        {
            if (InventoryModalLayout.GetSlotRect(in layout, i).Contains(mouse))
            {
                slot = i;
                return true;
            }
        }

        slot = -1;
        return false;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldInventoryView inventory, in InventoryPage page, int carried, Vector2? mouse)
    {
        PlayerModalLayout layout = page.Layout;
        if (page.ShowsBag)
        {
            InventoryModalLayout.GetBag(in layout).Draw(spriteBatch, skin);
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        for (int i = 0; i < page.SlotCount; i++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, i);
            ItemCell.Draw(spriteBatch, skin, in rect, this.State(inventory.Items.Rules, in slots[i], i, carried, in rect, mouse));
        }
    }

    /// <summary>Draws the icons and the outlines; returns the slot under the pointer, or -1.</summary>
    public int DrawIcons(
        GeometryBatch batch,
        IVectorArtLibrary? art,
        IWorldInventoryView inventory,
        in InventoryPage page,
        int carried,
        Vector2? mouse,
        float animTime,
        GraphicsQuality quality)
    {
        PlayerModalLayout layout = page.Layout;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        int hovered = -1;
        for (int i = 0; i < page.SlotCount; i++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, i);
            if (mouse is { } point && rect.Contains(point))
            {
                hovered = i;
            }

            if (i >= PlayerInventoryLayout.BagLimit && (slots[i].IsEmpty || i == carried))
            {
                WornSlotOutline.Draw(batch, in rect, i - PlayerInventoryLayout.BagLimit);
            }

            ItemCellState cell = this.State(inventory.Items.Rules, in slots[i], i, carried, in rect, mouse);
            ItemCell.DrawIcon(batch, art, in rect, in cell, animTime, quality);
        }

        return hovered;
    }

    public static void DrawCaption(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, in InventoryPage page)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        int used = 0;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            used += slots[i].IsEmpty ? 0 : 1;
        }

        PlayerModalLayout layout = page.Layout;
        InventoryModalLayout.GetBag(in layout).DrawCaption(spriteBatch, font, used);
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldInventoryView inventory,
        in InventoryPage page,
        int carried,
        Vector2? mouse)
    {
        PlayerModalLayout layout = page.Layout;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        for (int i = 0; i < page.SlotCount; i++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, i);
            ItemCellState cell = this.State(inventory.Items.Rules, in slots[i], i, carried, in rect, mouse);
            ItemCell.DrawText(spriteBatch, skin, fonts, in rect, in cell);
        }
    }

    private ItemCellState State(ItemRules rules, in ItemSlot item, int index, int carried, in RectangleF rect, Vector2? mouse)
    {
        bool isCarried = index == carried;
        ItemCellState cell = isCarried ? ItemCellState.Carried : ItemCellState.Of(rules, in item);
        return cell with
        {
            Hover = mouse is { } point && rect.Contains(point),
            Favorite = !isCarried && !item.IsEmpty && marks.IsFavorite(item.ItemId),
        };
    }
}
