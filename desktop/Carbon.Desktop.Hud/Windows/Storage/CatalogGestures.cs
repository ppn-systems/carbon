// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Inventory.Bags;
using Carbon.Desktop.Hud.Inventory.Catalog;
using Carbon.Desktop.Hud.Windows.PlayerTabs;

namespace Carbon.Desktop.Hud.Windows.Storage;

/// <summary>The presses on the creative catalog (ADR-078): its tabs, search box, destroy slot, items and what is carried from it.</summary>
internal sealed class CatalogGestures(InventoryTab tab, BagDrag bag, BagRequests requests)
{
    private CreativeCatalogState Catalog => tab.Creative;

    /// <summary>Puts the catalog item under the point into a hotbar slot, the point in canvas units; returns whether one was there.</summary>
    public bool TryBindToHotbar(IWorldInventoryView inventory, IBagRequests bagFeature, byte hotbarIndex, bool shift, Vector2 mouse, int width,
        int height)
    {
        if (!tab.TryHitTestCreativeCatalogItem(inventory, mouse, width, height, out ushort itemId, out int maxStack))
        {
            return false;
        }

        _ = bagFeature.TryCreativeSetSlot(
            itemId,
            (ushort)Math.Clamp(shift ? maxStack : 1, 1, ushort.MaxValue),
            hotbarIndex);
        return true;
    }

    /// <summary>Gives the catalog this frame's presses.</summary>
    /// <returns><see langword="true"/> when the frame is used up, so the bag under the catalog takes nothing of it.</returns>
    public bool TryHandle(IWorldInventoryView inventory, IBagRequests bagFeature, in HudWindowInput input)
    {
        Vector2 mouse = input.Mouse;
        int width = input.ViewportWidth;
        int height = input.ViewportHeight;
        if (tab.TryScrubCreativeScrollbar(mouse, width, height, input.LeftPressed, input.LeftHeld))
        {
            return true;
        }

        if (input.LeftPressed && (this.TryChangeTab(mouse, width, height) || this.TryDestroy(inventory, bagFeature, in input)))
        {
            return true;
        }

        // The survival tab is the bag itself: only what was taken from the catalog is the catalog's there.
        if (!this.Catalog.IsSurvivalTab)
        {
            if (input.LeftPressed && this.TrySearch(mouse, width, height))
            {
                return true;
            }

            if (this.TryPressItem(inventory, bagFeature, in input))
            {
                return true;
            }
        }

        return this.TryPlaceCarried(bagFeature, in input);
    }

    private bool TryChangeTab(Vector2 mouse, int width, int height)
    {
        if (!tab.TryHitTestCreativeCategoryTab(mouse, width, height, out int tabIndex))
        {
            return false;
        }

        CreativeCatalogCategory next = (CreativeCatalogCategory)tabIndex;
        this.Catalog.ActiveCategory = next;
        this.Catalog.ScrollRow = 0;
        this.Catalog.SearchInput.IsFocused = next == CreativeCatalogCategory.All;
        return true;
    }

    // The destroy slot takes the carried bag stack or catalog item; empty handed, Shift clears the bag.
    private bool TryDestroy(IWorldInventoryView inventory, IBagRequests bagFeature, in HudWindowInput input)
    {
        if (!tab.TryHitTestCreativeTrashButton(input.Mouse, input.ViewportWidth, input.ViewportHeight))
        {
            return false;
        }

        if (tab.CarriedSlot >= 0)
        {
            this.DestroyCarriedStack(inventory, bagFeature);
        }
        else if (this.Catalog.CarriedItemId != 0)
        {
            this.Catalog.ClearCarried();
        }
        else if (input.Shift)
        {
            requests.Clear(inventory, bagFeature);
        }

        return true;
    }

    private void DestroyCarriedStack(IWorldInventoryView inventory, IBagRequests bagFeature)
    {
        ushort slot = (ushort)tab.CarriedSlot;
        bag.PutDown();
        requests.Destroy(inventory, bagFeature, slot);
    }

    private bool TrySearch(Vector2 mouse, int width, int height)
    {
        if (!tab.TryHitTestCreativeSearchBox(mouse, width, height, out bool clearClicked))
        {
            this.Catalog.SearchInput.IsFocused = false;
            return false;
        }

        this.Catalog.SearchInput.IsFocused = true;
        if (clearClicked)
        {
            this.Catalog.SearchInput.Clear();
            this.Catalog.ScrollRow = 0;
        }

        return true;
    }

    private bool TryPressItem(IWorldInventoryView inventory, IBagRequests bagFeature, in HudWindowInput input)
    {
        if (!(input.LeftPressed || input.RightPressed) ||
            !tab.TryHitTestCreativeCatalogItem(inventory, input.Mouse, input.ViewportWidth, input.ViewportHeight, out ushort itemId,
                out int maxStack))
        {
            return false;
        }

        if (input.LeftPressed)
        {
            this.TakeItem(inventory, bagFeature, itemId, maxStack, input.Shift);
        }
        else if (this.Catalog.CarriedItemId != 0)
        {
            this.Catalog.ClearCarried();
        }
        else
        {
            _ = bagFeature.TryCreativeAdd(itemId, 1);
        }

        return true;
    }

    private void TakeItem(IWorldInventoryView inventory, IBagRequests bagFeature, ushort itemId, int maxStack, bool shift)
    {
        if (tab.CarriedSlot >= 0)
        {
            this.DestroyCarriedStack(inventory, bagFeature);
        }
        else if (shift)
        {
            _ = bagFeature.TryCreativeAdd(itemId, (ushort)Math.Clamp(maxStack, 1, ushort.MaxValue));
            this.Catalog.ClearCarried();
        }
        else if (this.Catalog.CarriedItemId == 0)
        {
            bag.PutDown();
            this.Catalog.CarriedItemId = itemId;
            this.Catalog.CarriedQuantity = 1;
        }
        else if (this.Catalog.CarriedItemId == itemId)
        {
            this.Catalog.CarriedQuantity = (ushort)Math.Min(Math.Max(1, maxStack), this.Catalog.CarriedQuantity + 1);
        }
        else
        {
            this.Catalog.ClearCarried();
        }
    }

    // What is carried from the catalog: left puts the stack in a slot or lets it go beside the window, right puts one.
    private bool TryPlaceCarried(IBagRequests bagFeature, in HudWindowInput input)
    {
        if (this.Catalog.CarriedItemId == 0 || !(input.LeftPressed || input.RightPressed))
        {
            return false;
        }

        if (tab.TryHitSlot(input.Mouse, input.ViewportWidth, input.ViewportHeight, out ushort slot))
        {
            ushort quantity = input.LeftPressed ? this.Catalog.CarriedQuantity : (ushort)1;
            _ = bagFeature.TryCreativeSetSlot(this.Catalog.CarriedItemId, quantity, slot);
            if (input.LeftPressed && !input.Shift)
            {
                this.Catalog.ClearCarried();
            }
        }
        else if (!input.LeftPressed)
        {
            this.Catalog.ClearCarried();
        }
        else if (!tab.Contains(input.Mouse, input.ViewportWidth, input.ViewportHeight))
        {
            this.Catalog.ClearCarried();
            tab.CloseWindow();
        }

        return true;
    }
}
