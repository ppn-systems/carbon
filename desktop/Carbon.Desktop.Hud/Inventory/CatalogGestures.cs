// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Creative;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Windows;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>The presses on the creative catalog (ADR-078): its tabs, search box, destroy slot, items and what is carried from it.</summary>
internal sealed class CatalogGestures(InventoryTab tab, BagDrag bag, BagRequests requests)
{
    private CreativeCatalogState Catalog => tab.Creative;

    /// <summary>Puts the catalog item under the point into a hotbar slot, the point in canvas units; returns whether one was there.</summary>
    public bool TryBindToHotbar(IWorldSession session, byte hotbarIndex, bool shift, Vector2 mouse, int width, int height)
    {
        if (!tab.TryHitTestCreativeCatalogItem(session, mouse, width, height, out ushort itemId, out int maxStack))
        {
            return false;
        }

        _ = session.Bag.TryCreativeSpawnItem(
            itemId,
            (ushort)Math.Clamp(shift ? maxStack : 1, 1, ushort.MaxValue),
            hotbarIndex,
            CreativeInventoryOp.SetSlot);
        return true;
    }

    /// <summary>Gives the catalog this frame's presses.</summary>
    /// <returns><see langword="true"/> when the frame is used up, so the bag under the catalog takes nothing of it.</returns>
    public bool TryHandle(IWorldSession session, in HudWindowInput input)
    {
        Vector2 mouse = input.Mouse;
        int width = input.ViewportWidth;
        int height = input.ViewportHeight;
        if (tab.TryScrubCreativeScrollbar(mouse, width, height, input.LeftPressed, input.LeftHeld))
        {
            return true;
        }

        if (input.LeftPressed && (this.TryChangeTab(mouse, width, height) || this.TryDestroy(session, in input)))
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

            if (this.TryPressItem(session, in input))
            {
                return true;
            }
        }

        return this.TryPlaceCarried(session, in input);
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
    private bool TryDestroy(IWorldSession session, in HudWindowInput input)
    {
        if (!tab.TryHitTestCreativeTrashButton(input.Mouse, input.ViewportWidth, input.ViewportHeight))
        {
            return false;
        }

        if (tab.CarriedSlot >= 0)
        {
            this.DestroyCarriedStack(session);
        }
        else if (this.Catalog.CarriedItemId != 0)
        {
            this.Catalog.ClearCarried();
        }
        else if (input.Shift)
        {
            requests.Clear(session);
        }

        return true;
    }

    private void DestroyCarriedStack(IWorldSession session)
    {
        ushort slot = (ushort)tab.CarriedSlot;
        bag.PutDown();
        requests.Destroy(session, slot);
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

    private bool TryPressItem(IWorldSession session, in HudWindowInput input)
    {
        if (!(input.LeftPressed || input.RightPressed) ||
            !tab.TryHitTestCreativeCatalogItem(session, input.Mouse, input.ViewportWidth, input.ViewportHeight, out ushort itemId, out int maxStack))
        {
            return false;
        }

        if (input.LeftPressed)
        {
            this.TakeItem(session, itemId, maxStack, input.Shift);
        }
        else if (this.Catalog.CarriedItemId != 0)
        {
            this.Catalog.ClearCarried();
        }
        else
        {
            _ = session.Bag.TryCreativeSpawnItem(itemId, 1, 0, CreativeInventoryOp.AddToBag);
        }

        return true;
    }

    private void TakeItem(IWorldSession session, ushort itemId, int maxStack, bool shift)
    {
        if (tab.CarriedSlot >= 0)
        {
            this.DestroyCarriedStack(session);
        }
        else if (shift)
        {
            _ = session.Bag.TryCreativeSpawnItem(itemId, (ushort)Math.Clamp(maxStack, 1, ushort.MaxValue), 0, CreativeInventoryOp.AddToBag);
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
    private bool TryPlaceCarried(IWorldSession session, in HudWindowInput input)
    {
        if (this.Catalog.CarriedItemId == 0 || !(input.LeftPressed || input.RightPressed))
        {
            return false;
        }

        if (tab.TryHitSlot(input.Mouse, input.ViewportWidth, input.ViewportHeight, out ushort slot))
        {
            ushort quantity = input.LeftPressed ? this.Catalog.CarriedQuantity : (ushort)1;
            _ = session.Bag.TryCreativeSpawnItem(this.Catalog.CarriedItemId, quantity, slot, CreativeInventoryOp.SetSlot);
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
