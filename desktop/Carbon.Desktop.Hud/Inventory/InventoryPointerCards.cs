// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Inventory.Catalog;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>What the window says of the thing under the pointer: the card of a slot, or the catalog's tip and card.</summary>
internal sealed class InventoryPointerCards
{
    private readonly CharacterMarks _marks;
    private readonly IWorldInventoryView _inventory;

    internal InventoryPointerCards(CharacterMarks marks, CreativeCatalogPanel panel, IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _marks = marks;
        _inventory = inventory;
        this.Slot = cards.Card();
        this.Catalog = new CatalogPointerCard(panel, inventory, cards);
    }

    /// <summary>Gets the card of the hovered slot.</summary>
    public ItemCardPopup Slot { get; }

    /// <summary>Gets the tip and card of the catalog.</summary>
    public CatalogPointerCard Catalog { get; }

    public void Hide()
    {
        this.Slot.Hide();
        this.Catalog.Hide();
    }

    /// <summary>Draws the one that applies, on top of the window.</summary>
    public void Draw(in HudWindowFrame frame, in InventoryPage page, int hoveredSlot)
    {
        PlayerModalLayout layout = page.Layout;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _inventory.CopyInventorySlots(slots);
        if (hoveredSlot >= 0 && hoveredSlot < slots.Length && !slots[hoveredSlot].IsEmpty)
        {
            RectangleF anchor = InventoryModalLayout.GetSlotRect(in layout, hoveredSlot);
            this.Slot.Render(
                frame.CardSurface, in slots[hoveredSlot], in anchor, hoveredSlot,
                actions: ItemCardActions.QuickMove | ItemCardActions.Split | ItemCardActions.Favorite,
                favorite: _marks.IsFavorite(slots[hoveredSlot].ItemId));
            this.Catalog.Hide();
            return;
        }

        this.Slot.Hide();
        if (page.Creative)
        {
            this.Catalog.Draw(in frame, in layout);
        }
    }
}
